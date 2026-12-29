using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// The part of <see cref="Audit"/> that measures the open scene: the flat colliders against the ground and the obstacles of the
    /// course, the layers, the closed end, what stands before the landmarks, and the rhythm of the lamps.
    /// </summary>
    internal sealed class AuditWorld
    {
        private const float Step = 0.5f;
        private const float Edge = 0.2f;
        private const float Level = 0.02f;
        private const float FeetAbove = 0.15f;
        private const float BodyHeight = 1f;
        private const float GateFrom = 60f, ColumnFrom = 40f;
        private const float CameraBack = 6.5f, CameraUp = 3.4f;
        private const float LampEvery = 12f, LampNearPlaza = 6f, LampStretch = 24f, LampSlack = 0.6f;
        private const string LampName = "prop-road-lamp";

        // The picture of a phone at a middle speed, half the way that shadows are drawn, and how many kinds of things a line names.
        private const float ViewField = 55f, ViewAspect = 2400f / 1080f, CameraPitch = 10f, ShadowReach = 20f;
        private const int MostKinds = 9;

        private readonly CourseMap _course;
        private readonly AuditReport _report;
        private readonly GameObject[] _roots;
        private readonly Collider[] _ground;
        private readonly Collider[] _walls;
        private readonly Bounds[] _reach;

        /// <summary>Creates the check for the open scene.</summary>
        /// <param name="course">The course of the area files.</param>
        /// <param name="roots">Roots of the areas in the scene.</param>
        /// <param name="report">Where the findings go.</param>
        public AuditWorld(CourseMap course, GameObject[] roots, AuditReport report)
        {
            _course = course;
            _roots = roots;
            _report = report;
            _ground = Below("Ground");
            _walls = Below("Walls");
            Physics.SyncTransforms();
            _reach = _walls.Select(wall => wall.bounds).ToArray();
        }

        /// <summary>Runs all checks.</summary>
        public void Run()
        {
            Layers();
            Colliders();
            ClosedEnd();
            Signs();
            Sights();
            Lamps(AreaId.Zone1);
            Lamps(AreaId.Zone3);
            Draws(AreaId.Hall, 0f);
            foreach (float m in new[] { 10f, 34f, 51f, 59f, 91f, 131f })
            {
                Draws(AreaId.Zone3, m);
            }
        }

        // What the scenery costs from a place on the road, for each root: draws before the camera, draws for the shadow map, and the triangles
        // of both. A thing between the sun and the ground before Tavi is drawn for its shadow, however far away it stands. The floor, the
        // runners and the interface come on top; BudgetTests counts the whole picture.
        private void Draws(AreaId area, float m)
        {
            V3 feet = _course.ToWorld(area, m, 0f);
            var at = new Vector3(feet.X, feet.Y, feet.Z);
            Vector3 eye = at + (CameraUp * Vector3.up) + (CameraBack * Vector3.back);
            LightMood mood = LightMood.Of(PrefabBuilder.Need<FloorArt>(ArtFiles.FloorArtPath).ReadPalette(), _course.Data(area));
            Plane[] sides = GeometryUtility.CalculateFrustumPlanes(
                Matrix4x4.Perspective(ViewField, ViewAspect, 0.1f, mood.FogTo) *
                Matrix4x4.TRS(eye, Quaternion.Euler(CameraPitch, 0f, 0f), new Vector3(1f, 1f, -1f)).inverse);
            IReadOnlyList<FarPair> pairs = UnityEngine.Object.FindFirstObjectByType<AreaStreamer>().Pairs;
            Dictionary<Renderer, float> near = pairs.ToDictionary(pair => pair.Near, pair => pair.Away);
            Dictionary<Renderer, float> plain = pairs.Where(pair => pair.Far != null).ToDictionary(pair => pair.Far, pair => pair.Away);
            var lines = new List<string>();
            foreach (GameObject root in _roots)
            {
                var seen = new List<Renderer>();
                var dark = new List<Renderer>();
                foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
                {
                    Bounds box = part.bounds;
                    float away = Mathf.Max(box.min.z - eye.z, eye.z - box.max.z);
                    bool shown = part.enabled ? !near.TryGetValue(part, out float limit) || away <= limit : plain.TryGetValue(part, out limit) && away > limit;
                    if (!shown || away > mood.FogTo)
                    {
                        continue;
                    }

                    if (part.shadowCastingMode != ShadowCastingMode.ShadowsOnly && GeometryUtility.TestPlanesAABB(sides, box))
                    {
                        seen.Add(part);
                    }

                    Vector3 to = box.center - (at + (ShadowReach * Vector3.forward));
                    float up = Vector3.Dot(to, mood.TowardsSun);
                    float beside = (to - (up * mood.TowardsSun)).magnitude;
                    if (part.shadowCastingMode != ShadowCastingMode.Off && up > -ShadowReach - box.extents.magnitude && beside < ShadowReach + box.extents.magnitude)
                    {
                        dark.Add(part);
                    }
                }

                if (seen.Count + dark.Count > 0)
                {
                    lines.Add(root.name + " " + seen.Count + " and " + dark.Count + " (" + seen.Sum(Triangles) + " and " + dark.Sum(Triangles) + ": " +
                              string.Join(", ", seen.Concat(dark).GroupBy(part => part.name.Split(' ')[0]).OrderByDescending(kind => kind.Sum(Triangles)).Take(MostKinds)
                                  .Select(kind => kind.Key + " " + kind.Count() + " x " + (kind.Sum(Triangles) / kind.Count()))) + ")");
                }
            }

            _report.Note("draws of the scenery at " + area + " m " + Number(m) + ", seen and for shadows: " + string.Join("; ", lines));
        }

        private static long Triangles(Renderer part)
        {
            Mesh mesh = part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            long corners = 0;
            for (int i = 0; mesh != null && i < mesh.subMeshCount; i++)
            {
                corners += mesh.GetIndexCount(i);
            }

            return corners / 3;
        }

        private Collider[] Below(string folder)
        {
            return _roots.Select(root => root.transform.Find(folder)).Where(found => found != null).SelectMany(found => found.GetComponentsInChildren<Collider>(true)).ToArray();
        }

        // Runners on Player, tall walls on CameraBlocker, everything else on Default.
        private void Layers()
        {
            int walls = LayerMask.NameToLayer("CameraBlocker");
            int runners = LayerMask.NameToLayer("Player");
            var wrong = new List<string>();
            foreach (Collider wall in _walls)
            {
                // A rail that climbs the ramp reaches high up and is still a rail. A post is as high as its straight part: its round ends lie
                // in the ground and above what the player sees.
                float height = wall is BoxCollider box ? box.size.y : wall is CapsuleCollider post ? post.height - (2f * post.radius) : wall.bounds.max.y;
                int wanted = height >= WorldColliders.TallFrom ? walls : 0;
                if (wall.gameObject.layer != wanted)
                {
                    wrong.Add(wall.name + " " + Place(wall.transform.position) + " on " + LayerMask.LayerToName(wall.gameObject.layer));
                }
            }

            wrong.AddRange(_ground.Where(floor => floor.gameObject.layer != 0).Select(floor => floor.name + " on " + LayerMask.LayerToName(floor.gameObject.layer)));
            foreach (GameObject root in _roots)
            {
                wrong.AddRange(root.GetComponentsInChildren<Renderer>(true).Where(part => part.gameObject.layer != 0)
                    .Select(part => part.name + " on " + LayerMask.LayerToName(part.gameObject.layer)));
            }

            foreach (string name in new[] { WorldBuilder.TaviName, WorldBuilder.CrewName })
            {
                GameObject holder = GameObject.Find(name);
                Animator[] bodies = holder != null ? holder.GetComponentsInChildren<Animator>(true) : Array.Empty<Animator>();
                wrong.AddRange(bodies.SelectMany(body => body.GetComponentsInChildren<Transform>(true)).Where(part => part.gameObject.layer != runners)
                    .Select(part => name + ": " + part.name + " is not on Player"));
            }

            _report.Fault("a wrong layer", wrong);
        }

        // Every half metre: is there ground, at the same height, and does a runner fit in or not, by the course and by the colliders.
        private void Colliders()
        {
            if (_ground.Length == 0 || _walls.Length == 0)
            {
                _report.Fault("the scene has " + _ground.Length + " ground colliders and " + _walls.Length + " walls");
                return;
            }

            Bounds all = _ground[0].bounds;
            foreach (Collider floor in _ground)
            {
                all.Encapsulate(floor.bounds);
            }

            var gaps = new List<string>();
            var heights = new List<string>();
            var obstacles = new List<string>();
            int points = 0;
            for (float x = all.min.x - 1f; x <= all.max.x + 1f; x += Step)
            {
                for (float z = all.min.z - 1f; z <= all.max.z + 1f; z += Step)
                {
                    bool deck = _course.TryGround(x, z, out GroundHit hit);
                    if (NearEdge(x, z, deck))
                    {
                        continue;
                    }

                    points++;
                    bool solid = TryFloor(x, z, out float height);
                    if (deck != solid)
                    {
                        gaps.Add(Place(x, z) + (deck ? " no collider" : " a collider and no ground"));
                    }
                    else if (deck)
                    {
                        if (Mathf.Abs(height - hit.Y) > Level)
                        {
                            heights.Add(Place(x, z) + " " + Number(height) + " and not " + Number(hit.Y));
                        }

                        // Only a clear difference counts: the course rounds its corners.
                        float radius = CourseMap.RunnerRadius;
                        if (IsPushed(x, z, hit.Y, radius - Edge) && !IsBlocked(x, z, hit.Y, radius + Edge))
                        {
                            obstacles.Add(Place(x, z) + " an obstacle without a collider");
                        }
                        else if (!IsPushed(x, z, hit.Y, radius + Edge) && IsBlocked(x, z, hit.Y, radius - Edge))
                        {
                            obstacles.Add(Place(x, z) + " a collider without an obstacle");
                        }
                    }
                }
            }

            _report.Fault("the ground colliders differ from the area files", gaps);
            _report.Fault("the ground colliders have another height than the area files", heights);
            _report.Fault("the walls differ from the obstacles of the course", obstacles);
            _report.Note("colliders: " + _ground.Length + " ground, " + _walls.Length + " walls, compared at " + points + " points");
        }

        private bool NearEdge(float x, float z, bool deck)
        {
            return _course.TryGround(x - Edge, z, out _) != deck || _course.TryGround(x + Edge, z, out _) != deck ||
                   _course.TryGround(x, z - Edge, out _) != deck || _course.TryGround(x, z + Edge, out _) != deck;
        }

        private bool TryFloor(float x, float z, out float height)
        {
            var ray = new Ray(new Vector3(x, _course.RoadY(z) + 5f, z), Vector3.down);
            bool found = false;
            height = float.MinValue;
            foreach (Collider floor in _ground)
            {
                if (floor.Raycast(ray, out RaycastHit hit, 10f))
                {
                    height = Mathf.Max(height, hit.point.y);
                    found = true;
                }
            }

            return found;
        }

        private bool IsPushed(float x, float z, float feet, float radius)
        {
            float toX = x;
            float toZ = z;
            float stillX = 0f;
            float stillZ = 0f;
            _course.PushOut(ref toX, ref toZ, ref stillX, ref stillZ, feet, radius);
            return Mathf.Abs(toX - x) + Mathf.Abs(toZ - z) > 0.001f;
        }

        // Distance on the map from the middle of the body to the nearest wall that reaches into it.
        private bool IsBlocked(float x, float z, float feet, float radius)
        {
            for (float above = FeetAbove; above <= BodyHeight; above += 0.4f)
            {
                var point = new Vector3(x, feet + above, z);
                for (int i = 0; i < _walls.Length; i++)
                {
                    if (_reach[i].SqrDistance(point) > radius * radius)
                    {
                        continue;
                    }

                    Vector3 nearest = _walls[i].ClosestPoint(point);
                    if (new Vector2(nearest.x - x, nearest.z - z).sqrMagnitude < radius * radius && Mathf.Abs(nearest.y - point.y) < 0.05f)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Behind the closed fence, or behind the plaza whose Go gate is shut, stands only scenery for the eye. And the sentence that
        // says so hangs there once, before the obstacle.
        private void ClosedEnd()
        {
            float closed = _course.Data(AreaId.Zone2).closedAt;
            AreaId last = closed > 0f ? AreaId.Zone2 : Road.Behind(_course.LastZone);
            if (last == AreaId.Crown)
            {
                return;
            }

            float end = _course.ToWorld(last, _course.LengthOf(last), 0f).Z + 1.5f;
            float way = _course.ToWorld(last, _course.WayEndM(last), 0f).Z;
            WorldSign[] boards = _roots.SelectMany(root => root.GetComponentsInChildren<WorldSign>(true)).Where(sign => sign.name == WorldScenery.BoardName).ToArray();
            if (boards.Length != 1 || boards[0].transform.position.z < way || boards[0].transform.position.z > end)
            {
                _report.Fault("the way ends at z " + Number(way) + ", and " + boards.Length + " boards say so" + (boards.Length > 0 ? ", the first one at " + Place(boards[0].transform.position) : string.Empty));
            }

            var beyond = new List<string>();
            foreach (GameObject root in _roots)
            {
                foreach (string folder in new[] { "Props", "Ground", "Walls" })
                {
                    Transform found = root.transform.Find(folder);
                    if (found != null)
                    {
                        beyond.AddRange(found.GetComponentsInChildren<Transform>(true).Where(part => part.position.z > end).Select(part => part.name + " " + Place(part.position)));
                    }
                }
            }

            _report.Fault("something is built behind the end of the way", beyond);
        }

        // The header of a Go gate names the zone behind it: 2 on the first plaza, 3 on the second, and so on.
        private void Signs()
        {
            const string Sign = "sign-gate-";
            var wrong = new List<string>();
            foreach (AreaId area in WorldBuilder.AreasOf(_course).Where(Road.IsPlaza))
            {
                float gate = _course.ToWorld(area, _course.Data(area).go.lineM, 0f).Z;
                string wanted = PropList.SignOf(Road.NumberOf(area) + 1);
                string[] found = _roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Where(part => part.name.StartsWith(Sign, StringComparison.Ordinal) && Mathf.Abs(part.position.z - gate) < 1f).Select(part => part.name).Distinct().ToArray();
                if (found.Length == 0 || found.Any(name => !name.StartsWith(wanted, StringComparison.Ordinal)))
                {
                    wrong.Add(area + " needs " + wanted + " and has " + (found.Length == 0 ? "none" : string.Join(", ", found)));
                }
            }

            _report.Fault("a Go gate names another zone than the one behind it", wrong);
        }

        // From the player camera on the centre line to each landmark. Colliders are made for all scenery for a moment; the scene is not saved.
        private void Sights()
        {
            var made = new List<MeshCollider>();
            try
            {
                foreach (MeshFilter part in _roots.SelectMany(root => root.GetComponentsInChildren<MeshFilter>(false)).Where(part => part.sharedMesh != null))
                {
                    MeshCollider solid = part.gameObject.AddComponent<MeshCollider>();
                    solid.sharedMesh = part.sharedMesh;
                    made.Add(solid);
                }

                Physics.SyncTransforms();
                AreaData hall = _course.Data(AreaId.Hall);
                float header = -WorldColliders.HeaderBelow + 0.5f * (WorldColliders.HeaderBelow + WorldColliders.HeaderAbove);

                // The hall is shorter than 60 m: its gate is looked at from the start.
                Sight("Gate 1", new Vector3(hall.gate.at[0], hall.gate.header + header, hall.gate.at[1]), hall.gate.at[1], "Gate 1", made);
                foreach (AreaId area in WorldBuilder.AreasOf(_course).Where(Road.IsPlaza))
                {
                    AreaData plaza = _course.Data(area);
                    string where = " of " + area;
                    V3 arch = _course.ToWorld(area, 0f, 0f);
                    Sight("the arch" + where, new Vector3(arch.X, arch.Y + hall.gate.header + header, arch.Z), GateFrom, "Cleared arch", made);
                    V3 go = _course.ToWorld(area, plaza.go.lineM, plaza.go.u);
                    Sight("the Go gate" + where, new Vector3(go.X, go.Y + plaza.go.header + header, go.Z), GateFrom, "Go gate", made);
                    V3 bank = _course.ToWorld(area, plaza.bank.m, plaza.bank.u);
                    Sight("the Bank column" + where, new Vector3(bank.X, bank.Y + 0.5f * plaza.bank.column, bank.Z), ColumnFrom, "bank", made);
                }
            }
            finally
            {
                foreach (MeshCollider solid in made)
                {
                    UnityEngine.Object.DestroyImmediate(solid);
                }
            }
        }

        private void Sight(string title, Vector3 target, float from, string own, List<MeshCollider> made)
        {
            var eye = new Vector3(0f, _course.RoadY(target.z - from) + CameraUp, target.z - from - CameraBack);
            Vector3 way = target - eye;
            string[] before = made.Where(solid => solid.Raycast(new Ray(eye, way.normalized), out _, way.magnitude - 0.5f))
                .Select(solid => Title(solid.transform)).Where(name => name.IndexOf(own, StringComparison.OrdinalIgnoreCase) < 0).Distinct().ToArray();
            _report.Note("sight of " + title + " from " + Number(from) + " m: " + (before.Length == 0 ? "free" : "in the way " + string.Join(", ", before)));
        }

        // The names from the area down, so that one of ten equal posts can be found.
        private static string Title(Transform part)
        {
            string name = part.name;
            for (Transform up = part.parent; up != null; up = up.parent)
            {
                name = up.name + "/" + name;
            }

            return name;
        }

        // LEVEL_DESIGN.md section 6: every 12 m, every 6 m in the last 24 m before a plaza. Metres along the road, so along the slope of zone 3.
        private void Lamps(AreaId zone)
        {
            float start = _course.ToWorld(zone, 0f, 0f).Z;
            float length = _course.LengthOf(zone);
            float end = _course.ToWorld(zone, length, 0f).Z;

            // In the scene they are part of the batches of the town, which Audit compares with the same file.
            BackdropFile town = PropList.ReadBackdrop();
            float[] lamps = town == null ? Array.Empty<float>() : town.objects.Where(thing => thing.model.StartsWith(LampName, StringComparison.Ordinal))
                .Select(thing => thing.z).Where(z => z >= start && z <= end).Distinct().OrderBy(z => z).Select(z => MetresAt(zone, z)).ToArray();
            if (lamps.Length == 0)
            {
                _report.Note("lamps: none along " + zone + " yet");
                return;
            }

            var wide = new List<string>();
            for (int i = 1; i < lamps.Length; i++)
            {
                float most = lamps[i] > length - LampStretch + LampSlack ? LampNearPlaza : LampEvery;
                if (lamps[i] - lamps[i - 1] > most + LampSlack)
                {
                    wide.Add("m " + Number(lamps[i - 1]) + " to " + Number(lamps[i]));
                }
            }

            _report.Note("lamps along " + zone + ": " + lamps.Length + (wide.Count > 0 ? ", too far apart " + string.Join(", ", wide) : ", in the rhythm of the design"));
        }

        private float MetresAt(AreaId area, float z)
        {
            _course.ToRoad(area, 0f, z, out float m, out _);
            return m;
        }

        private static string Place(Vector3 at)
        {
            return Place(at.x, at.z);
        }

        private static string Place(float x, float z)
        {
            return "(" + Number(x) + ", " + Number(z) + ")";
        }

        private static string Number(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
