using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Pictures of the zones from 4 on in minutes, without Play Mode: the scenery of World.unity is laid over the floor, the runners and the
    /// camera of the lab, its own light goes on, and the danger of the zone is moved to a chosen moment of its clock. Some pictures have the
    /// camera of the player, some that of the concept picture, some look from the side to find what stands in the wrong place.
    /// </summary>
    /// <remarks>The game itself is photographed by <see cref="Playtest.CaptureTour"/>; these are for the work on a zone.</remarks>
    internal static class ZoneStills
    {
        private const string FirstSharp = "warm-up";

        // "zone4-gate": the number of the zone in the name of a picture.
        private const int NumberAt = 4;

        // Metres that Tavi runs on the bridge in a second, at the level that is recommended there.
        private const float OnTheBridge = 16.15f;

        private static readonly Vector2[] Pair = { new Vector2(1.6f, 8.6f), new Vector2(-1.7f, 4.2f) };

        // Places of the alley: the gust blows for the first 1.2 of each 2.5 s.
        private static readonly Shot[] Shots =
        {
            new Shot("zone4-gate", AreaId.Plaza3, 6f, 2f, 5.7f),
            new Shot("zone4-start", AreaId.Zone4, 1.2f, 0f, 0.7f),
            new Shot("zone4-gust", AreaId.Zone4, 28f, 0f, 5.7f),
            new Shot("zone4-late", AreaId.Zone4, 28f, 0f, 7.1f),
            new Shot("zone4-as-28", AreaId.Zone4, 28f, -0.9f, 5.7f) { Eye = new Vector3(-0.7f, 5.1f, 27.7f), Aim = new Vector3(0.35f, 1.35f, 43f), FieldOfView = 50f },
            new Shot("zone4-calm", AreaId.Zone4, 62f, 0f, 6.35f),
            new Shot("zone4-hut", AreaId.Zone4, 36f, 0f, 6.35f),
            new Shot("zone4-other-way", AreaId.Zone4, 90f, 0f, 5.7f),
            new Shot("zone4-end", AreaId.Zone4, 152f, 0f, 5.7f),
            new Shot("zone4-plaza", AreaId.Plaza4, 0.5f, 0f, 5.7f),
            new Shot("zone4-from-the-sky", AreaId.Zone4, 28f, 0f, 5.7f) { Eye = new Vector3(26f, 9f, 32f), Aim = new Vector3(-2f, 0f, 46f), FieldOfView = 50f },
            new Shot("zone4-from-above", AreaId.Zone4, 28f, 0f, 5.7f) { Eye = new Vector3(9f, 34f, 18f), Aim = new Vector3(-3f, 0f, 48f), FieldOfView = 50f },
            new Shot("zone4-entrance", AreaId.Plaza3, 10f, 2f, 5.7f) { Eye = new Vector3(7f, 9f, -14f), Aim = new Vector3(1f, 0f, 4f), FieldOfView = 50f },

            // The hall: the second pair, m 36 to 56, shakes from 4.95 to 5.45 s, lies on the floor from 5.65 on and opens at 6.25 s. Before each
            // picture Tavi runs for 0.8 s, some 10 m.
            new Shot("zone5-gate", AreaId.Plaza4, 8f, -2f, 0.5f),
            new Shot("zone5-shutter", AreaId.Plaza4, 11f, -2f, 2.2f),
            new Shot("zone5-warns", AreaId.Zone5, 22f, 0.6f, 5.2f),
            new Shot("zone5-as-29", AreaId.Zone5, 19.6f, -0.6f, 5.2f) { Eye = new Vector3(-0.5f, 4.6f, 21.4f), Aim = new Vector3(0.2f, 2.2f, 37f), FieldOfView = 50f },
            new Shot("zone5-down", AreaId.Zone5, 21f, 0f, 5.95f),
            new Shot("zone5-opens", AreaId.Zone5, 24f, 0f, 6.4f),
            new Shot("zone5-under", AreaId.Zone5, 47f, 0f, 7.6f),
            new Shot("zone5-behind", AreaId.Zone5, 58f, 0f, 5.95f),
            new Shot("zone5-end", AreaId.Zone5, 164f, 0f, 7.6f),
            new Shot("zone5-outside", AreaId.Plaza4, 10f, 2f, 0.5f) { Eye = new Vector3(20f, 16f, -34f), Aim = new Vector3(0f, 5f, 12f), FieldOfView = 50f },
            new Shot("zone5-from-above", AreaId.Zone5, 28f, 0f, 5.2f) { Eye = new Vector3(40f, 42f, 40f), Aim = new Vector3(0f, 4f, 90f), FieldOfView = 50f },

            // The belts: the helper of the second block is announced from 2.2 s on and changes at 3 s. No belt carries him in these pictures.
            new Shot("zone6-gate", AreaId.Plaza5, 8f, -2f, 0.5f),
            new Shot("zone6-start", AreaId.Zone6, 1f, 0f, 0.5f) { Seconds = 0.3f },
            new Shot("zone6-as-30", AreaId.Zone6, 14f, -0.6f, 2.5f) { Eye = new Vector3(-0.3f, 5f, 15.6f), Aim = new Vector3(0.1f, 1.7f, 31.2f), FieldOfView = 50f },
            new Shot("zone6-roller", AreaId.Zone6, 49f, 0f, 1f),
            new Shot("zone6-warns", AreaId.Zone6, 70f, 0.6f, 2.5f),
            new Shot("zone6-changed", AreaId.Zone6, 70f, 0.6f, 3.5f),
            new Shot("zone6-rest", AreaId.Zone6, 104f, 0f, 5.4f),
            new Shot("zone6-end", AreaId.Zone6, 206f, 0f, 7f),
            new Shot("zone6-outside", AreaId.Plaza5, 10f, 2f, 0.5f) { Eye = new Vector3(20f, 16f, -34f), Aim = new Vector3(0f, 5f, 12f), FieldOfView = 50f },
            new Shot("zone6-from-above", AreaId.Zone6, 28f, 0f, 2.5f) { Eye = new Vector3(22f, 30f, 30f), Aim = new Vector3(0f, 0f, 66f), FieldOfView = 50f },

            // The bridge: here the time counts from Tavi's first step on the section that he is on. Its first row falls after 1 s, then 16 m of road
            // in each second.
            // The strip beside its first rows begins to fall 1 s after the cut.
            new Shot("zone7-gate", AreaId.Plaza6, 8f, -2f, 2.5f),
            new Shot("zone7-strip", AreaId.Plaza6, 20f, -2f, 2.5f) { Eye = new Vector3(0f, 6f, 4f), Aim = new Vector3(11f, 0f, 26f), FieldOfView = 54f },
            new Shot("zone7-start", AreaId.Zone7, 1f, 0f, 0.3f) { Seconds = 0.3f },

            // The horizon half gone through its holes, then the last picture with it and the first one without it, from the same place: ahead and to
            // the left.
            new Shot("zone7-horizon-holes", AreaId.Zone7, 1f, 0f, 0.3f) { Eye = new Vector3(0f, 3.8f, -7.5f), Aim = new Vector3(0f, 1.6f, 8f), FieldOfView = 53f, Seconds = 0.3f, LightAt = -2.7f },
            new Shot("zone7-horizon-last", AreaId.Zone7, 1f, 0f, 0.3f) { Eye = new Vector3(0f, 3.8f, -7.5f), Aim = new Vector3(0f, 1.6f, 8f), FieldOfView = 53f, Seconds = 0.3f, LightAt = -0.05f },
            new Shot("zone7-horizon-gone", AreaId.Zone7, 1f, 0f, 0.3f) { Eye = new Vector3(0f, 3.8f, -7.5f), Aim = new Vector3(0f, 1.6f, 8f), FieldOfView = 53f, Seconds = 0.3f, LightAt = 0.05f },
            new Shot("zone7-horizon-left-last", AreaId.Zone7, 1f, 0f, 0.3f) { Eye = new Vector3(3f, 3.8f, -3f), Aim = new Vector3(-10f, 1.6f, 6f), FieldOfView = 53f, Seconds = 0.3f, LightAt = -0.05f },
            new Shot("zone7-horizon-left-gone", AreaId.Zone7, 1f, 0f, 0.3f) { Eye = new Vector3(3f, 3.8f, -3f), Aim = new Vector3(-10f, 1.6f, 6f), FieldOfView = 53f, Seconds = 0.3f, LightAt = 0.05f },
            new Shot("zone7-as-31", AreaId.Zone7, 3.5f, 0f, 1.4f) { Eye = new Vector3(4.6f, 8f, 0.2f), Aim = new Vector3(-0.5f, 0.55f, 16.5f), FieldOfView = 54f },
            new Shot("zone7-bend", AreaId.Zone7, 40f, 0f, 3.4f),
            new Shot("zone7-looking-back", AreaId.Zone7, 40f, 0f, 3.6f) { Eye = new Vector3(6f, 6.5f, 64f), Aim = new Vector3(-1f, 0.5f, 42f), FieldOfView = 50f },
            new Shot("zone7-island", AreaId.Zone7, 114f, 0f, 8f),
            new Shot("zone7-hole", AreaId.Zone7, 164f, 0f, 1.9f),
            new Shot("zone7-end", AreaId.Zone7, 262f, 0f, 7.9f),
            new Shot("zone7-plaza", AreaId.Plaza7, 0.5f, 0f, 0.5f),
            new Shot("zone7-outside", AreaId.Plaza6, 10f, 2f, 0.5f) { Eye = new Vector3(20f, 16f, -34f), Aim = new Vector3(0f, 5f, 12f), FieldOfView = 50f },
            new Shot("zone7-from-above", AreaId.Zone7, 28f, 0f, 2.6f) { Eye = new Vector3(26f, 34f, 8f), Aim = new Vector3(-2f, 4f, 58f), FieldOfView = 50f },

            // The yard: the first group is blocked until 0.5 s and open until 2.0 s, and so on every 2.1 s; the group at m 48 runs 0.1 s later.
            // The clock of picture 32 is that at which the pads of the group at m 48 hang 23.5 degrees to the right.
            new Shot("zone8-gate", AreaId.Plaza7, 6f, 2f, 1.2f),
            new Shot("zone8-start", AreaId.Zone8, 1.2f, 0f, 0.3f),
            new Shot("zone8-open", AreaId.Zone8, 38f, 0f, 0.7f),
            new Shot("zone8-blocked", AreaId.Zone8, 38f, 0f, 2.45f),
            new Shot("zone8-as-32", AreaId.Zone8, 42.4f, -0.4f, 0.65f) { Eye = new Vector3(-1.7f, 5.2f, 33f), Aim = new Vector3(1.2f, 2.6f, 49.5f), FieldOfView = 54f },
            new Shot("zone8-end", AreaId.Zone8, 224f, 0f, 1.5f),
            new Shot("zone8-from-the-sky", AreaId.Zone8, 28f, 0f, 0.65f) { Eye = new Vector3(34f, 22f, 20f), Aim = new Vector3(0f, 4f, 70f), FieldOfView = 50f },

            // The last zone, also in metres behind its line, for the Crown: it is 560 m long. In the chase the time counts from the beacon at m 400,
            // Klonk throws at m 440, and Tavi has run to his place. On the Crown it counts from the finish.
            new Shot("zone9-gate", AreaId.Plaza8, 6f, 2f, 0.5f),
            new Shot("zone9-ramp", AreaId.Zone9, 10f, 0f, 3f),
            new Shot("zone9-ramp-from-the-sky", AreaId.Zone9, 10f, 0f, 3f) { Eye = new Vector3(34f, 26f, -12f), Aim = new Vector3(0f, 8f, 50f), FieldOfView = 50f },
            new Shot("zone9-press", AreaId.Zone9, 102f, 0f, 1.9f),
            new Shot("zone9-beacon", AreaId.Zone9, 192f, 0f, 1f) { Eye = new Vector3(-2.2f, 2.6f, 191.5f), Aim = new Vector3(2.6f, 1.9f, 201f), FieldOfView = 50f },
            new Shot("zone9-belts", AreaId.Zone9, 206f, 0f, 2.5f),
            new Shot("zone9-as-33", AreaId.Zone9, 291.4f, -0.3f, 0.5f) { Eye = new Vector3(1.2f, 5.2f, 293f), Aim = new Vector3(-0.6f, 4.15f, 309.5f), FieldOfView = 56f },
            new Shot("zone9-as-34", AreaId.Zone9, 441.4f, -4.7f, 3.2f) { Eye = new Vector3(1f, 8.4f, 429.8f), Aim = new Vector3(0.6f, 4.7f, 453f), FieldOfView = 52f },
            new Shot("zone9-klonk-waits", AreaId.Zone9, 335f, 0f, 0.5f) { Eye = new Vector3(-3.4f, 6f, 353f), Aim = new Vector3(0f, 11f, 370f), FieldOfView = 50f },

            // From before him, for between Tavi and a camera behind him only a part of him is drawn.
            new Shot("zone9-klonk-runs", AreaId.Zone9, 441.4f, -4.7f, 3.2f) { Eye = new Vector3(4f, 3.4f, 446f), Aim = new Vector3(-1.5f, 2.6f, 431f), FieldOfView = 50f },
            new Shot("zone9-crown", AreaId.Zone9, 500f, 0f, 5f) { Eye = new Vector3(30f, 10f, 500f), Aim = new Vector3(0f, 9f, 586f), FieldOfView = 50f },
            new Shot("zone9-as-12", AreaId.Crown, 0.5f, 0f, 3f) { Eye = new Vector3(0f, 2.6f, 561.6f), Aim = new Vector3(0f, 3.65f, 581.6f), FieldOfView = 52f },
            new Shot("zone9-crown-lit", AreaId.Crown, 0.5f, 0f, 3f) { Eye = new Vector3(30f, 10f, 500f), Aim = new Vector3(0f, 9f, 586f), FieldOfView = 50f }
        };

        /// <summary>Takes all pictures. The lab has to be loaded.</summary>
        /// <param name="lab">The floor, the runners and the camera.</param>
        /// <param name="folder">Where they go.</param>
        /// <returns>How many there are.</returns>
        public static int Take(FloorLab lab, string folder)
        {
            Directory.CreateDirectory(folder);
            Shot[] shots = Array.FindAll(Shots, shot => shot.Zone <= lab.Course.LastZone);
            Scene world =EditorSceneManager.OpenScene(ProjectSetup.WorldScenePath, OpenSceneMode.Additive);
            Light own = lab.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Light>()).Single();
            own.enabled = false;
            try
            {
                GameObject[] roots = world.GetRootGameObjects();
                AreaStreamer streamer = roots.SelectMany(root => root.GetComponentsInChildren<AreaStreamer>(true)).Single();
                ZoneView[] views = roots.SelectMany(root => root.GetComponentsInChildren<ZoneView>(true)).ToArray();
                PaletteData palette = lab.Floor.Art.ReadPalette();
                DangerClock[] clocks = new DangerClock[]
                {
                    new WindClock(lab.Course.Data(AreaId.Zone4), lab.Course), new PressClock(lab.Course.Data(AreaId.Zone5), lab.Course),
                    new BeltClock(lab.Course.Data(AreaId.Zone6), lab.Course), new FadeClock(lab.Course.Data(AreaId.Zone7), lab.Course),
                    new SwingClock(lab.Course.Data(AreaId.Zone8), lab.Course)
                }.Concat(DangerClocks.OfZone(lab.Course, Road.ZoneCount)).ToArray();
                foreach (ZoneView view in views)
                {
                    view.Floor = lab.Floor;
                    view.Prepare(palette, lab.Course, clocks);
                }

                // Both are there only when the road goes on to the Crown.
                FinishView finish = roots.SelectMany(root => root.GetComponentsInChildren<FinishView>(true)).SingleOrDefault();
                TyreView ramp = null;
                if (finish != null)
                {
                    finish.Prepare(lab.Course);
                    ramp = roots.SelectMany(root => root.GetComponentsInChildren<TyreView>(true)).Single(tyres => tyres.name == WorldBuilder.RampTyresName);
                    ramp.Prepare(palette, lab.Course.Data(AreaId.Zone9), lab.Course);
                }

                // The first picture after a start may show shaders that are not ready.
                One(lab, streamer, palette, views, clocks, ramp, finish, shots[0], null);
                Debug.Log("[SpeedRunner] picture " + FirstSharp + ": views " + views.Length + ", areas " + roots.Length);
                foreach (Shot shot in shots)
                {
                    One(lab, streamer, palette, views, clocks, ramp, finish, shot, Path.Combine(folder, shot.Name + ".png"));
                }

                // The course and the floor of the lab live on: what has fallen away in the last picture comes back for those who run there next.
                foreach (DangerClock clock in clocks)
                {
                    clock.Restart();
                }

                foreach (ZoneView view in views)
                {
                    view.Cut(lab.Tavi);
                }
            }
            finally
            {
                own.enabled = true;
                lab.Floor.SetMarks(null);
                EditorSceneManager.CloseScene(world, true);
            }

            return shots.Length;
        }

        // The belts wait for the first one who stands on them.
        private static RunnerState OnTheFirstBelt(FloorLab lab, int zone, RunnerState runner)
        {
            BeltBlockData first = lab.Course.Data(Road.Zone(zone)).belts.blocks[0];
            runner.Area = Road.Zone(zone);
            runner.M = first.m + (0.5f * first.length);
            runner.Grounded = true;
            return runner;
        }

        // The rows fall behind a Tavi who has come along the road; one who stood there would lose the key below him. Klonk throws at the places
        // that he passes.
        private static RunnerState OnTheWay(FloorLab lab, DangerClock clock, RunnerState tavi, float secondsLeft)
        {
            AreaId zone = Road.Zone(clock.Zone);
            AreaData road = lab.Course.Data(zone);
            float from = clock is ChaseClock ? road.chase.from : road.fade.sections.Where(one => one.from <= tavi.M).Select(one => one.from).DefaultIfEmpty(tavi.M).Last();
            if (tavi.Area == zone && tavi.M > from)
            {
                tavi.M = Mathf.Max(from, tavi.M - (OnTheBridge * secondsLeft));
                tavi.U = lab.Course.CentreU(zone, tavi.M);
                tavi.Grounded = true;
            }

            return tavi;
        }

        // The rules of a run that has come to this place: the beacons behind Tavi are lit, and on the Crown the run is over for so long.
        private static RunRules RulesAt(FloorLab lab, RunnerState tavi)
        {
            var rules = new RunRules(lab.Course);
            if (tavi.Area >= AreaId.Zone9)
            {
                rules.StartAt(Road.ZoneCount);
                foreach (AreaId area in new[] { AreaId.Zone9, tavi.Area })
                {
                    RunnerState there = tavi;
                    there.Area = area;
                    there.M = area == tavi.Area ? tavi.M : lab.Course.LengthOf(area) - 1f;
                    there.Grounded = true;
                    rules.Tick(there, HitCause.None, FloorLab.Dt);
                }
            }

            return rules;
        }

        // The finish from its first moment to this one, or nothing of it.
        private static void Finish(FinishView finish, RunRules rules, RunnerState tavi, Vector3 eye, float seconds)
        {
            finish.Cut();
            for (int i = 0; rules.Finished && i < Mathf.RoundToInt(seconds / FloorLab.Dt); i++)
            {
                rules.Tick(tavi, HitCause.None, FloorLab.Dt);
                finish.Present(rules, new Vector3(tavi.Feet.X, tavi.Feet.Y, tavi.Feet.Z), new V3(eye.x, eye.y, eye.z), false, FloorLab.Dt);
            }
        }

        private static void One(FloorLab lab, AreaStreamer streamer, PaletteData palette, IEnumerable<ZoneView> views, DangerClock[] clocks, TyreView ramp, FinishView finish, Shot shot, string path)
        {
            // The road of the picture before has come back.
            foreach (DangerClock clock in clocks)
            {
                clock.Restart();
            }

            LabCapture.Run(lab, shot.Area, shot.M, shot.U, FloorLab.MiddleLevel, shot.Seconds, Pair);
            RunnerState tavi = lab.Tavi;
            if (shot.Eye.HasValue)
            {
                // Its place is told in metres of the zone that its name has.
                AreaId zone = Road.Zone(shot.Zone);
                LabCapture.Look(lab, Point(lab, zone, shot.Eye.Value), Point(lab, zone, shot.Aim), shot.FieldOfView);
            }

            Vector3 eye = lab.View.transform.position;
            RunRules rules = RulesAt(lab, tavi);
            foreach (ZoneView view in views)
            {
                // The clock starts with somebody in the zone, wherever Tavi stands in this picture.
                RunnerState there = tavi;
                there.Area = view.Area;
                there.M = tavi.Area == view.Area ? tavi.M : 1f;
                foreach (DangerClock clock in clocks)
                {
                    clock.Restart();
                    clock.Tick(clock is BeltClock ? OnTheFirstBelt(lab, clock.Zone, there) : clock is FadeClock || clock is ChaseClock ? OnTheWay(lab, clock, tavi, shot.Clock) : there, FloorLab.Dt);
                }

                view.See(rules);
                view.Cut(there);
                for (int i = 0; i < Mathf.RoundToInt(shot.Clock / FloorLab.Dt); i++)
                {
                    foreach (DangerClock clock in clocks)
                    {
                        clock.Tick(clock is FadeClock || clock is ChaseClock ? OnTheWay(lab, clock, tavi, shot.Clock - (i * FloorLab.Dt)) : there, FloorLab.Dt);
                    }

                    view.Record(there, false, FloorLab.Dt);
                }

                view.Present(1f, new V3(eye.x, eye.y, eye.z));
                if (view.Area == Road.Zone(shot.Zone))
                {
                    // The keys that a danger marks, as they are in the game at this moment.
                    var danger = default(DangerView);
                    foreach (DangerClock clock in clocks)
                    {
                        clock.Fill(ref danger);
                        if (clock is TyreClock tyres)
                        {
                            ramp.Cut(tyres, there);
                            ramp.Present(1f, new V3(eye.x, eye.y, eye.z), lab.View.transform.eulerAngles.y, tavi.Feet, 0f);
                        }
                    }

                    lab.Floor.SetMarks(danger.Marks);
                    lab.Floor.Present(tavi.Feet, tavi.Velocity.Z);
                }
            }

            // The lab has set its own light, so the light of the game has to be written again.
            streamer.Prepare(palette, lab.Course);
            if (finish != null)
            {
                Finish(finish, rules, tavi, eye, shot.Clock);
                streamer.Overdrive.Festive01 = finish.City01;
                streamer.Overdrive.Beacons = rules.Battery.Lit;
                streamer.Overdrive.Present(new ProgressData(), 1f);
            }

            float lightZ = shot.LightAt.HasValue ? lab.Course.ToWorld(Road.Zone(shot.Zone), 0f, 0f).Z + shot.LightAt.Value : tavi.Feet.Z;
            streamer.Present(lightZ, eye.z, 0f);
            LabCapture.Shoot(lab.View, path);
            if (path != null)
            {
                LabCapture.Note(lab, shot.Name, path);
            }
        }

        // x to the right, y over the road, z along the zone.
        private static Vector3 Point(FloorLab lab, AreaId zone, Vector3 at)
        {
            V3 road = lab.Course.ToWorld(zone, at.z, 0f);
            return new Vector3(road.X + at.x, road.Y + at.y, road.Z);
        }

        private sealed class Shot
        {
            public readonly string Name;
            public readonly AreaId Area;
            public readonly float M, U, Clock;
            public float Seconds = 0.8f;
            public Vector3? Eye;
            public Vector3 Aim;
            public float FieldOfView;

            // Metre of the zone whose light the picture has; null for the place of Tavi.
            public float? LightAt;

            public Shot(string name, AreaId area, float m, float u, float clock)
            {
                Name = name;
                Area = area;
                M = m;
                U = u;
                Clock = clock;
            }

            public int Zone => Name[NumberAt] - '0';
        }
    }
}
