using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// What the world tells about Overdrive in World.unity: the dynamo of the hall loses its padlock when a tier is ready, and after the first
    /// one Station Row has amber windows, and no other district. Needs a scene that was built after the windows got their numbers (WorldBuilder.BuildWorld).
    /// </summary>
    public sealed class OverdriveSignsTests : WorldFixture
    {
        private const int Width = 1200, Height = 540;
        private const string Ready = "hall-dynamo-ready";
        private static readonly string[] Locked = { "dynamo", "dynamo-lock" };
        private static readonly string[] Grand = { "zone9-harbour", "zone9-market", "zone9-theatre", "zone9-crown", "crown-town" };

        private OverdriveSigns Signs => Object.FindFirstObjectByType<AreaStreamer>().Overdrive;

        /// <summary>
        /// Every block of the town has the step of its own district: 1 to 16 in Station Row, and one step for all blocks of each other
        /// district that this version has.
        /// </summary>
        [Test]
        public void TheWindowsKnowTheirStep()
        {
            var steps = new SortedSet<int>();
            var wrong = new List<string>();
            foreach (MeshFilter part in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int district = DistrictOf(part.sharedMesh);
                foreach (byte alpha in district > 0 ? part.sharedMesh.colors32.Select(colour => colour.a).Distinct() : new byte[0])
                {
                    int step = StepOf(alpha);
                    if (step > 0)
                    {
                        steps.Add(step);
                        if (district == 1 ? step > DistrictLight.Steps : step != DistrictLight.StepOf(district))
                        {
                            wrong.Add(part.sharedMesh.name + " lies in district " + district + " and has a window of step " + step);
                        }
                    }
                }
            }

            int last = DistrictLight.DistrictOf(Session.Course.LastZone);
            Assert.That(wrong, Is.Empty);
            Assert.That(steps, Is.EqualTo(Enumerable.Range(1, DistrictLight.StepOf(last))), "has WorldBuilder.BuildWorld been run?");
        }

        // The town is in batches that carry the name of their area and their side: SR_Batch_zone3-l14. 0 for every other mesh, and for the horizon.
        // Beside zone 9 they carry that of a district, too, and the town behind the Crown belongs to the last one.
        private static int DistrictOf(Mesh mesh)
        {
            Match grand = Regex.Match(mesh != null ? mesh.name : string.Empty, "^SR_Batch_(zone9-harbour|zone9-market|zone9-theatre|zone9-crown|crown-town)");
            if (grand.Success)
            {
                return Mathf.Min(DistrictLight.Districts, 2 + System.Array.IndexOf(Grand, grand.Groups[1].Value));
            }

            Match batch = Regex.Match(mesh != null ? mesh.name : string.Empty, "^SR_Batch_(\\w+)-[lr]\\d");
            return batch.Success && System.Enum.TryParse(batch.Groups[1].Value, true, out AreaId area) ? DistrictLight.DistrictOf(Road.NumberOf(area)) : 0;
        }

        private static int StepOf(byte alpha)
        {
            return alpha > 0 && alpha <= DistrictLight.LastStep ? alpha : alpha < 255 && alpha >= 255 - DistrictLight.LastStep ? 255 - alpha : 0;
        }

        /// <summary>
        /// No other model that the same shader draws has the alphas of a window, or it would turn amber with the town. What alphas they have is
        /// written down for the next one who makes a model.
        /// </summary>
        [Test]
        public void NothingElseLooksLikeAWindow()
        {
            var alphas = new SortedSet<byte>();
            var wrong = new List<string>();
            var unread = new SortedSet<string>();
            int seen = 0;
            foreach (Renderer part in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter form) ? form.sharedMesh : null;
                if (mesh == null || DistrictOf(mesh) > 0 || !part.sharedMaterials.Any(material => material != null && material.shader.name == "SR/VertexLit"))
                {
                    continue;
                }

                if (!TryAlphas(mesh, out byte[] found))
                {
                    unread.Add(mesh.name);
                    continue;
                }

                seen++;
                foreach (byte alpha in found)
                {
                    alphas.Add(alpha);
                    if (StepOf(alpha) > 0)
                    {
                        wrong.Add(part.name + " (" + mesh.name + "): " + alpha);
                    }
                }
            }

            TestContext.WriteLine(seen + " parts, alphas " + string.Join(" ", alphas) + "; not read: " + string.Join(", ", unread));
            Assert.That(seen, Is.GreaterThan(50));
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong.Take(20)));
        }

        // Most models are on the graphics device only, and the script API of the game refuses them. The Editor reads those that are files.
        private static bool TryAlphas(Mesh mesh, out byte[] found)
        {
            found = null;
            if (mesh.isReadable)
            {
                found = mesh.colors32.Select(colour => colour.a).Distinct().ToArray();
            }
#if UNITY_EDITOR
            else if (AssetDatabase.Contains(mesh))
            {
                using (Mesh.MeshDataArray all = MeshUtility.AcquireReadOnlyMeshData(mesh))
                {
                    if (!all[0].HasVertexAttribute(VertexAttribute.Color))
                    {
                        found = new byte[0];
                    }
                    else
                    {
                        using (var colours = new NativeArray<Color32>(all[0].vertexCount, Allocator.Temp))
                        {
                            all[0].GetColors(colours);
                            found = colours.Select(colour => colour.a).Distinct().ToArray();
                        }
                    }
                }
            }
#endif
            return found != null;
        }

        /// <summary>The padlock goes when the tier is ready and the interface has said so; it is back after the Overdrive, and the town lights up.</summary>
        [Test]
        public void TheDynamoAndTheTownFollowTheOverdrive()
        {
            Stage.Reward(1, 1);
            Session.OpenHall("S2");
            Stage.Run(0.1f);
            AssertDynamo(false, "at the start");
            Stage.SetLevel(GearTable.OverdriveLevel(1));
            Session.Command(UiCommand.NoticeSeen, 1);
            Stage.Run(0.1f);
            AssertDynamo(true, "at the level of tier 1");
            Assert.That(Signs.Lit, Is.Zero, "the town waits");

            Session.Command(UiCommand.TakeOverdrive, 0);
            Assert.That(Saved.overdrive, Is.EqualTo(1));
            Stage.Run(0.7f);
            AssertDynamo(false, "after the Overdrive: this version has no second tier");
            Assert.That(Signs.Lit, Is.Zero, "first the rim runs empty");
            Stage.Run(0.5f);
            Assert.That(Signs.Lit / DistrictLight.Steps, Is.InRange(0.4f, 0.6f), "block by block");
            Stage.Run(0.5f);
            Assert.That(Signs.Lit, Is.EqualTo((float)DistrictLight.StepOf(1)), "Station Row for good, and nothing behind it");
            Assert.That(Shader.GetGlobalVector("_SRCity").w, Is.EqualTo((float)DistrictLight.Steps));
        }

        /// <summary>Each of the five tiers can be taken and lights one more district for good. Behind the last one the dynamo has no padlock.</summary>
        [Test]
        public void EveryTierLightsOneMoreDistrict()
        {
            Stage.Reward(1, 1);
            Session.OpenHall("S2");
            Stage.Run(0.1f);
            float before = Signs.Lit;
            for (int tier = 1; tier <= GearTable.OverdriveCount; tier++)
            {
                AssertDynamo(false, "before the level of tier " + tier);
                Stage.SetLevel(GearTable.OverdriveLevel(tier));
                Session.Command(UiCommand.NoticeSeen, tier);
                Stage.Run(0.1f);
                AssertDynamo(true, "at the level of tier " + tier);
                Session.Command(UiCommand.TakeOverdrive, 0);
                Assert.That(Saved.overdrive, Is.EqualTo(tier));
                Assert.That(Saved.level, Is.Zero);
                Stage.Run(3f);
                Assert.That(Signs.Lit, Is.EqualTo((float)DistrictLight.StepOf(tier)), "the town after tier " + tier);
                Assert.That(Signs.Lit, Is.GreaterThan(before));
                before = Signs.Lit;
            }

            AssertDynamo(true, "with every tier taken");
            Stage.SetLevel(GearTable.OverdriveLevel(GearTable.OverdriveCount));
            Session.Command(UiCommand.TakeOverdrive, 0);
            Assert.That(Saved.overdrive, Is.EqualTo(GearTable.OverdriveCount), "there is no sixth");
            Assert.That(Saved.level, Is.Not.Zero, "and nothing is taken for it");
        }

        /// <summary>In the hall the lit town can be seen: windows turn from blue and cream to amber, and nothing else changes in the picture.</summary>
        [Test]
        public void TheWindowsTurnAmber()
        {
            NeedPictures();
            Stage.Reward(1, 1);
            Session.OpenHall("S2");
            Stage.Run(1f);
            Vector4 city = Shader.GetGlobalVector("_SRCity");
            Still dark, lit;
            using (var camera = new StillCapture(Stage.View.View))
            {
                camera.Shoot(Width, Height, false);
                dark = camera.Shoot(Width, Height, false);
                Shader.SetGlobalVector("_SRCity", new Vector4(city.x, city.y, city.z, DistrictLight.Steps));
                lit = camera.Shoot(Width, Height, false);
                Shader.SetGlobalVector("_SRCity", city);
            }

            int changed = 0, warmer = 0;
            for (int i = 0; i < dark.Pixels.Length; i++)
            {
                Color32 a = dark.Pixels[i], b = lit.Pixels[i];
                if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 24)
                {
                    changed++;
                    warmer += b.r - b.b > a.r - a.b ? 1 : 0;
                }
            }

            TestContext.WriteLine("the lights change " + changed + " of " + dark.Pixels.Length + " pixels");
            Assert.That(changed, Is.GreaterThan(200), "pixels with a window");
            Assert.That(warmer, Is.GreaterThan(0.98f * changed), "they are amber now");
        }

        private static void AssertDynamo(bool ready, string when)
        {
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform shown = all.FirstOrDefault(part => part.name == Ready);
            Assert.That(shown, Is.Not.Null, "has WorldBuilder.BuildWorld been run?");
            Assert.That(shown.gameObject.activeSelf, Is.EqualTo(ready), when + ": without padlock");
            foreach (string name in Locked)
            {
                Transform part = all.First(found => found.name == name && found.GetComponent<MeshRenderer>() != null);
                Assert.That(part.gameObject.activeSelf, Is.EqualTo(!ready), when + ": " + name);
            }
        }
    }
}
