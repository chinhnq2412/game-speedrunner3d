using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V15: what a picture costs. The counters are those of the Statistics window; they count one picture of the player camera at
    /// 2400 x 1080 with everything in it, and the interface over it. An Editor cannot tell the frame rate of a phone; these limits only
    /// keep the way open.
    /// </summary>
    public sealed class BudgetTests : WorldFixture
    {
        private const int Width = 2400, Height = 1080;
        private const int MostTriangles = 120000, MostBatches = 120, MostPasses = 40, MostParticles = 300;
        private const int Frames = 4;

        // Metres between two pictures. In the yard the most keys are drawn in detail at places between two of the longer steps.
        private const float FarStep = 22f, YardStep = 8f;

        private readonly long[] _world = new long[3];

        // What is over its limit, place by place: a run shows all of them.
        private readonly List<string> _over = new List<string>();

        // Triangles, batches and passes of the interface alone.
        private readonly long[] _interface = new long[3];

        /// <summary>The hall with all eight co-players, from the three places where Tavi begins.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheHallWithEight()
        {
            NeedPictures();
            _over.Clear();
            foreach (string spawn in new[] { "S0", "S1", "S2" })
            {
                Session.OpenHall(spawn);
                Stage.Run(1.5f);
                Assert.That(Drawn(), Is.EqualTo(CrewRoster.Count), "co-players in the hall");
                IEnumerator count = Count();
                while (count.MoveNext())
                {
                    yield return count.Current;
                }

                Judge("hall " + spawn);
            }

            // The panel of a stand is the largest part of the interface in the hall, and the floor has most fine pieces in its middle.
            SpotData stand = Session.Course.Data(AreaId.Hall).stands[1];
            foreach ((string name, float m, float u, float yaw) in new[] { ("at a stand", stand.at[1], -stand.at[0] + 1.6f, 90f), ("in the middle", 7f, -4f, 0f) })
            {
                Session.OpenHall("S1");
                Stage.Run(0.5f);
                Stage.Put(AreaId.Hall, m, u, yaw);
                Stage.Step();
                IEnumerator wait = Settle(0.4f);
                while (wait.MoveNext())
                {
                    yield return wait.Current;
                }

                IEnumerator count = Count();
                while (count.MoveNext())
                {
                    yield return count.Current;
                }

                Judge("hall " + name);
            }

            Assert.That(string.Join("\n", _over), Is.Empty);
        }

        /// <summary>The camera of the player asks for no pass of its own: no post-processing, no copy of depth or colour. The names are the pipeline's.</summary>
        [Test]
        public void TheCameraAsksForNoExtras()
        {
            Component extra = Stage.View.View.GetComponent("UniversalAdditionalCameraData");
            Assert.That(extra, Is.Not.Null);
            foreach (string name in new[] { "renderPostProcessing", "requiresDepthTexture", "requiresColorTexture" })
            {
                Assert.That(extra.GetType().GetProperty(name)?.GetValue(extra), Is.EqualTo(false), name);
            }
        }

        /// <summary>Zone 1, the whole yard and both plazas while the crew runs along; the picture with most co-players is among them.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheZonesWithTheCrew()
        {
            NeedPictures();
            _over.Clear();
            Stage.HeldLevel = 1;
            var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass };
            pilot.Begin();
            float next = 6f;
            int most = 0;
            int pictures = 0;
            AreaId last = AreaId.Hall;
            while (Session.Phase != RunPhase.Result && Session.Phase != RunPhase.KnockOut)
            {
                RunnerState tavi = Session.Tavi;
                bool newArea = tavi.Area != last && tavi.Area != AreaId.Hall && tavi.M > 2f;
                next = newArea ? tavi.M : next;
                last = newArea ? tavi.Area : last;
                int drawn = Drawn();
                bool more = tavi.Area == AreaId.Zone1 && drawn > most;
                if (last != AreaId.Hall && (tavi.M >= next || more))
                {
                    most = Mathf.Max(most, drawn);
                    next = tavi.M + (tavi.Area == AreaId.Zone2 ? YardStep : FarStep);
                    IEnumerator count = Count();
                    while (count.MoveNext())
                    {
                        yield return count.Current;
                    }

                    Judge(tavi.Area + " m " + Mathf.RoundToInt(tavi.M) + " with " + drawn);
                    pictures++;
                }

                Stage.Follow(pilot.Next(Session.Tavi, Session.Danger, Dt));
                Stage.Step();
            }

            Assert.That(string.Join("\n", _over), Is.Empty);
            Assert.That(pictures, Is.GreaterThanOrEqualTo(22), "pictures along the way");
            Assert.That(last, Is.EqualTo(AreaId.Plaza2), "the last area with a picture");
            TestContext.WriteLine("most co-players in a zone: " + most);
            Assert.That(most, Is.GreaterThanOrEqualTo(CrewRoster.Starters), "co-players in zone 1");
        }

        // The world and the interface, each drawn alone. The capture draws the interface twice, over black and over white; the phone does it
        // once. Its camera also draws the flying snow, whose box is endless, so the triangles of the interface are those of its own meshes;
        // batches and passes are half of what is counted, which is too many rather than too few.
        private IEnumerator Count()
        {
            Camera view = Stage.View.View;
            bool shown = view.enabled;
            view.enabled = false;
            using (var camera = new StillCapture(view))
            {
                foreach ((System.Action draw, long[] into) in new (System.Action, long[])[]
                         {
                             (() => camera.Shoot(Width, Height, false), _world),
                             (() => camera.DrawInterface(Width, Height), _interface)
                         })
                {
                    IEnumerator reading = Read(draw, into);
                    while (reading.MoveNext())
                    {
                        yield return reading.Current;
                    }
                }
            }

            _interface[0] = 0;
            _interface[1] = (_interface[1] + 1) / 2;
            _interface[2] = (_interface[2] + 1) / 2;
            foreach (Graphic shape in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                Mesh mesh = shape.isActiveAndEnabled ? shape.canvasRenderer.GetMesh() : null;
                _interface[0] += mesh != null ? mesh.GetIndexCount(0) / 3 : 0;
            }

            view.enabled = shown;
        }

        // The counters are read a frame late, and later still behind a render thread: the same is drawn in some frames in a row, and what was
        // drawn before may still be counted in the first of them.
        private static IEnumerator Read(System.Action draw, long[] into)
        {
            System.Array.Clear(into, 0, into.Length);
            using (ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            using (ProfilerRecorder batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"))
            using (ProfilerRecorder passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"))
            {
                for (int i = 0; i < Frames; i++)
                {
                    draw();
                    yield return null;
                    if (i >= Frames / 2)
                    {
                        into[0] = System.Math.Max(into[0], triangles.LastValue);
                        into[1] = System.Math.Max(into[1], batches.LastValue);
                        into[2] = System.Math.Max(into[2], passes.LastValue);
                    }
                }
            }
        }

        private void Judge(string where)
        {
            if (_world[0] == 0 || _world[1] == 0)
            {
                Assert.Ignore("NOT VERIFIED: this Editor gives no render counters here; read them in the Statistics window");
            }

            int particles = Stage.Snow.ShownPieces;
            foreach (ParticleSystem system in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                particles += system.particleCount;
            }

            long triangles = _world[0] + _interface[0];
            long batches = _world[1] + _interface[1];
            long passes = _world[2] + _interface[2];
            string all = where + ": " + triangles + " triangles, " + batches + " batches, " + passes + " material passes, " + particles + " particles; of them the interface " +
                         _interface[0] + ", " + _interface[1] + ", " + _interface[2];
            TestContext.WriteLine(all);
            TestContext.WriteLine("  of them " + Parts());
            Assert.That(_interface[0], Is.GreaterThan(500), "triangles of the interface");
            Assert.That(triangles, Is.GreaterThan(10000), all);
            if (triangles > MostTriangles || batches > MostBatches || passes > MostPasses || particles > MostParticles)
            {
                _over.Add(all);
            }
        }

        // Which objects the triangles before the camera belong to, the most first; the sky and what the sun draws once more for its shadows
        // are the rest. The floor makes its objects itself and does not save them: only a walk through the scene finds those.
        private string Parts()
        {
            Camera view = Stage.View.View;
            float reach = view.layerCullDistances[0];
            Plane[] sides = GeometryUtility.CalculateFrustumPlanes(view);
            sides[5].distance += reach > 0f ? reach - view.farClipPlane : 0f;
            var sums = new Dictionary<string, long>();
            foreach (Renderer part in view.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>()))
            {
                Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || !part.enabled || part.shadowCastingMode == ShadowCastingMode.ShadowsOnly || !GeometryUtility.TestPlanesAABB(sides, part.bounds))
                {
                    continue;
                }

                string name = part.transform.root.name + "/" + part.name.Split(' ', '-')[0] + (part.shadowCastingMode == ShadowCastingMode.Off ? "" : "*");
                // Pieces that stand still share one large mesh; each draws only its own part of it.
                int first = part.isPartOfStaticBatch && part is MeshRenderer piece ? piece.subMeshStartIndex : 0;
                int last = part.isPartOfStaticBatch ? Mathf.Min(mesh.subMeshCount, first + part.sharedMaterials.Length) : mesh.subMeshCount;
                long corners = 0;
                for (int i = first; i < last; i++)
                {
                    corners += mesh.GetIndexCount(i);
                }

                sums.TryGetValue(name, out long sum);
                sums[name] = sum + corners / 3;
            }

            return string.Join(", ", sums.OrderByDescending(entry => entry.Value).Take(24).Select(entry => entry.Key + " " + entry.Value));
        }

        private int Drawn()
        {
            int count = 0;
            foreach (CrewView mate in Stage.Crew.Shown)
            {
                count += mate.Drawn ? 1 : 0;
            }

            return count;
        }
    }
}
