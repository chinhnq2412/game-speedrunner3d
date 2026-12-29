using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V4, V5, V6 and V8 on Tumble Hill: the way up can be passed, every tyre is warned of and hits, a shelter is safe and lets a runner
    /// slide along its walls, and the picture shows the tyres where the rules have them.
    /// </summary>
    public sealed class HillWorldTests : WorldFixture
    {
        private const float LeastWarning = 0.9f, MostLoss = 0.2f;
        private const float OneLoop = 7f * 3.4f;
        private const float BodyRadius = 0.2f, BodyMiddle = 0.8f, WallCorner = 0.4f;
        private const float HeardFrom = 20f, PointedFrom = 40f, SeenWhole = 110f;

        /// <summary>
        /// V4 for zone 3: the automatic player finds its way between the tyres and takes the prize of 8 Medals on plaza 3. At level 8 it
        /// needs the time of the design, criterion T7.
        /// </summary>
        /// <param name="level">Level, held.</param>
        [TestCase(4)]
        [TestCase(8)]
        [TestCase(20)]
        [TestCase(52)]
        public void TheHillCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            GoData go = Session.Course.Data(AreaId.Plaza2).go;
            Stage.Enter(AreaId.Plaza2, go.lineM - 3f, go.u);
            RunPilot pilot = Stage.Pilot();
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza3;
            pilot.Begin();
            var rows = new HashSet<int>();
            float took = Stage.Drive(pilot, () =>
            {
                foreach (TyreBody tyre in Session.Tyres.Bodies)
                {
                    if (Session.Tavi.Area == AreaId.Zone3 && tyre.Stage == TyreStage.Rolling && tyre.M < Session.Tavi.M)
                    {
                        rows.Add(tyre.Row);
                    }
                }

                return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut;
            }, 60f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "hit at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza3));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(3)), "Medals");
            float seconds = Session.Rules.ZoneTimes[2];
            TestContext.WriteLine("level " + level + ": " + seconds + " s in zone 3, " + rows.Count + " rows of tyres rolled past");
            Assert.That(rows.Count, Is.GreaterThan(3), "rows that rolled past Tavi");
            if (level == 8)
            {
                Assert.That(seconds, Is.EqualTo(23.9f).Within(1.5f), "seconds in zone 3");
                Assert.That(rows.Count, Is.InRange(10, 12), "the design counts 11 rows that roll past");
            }
        }

        /// <summary>He banks on plaza 3 from where he stands, and the next run begins in a hall without anything of the hill.</summary>
        [Test]
        public void TheNextRunBeginsWithoutTheHill()
        {
            BankData bank = Session.Course.Data(AreaId.Plaza3).bank;
            Stage.Enter(AreaId.Plaza3, bank.m, bank.u);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 2f), Is.GreaterThan(0f), "he banks");
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(3)));
            Stage.Run(3f);
            Session.Command(UiCommand.RunAgain, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 2f), Is.GreaterThan(0f), "back in the hall");
            Stage.Step();
            Assert.That(Stage.Tyres.Drawn + Stage.Tyres.Marks.BandCount + Stage.Tyres.Marks.TabCount, Is.EqualTo(0), "nothing of the hill is left");
        }

        /// <summary>Rails and pines far ahead are shown as plain copies, those near by as they are, and never both or none of the two.</summary>
        /// <param name="area">Where Tavi stands.</param>
        /// <param name="m">Place along the road.</param>
        [TestCase(AreaId.Zone1, 6f)]
        [TestCase(AreaId.Zone2, 42f)]
        [TestCase(AreaId.Zone3, 8f)]
        [TestCase(AreaId.Zone4, 4f)]
        public void OnlyFarSceneryIsPlain(AreaId area, float m)
        {
            Stage.Enter(area, m);
            Stage.Cut();
            float eye = Stage.View.Eye.Z;
            int plain = 0, whole = 0, gone = 0, there = 0;
            foreach (FarPair pair in Object.FindFirstObjectByType<AreaStreamer>().Pairs)
            {
                float away = Mathf.Max(pair.FromZ - eye, eye - pair.ToZ);
                if (pair.Far == null)
                {
                    // Shadows, blades, lamps and Medals have no copy: from far there is nothing of them to see.
                    Assert.That(Mathf.Abs(away - pair.Away) < 3f || pair.Near.enabled == away < pair.Away, pair.Near.name + ", " + away + " m away");
                    gone += pair.Near.enabled ? 0 : 1;
                    there += pair.Near.enabled ? 1 : 0;
                    continue;
                }

                Assert.That(pair.Far.enabled, Is.Not.EqualTo(pair.Near.enabled), pair.Near.name + ", " + away + " m away");
                if (Mathf.Abs(away - pair.Away) > 3f)
                {
                    Assert.That(pair.Far.enabled, Is.EqualTo(away > pair.Away), pair.Near.name + ", " + away + " m away");
                }

                plain += pair.Far.enabled ? 1 : 0;
                whole += pair.Far.enabled ? 0 : 1;
                Assert.That(TrianglesOf(pair.Far), Is.LessThan(TrianglesOf(pair.Near)), pair.Near.name);
            }

            Assert.That(plain, Is.GreaterThan(10));
            Assert.That(whole, Is.GreaterThan(area == AreaId.Zone4 ? 1 : 5));
            Assert.That(gone, Is.GreaterThan(4), "shadows, blades, lamps and Medals that are not drawn");
            Assert.That(there, Is.GreaterThan(area == AreaId.Zone4 ? 3 : 0), "of them drawn");
        }

        private static long TrianglesOf(Renderer part)
        {
            return part.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3;
        }

        /// <summary>
        /// V5 and V6: who stays in a lane is hit by the next tyre of it, and for at least 0.9 s before that a band lies under him and the
        /// tabs beside him stand up.
        /// </summary>
        /// <param name="lane">Number of the lane, from 1.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void EveryTyreIsAnnounced(int lane)
        {
            // A row of tabs stands at this m, and no shelter is near it.
            const float place = 60f;
            AreaData hill = Session.Course.Data(AreaId.Zone3);
            float u = HillShelter.LaneU(hill, lane);
            float seam = lane <= 2 ? u - 0.5f * hill.lanes.width : u + 0.5f * hill.lanes.width;
            Stage.HeldLevel = 4;
            Stage.Enter(AreaId.Zone3, 2f);
            Assert.That(Stage.RunUntil(() => !Covered(place, u) && Coming(place, u) > 1.6f, OneLoop), Is.GreaterThan(0f), "the lane is free for a moment");
            Stage.Put(AreaId.Zone3, place, u, 0f);
            float shown = 0f;
            float up = 0f;
            float took = Stage.RunUntil(() =>
            {
                if (Session.Phase == RunPhase.KnockOut)
                {
                    return true;
                }

                Assert.That(shown == 0f || Covered(place, u), Is.True, "a band that has reached him stays until the tyre is there");
                shown += Covered(place, u) ? Dt : 0f;
                float left = Coming(place, u) - 0.5f * hill.tyres.diameter / hill.tyres.speed;
                if (shown > 0.3f && left > 0.15f)
                {
                    up = Stage.Tyres.Marks.UpAt(place, seam);
                    Assert.That(up, Is.GreaterThan(0.9f), "the tab beside him, " + left + " s before the tyre");
                }

                return false;
            }, OneLoop);
            Assert.That(took, Is.GreaterThan(0f), "a tyre hits");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Tyre));
            Assert.That(shown, Is.GreaterThanOrEqualTo(LeastWarning), "seconds of warning");
            Assert.That(up, Is.GreaterThan(0.9f), "the tab was looked at");
        }

        /// <summary>
        /// V5: who stands under the roof of a shelter is safe for the whole loop of rows while tyres roll over it. All the time the picture
        /// has every tyre where the rules have it, and no band lies on a shelter.
        /// </summary>
        /// <param name="number">Number of the shelter.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void AShelterIsSafe(int number)
        {
            AreaData hill = Session.Course.Data(AreaId.Zone3);
            ShelterData shelter = StandInShelter(number);
            var over = new HashSet<int>();
            List<Renderer> parts = Models();
            int steps = Mathf.RoundToInt(OneLoop / Dt);
            for (int i = 0; i < steps; i++)
            {
                Stage.Step();
                foreach (TyreBody tyre in Session.Tyres.Bodies)
                {
                    if (tyre.Lane == shelter.lane && tyre.M > shelter.m && tyre.M < shelter.m + HillShelter.Room)
                    {
                        Assert.That(tyre.Lift, Is.GreaterThan(1f), "it rides over the roof");
                        over.Add(tyre.Row);
                    }
                }

                if (i % 10 == 0)
                {
                    PictureIsRight(hill, parts);
                }
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "nobody is hit under a roof");
            Assert.That(over.Count, Is.GreaterThanOrEqualTo(2), "tyres that rolled over him");
        }

        /// <summary>
        /// From the hit on the tyres, their bands and the tabs stand still, in the held picture and under the panel. Only the one that hit
        /// out of the air behind a shelter comes down to the ground. The next run begins with a clear hill.
        /// </summary>
        [Test]
        public void EverythingStandsStillUnderThePanel()
        {
            AreaData hill = Session.Course.Data(AreaId.Zone3);
            ShelterData shelter = hill.shelters[0];
            Stage.HeldLevel = 4;
            Stage.Enter(AreaId.Zone3, shelter.m - 4f, HillShelter.LaneU(hill, shelter.lane));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, OneLoop), Is.GreaterThan(0f), "a tyre hits");
            float phase = Stage.Tyres.ChevronPhase;
            int bands = Stage.Tyres.Marks.BandCount;
            List<float> tabs = Tabs(hill);
            Assert.That(bands, Is.GreaterThan(0));
            Assert.That(tabs.Exists(up => up > 0.9f), Is.True, "some tabs stand");
            var places = new Dictionary<Renderer, Vector3>();
            foreach (Renderer part in Models())
            {
                if (part.enabled)
                {
                    places.Add(part, part.transform.position);
                }
            }

            var falls = new List<TyreBody>();
            foreach (TyreBody tyre in Session.Tyres.Bodies)
            {
                if (HillShelter.IsFalling(hill, tyre.Lane, tyre.M))
                {
                    falls.Add(tyre);
                }
            }

            Assert.That(falls.Count, Is.EqualTo(1), "the tyre that hit him is in the air");
            Assert.That(falls[0].Lift, Is.GreaterThan(1f));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 6f), Is.GreaterThan(0f), "the panel opens");
            Stage.Run(1f);
            TyreBody landed = falls[0];
            landed.Lift = 0f;
            Vector3 before = Middle(falls[0]);
            Vector3 after = Middle(landed);
            int moved = 0;
            foreach (KeyValuePair<Renderer, Vector3> place in places)
            {
                bool fell = (place.Value - before).magnitude < 0.01f;
                moved += fell ? 1 : 0;
                Assert.That((place.Key.transform.position - (fell ? after : place.Value)).magnitude, Is.LessThan(0.01f), fell ? "it lies on the ramp" : "it stands");
            }

            Assert.That(moved, Is.EqualTo(1), "tyres that came down");
            Assert.That(Stage.Tyres.ChevronPhase, Is.EqualTo(phase), "the chevrons stand");
            Assert.That(Stage.Tyres.Marks.BandCount, Is.EqualTo(bands));
            Assert.That(Tabs(hill), Is.EqualTo(tabs), "the tabs stand");
            Session.Command(UiCommand.TryAgain, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 2f), Is.GreaterThan(0f), "back in the hall");
            Stage.Step();
            Assert.That(Stage.Tyres.Drawn + Stage.Tyres.Marks.BandCount + Stage.Tyres.Marks.TabCount, Is.EqualTo(0), "nothing of the hill is left");
            Assert.That(Tabs(hill).Exists(up => up > 0f), Is.False, "all tabs are folded");
        }

        /// <summary>
        /// LEVEL_DESIGN.md 2.3: when the camera looks down the hill, the roof over Tavi fades and comes back when it looks up again. The
        /// tabs of the lanes are seen in both directions.
        /// </summary>
        /// <param name="number">Number of the shelter.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ARoofThatHidesTaviFades(int number)
        {
            ShelterData shelter = StandInShelter(number);
            float u = HillShelter.LaneU(Session.Course.Data(AreaId.Zone3), shelter.lane);
            foreach (float yaw in new[] { 0f, 180f, 0f })
            {
                Stage.Put(AreaId.Zone3, shelter.m + 0.5f * HillShelter.Room, u, yaw);
                Stage.Step();
                Stage.Cut();
                Stage.Run(1f);
                string way = yaw > 0f ? "down the hill" : "up the hill";
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(Stage.View.Yaw + Stage.View.Turn, yaw)), Is.LessThan(5f), way);
                for (int i = 0; i < Session.Course.Data(AreaId.Zone3).shelters.Length; i++)
                {
                    Assert.That(Stage.Tyres.ShelterOpacity(i), i == number && yaw > 0f ? Is.LessThan(0.3f) : Is.EqualTo(1f), way + ", shelter " + i);
                }

                Assert.That(Stage.Tyres.Marks.TabCount, Is.GreaterThan(0), way + ", tabs in the picture");
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone));
        }

        /// <summary>The chevrons of the bands run with the tyres. With the setting for less motion they stand still, and so do the tabs.</summary>
        [Test]
        public void LessMotionStopsTheChevrons()
        {
            StandInShelter(1);
            var phases = new HashSet<float>();
            for (int i = 0; i < 30; i++)
            {
                Stage.Step();
                phases.Add(Stage.Tyres.ChevronPhase);
            }

            Assert.That(phases.Count, Is.EqualTo(30), "they run");
            Session.Progress.ApplySettings(data => data.lessMotion = true);
            for (int i = 0; i < 30; i++)
            {
                Stage.Step();
                Assert.That(Stage.Tyres.ChevronPhase, Is.EqualTo(0f), "they stand");
            }
        }

        // The models of the tyres, without the bands and the tabs.
        private List<Renderer> Models()
        {
            var parts = new List<Renderer>();
            foreach (Renderer part in Stage.Tyres.GetComponentsInChildren<Renderer>(true))
            {
                if (part.GetComponentInParent<TyreMarks>() == null)
                {
                    parts.Add(part);
                }
            }

            Assert.That(parts.Count, Is.EqualTo(TyreClock.MostTyres), "models of a tyre");
            return parts;
        }

        // How far every tab of the hill stands up.
        private List<float> Tabs(AreaData hill)
        {
            var up = new List<float>();
            for (int seam = 0; seam <= hill.lanes.count; seam++)
            {
                for (float m = hill.ramp.from; m < hill.ramp.to; m += TyreMarks.TabEvery)
                {
                    up.Add(Stage.Tyres.Marks.UpAt(m, hill.lanes.firstU + (0.5f - seam) * hill.lanes.width));
                }
            }

            return up;
        }

        private Vector3 Middle(in TyreBody tyre)
        {
            V3 at = Session.Tyres.MiddleOf(tyre);
            return new Vector3(at.X, at.Y, at.Z);
        }

        /// <summary>A row of tyres is heard once, 20 m before it is there, and the interface knows the nearest one that still comes.</summary>
        [Test]
        public void ATyreIsHeardAndPointedAt()
        {
            StandInShelter(1);
            var rows = new HashSet<int>();

            // The rows that were so near when he came were heard then.
            Nearest(rows);
            int before = rows.Count;
            int heard = 0, near = 0;
            var targets = new HashSet<string>();
            Session.Sounds.Play(SoundBoard.Land);
            for (int i = 0; i < 900; i++)
            {
                Stage.Step();
                heard += Session.Sounds.Last == SoundBoard.TyreRoll ? 1 : 0;
                Session.Sounds.Play(SoundBoard.Land);
                TyreBody? nearest = Nearest(rows);
                Assert.That(Session.Hud.DangerNear, Is.EqualTo(nearest.HasValue), "a tyre comes");
                if (nearest is TyreBody tyre)
                {
                    near++;
                    targets.Add(tyre.Row + " " + tyre.Lane);
                    Assert.That(Flat(Session.Course.ToWorld(AreaId.Zone3, tyre.M, tyre.U), Session.Hud.DangerAt), Is.LessThan(0.01f), "it points at the nearest tyre that comes");
                }
            }

            int came = rows.Count - before;
            TestContext.WriteLine(came + " rows, heard " + heard + " times, a tyre was near in " + near + " of 900 steps, " + targets.Count + " tyres");
            Assert.That(came, Is.GreaterThanOrEqualTo(3));
            Assert.That(heard, Is.EqualTo(came), "every row is heard once");
            Assert.That(near, Is.GreaterThan(100), "steps with a tyre near by");
            Assert.That(targets.Count, Is.GreaterThanOrEqualTo(3), "tyres it pointed at, one after the other");
        }

        // The nearest tyre within 40 m that still comes down to Tavi. The rows that are to be heard at this distance are put on the list.
        private TyreBody? Nearest(HashSet<int> heard)
        {
            TyreBody? found = null;
            float least = PointedFrom;
            foreach (TyreBody tyre in Session.Tyres.Bodies)
            {
                float ahead = tyre.M - Session.Tavi.M;
                if (tyre.Stage != TyreStage.Rolling || ahead <= 0f)
                {
                    continue;
                }

                if (ahead < HeardFrom)
                {
                    heard.Add(tyre.Row);
                }

                float away = new Vector2(ahead, tyre.U - Session.Tavi.U).magnitude;
                if (away < least)
                {
                    least = away;
                    found = tyre;
                }
            }

            return found;
        }

        /// <summary>
        /// V8 on the ramp: a runner who meets the corner of a shelter at 45 degrees slides along its wall, up the hill and down it, loses
        /// less than 0.2 s against a run beside it, and his body never goes into a wall of the scene.
        /// </summary>
        /// <param name="level">Level, held.</param>
        [TestCase(4)]
        [TestCase(20)]
        public void ARunnerSlidesAlongTheShelters(int level)
        {
            Stage.HeldLevel = level;
            Stage.Draws = false;
            AreaData hill = Session.Course.Data(AreaId.Zone3);
            Stage.Enter(AreaId.Zone3, 2f);
            var faults = new List<string>();
            float most = 0f;
            foreach (ShelterData shelter in hill.shelters)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    foreach (bool down in new[] { false, true })
                    {
                        string name = "shelter at m " + shelter.m + (side > 0 ? ", left" : ", right") + (down ? ", down" : ", up");
                        float middle = HillShelter.LaneU(hill, shelter.lane);
                        float corner = down ? shelter.m + shelter.length : shelter.m;
                        float wall = middle + side * (0.5f * hill.lanes.width + (WallCorner + CourseMap.RunnerRadius) * 0.7071f);
                        float free = Pass(corner, middle + side * hill.lanes.width, down, out bool _, out float _);
                        float took = Pass(corner, wall, down, out bool inside, out float ended);
                        most = Mathf.Max(most, took - free);
                        if (free < 0f || took < 0f || took - free >= MostLoss)
                        {
                            faults.Add(name + ": " + took + " s and " + free + " s beside it");
                        }

                        if (inside)
                        {
                            faults.Add(name + ": the body goes into a wall of the scene");
                        }

                        if ((ended - wall) * side < 0.05f)
                        {
                            faults.Add(name + ": he was not pushed aside, so there is no wall");
                        }
                    }
                }
            }

            TestContext.WriteLine("level " + level + ": " + most + " s lost at most");
            Assert.That(faults, Is.Empty);
        }

        // Seconds from 5 m before a corner to 2 m behind it. It begins when no tyre comes near that way.
        private float Pass(float corner, float u, bool down, out bool inside, out float endsAt)
        {
            float way = down ? -1f : 1f;
            float yaw = down ? 180f : 0f;
            int walls = LayerMask.GetMask("Default", "CameraBlocker");
            Stage.LetGo();
            Stage.Put(AreaId.Zone3, 2f, 0f, 0f);
            Assert.That(Stage.RunUntil(() => IsQuiet(corner, u), 2f * OneLoop), Is.GreaterThan(0f), "a moment without a tyre");
            Stage.Put(AreaId.Zone3, corner - 5f * way, u, yaw);
            Stage.Head(yaw);
            bool touched = false;
            float took = Stage.RunUntil(() =>
            {
                V3 feet = Session.Tavi.Feet;
                touched |= Physics.CheckSphere(new Vector3(feet.X, feet.Y + BodyMiddle, feet.Z), BodyRadius, walls, QueryTriggerInteraction.Ignore);
                return (Session.Tavi.M - corner) * way >= 2f || Session.Phase != RunPhase.Zone;
            }, 6f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "no tyre came");
            inside = touched;
            endsAt = Session.Tavi.U;
            return took;
        }

        private bool IsQuiet(float corner, float u)
        {
            foreach (TyreBody tyre in Session.Tyres.Bodies)
            {
                if (Mathf.Abs(tyre.U - u) < 2.8f && tyre.M > corner - 8f && tyre.M < corner + 19f)
                {
                    return false;
                }
            }

            return true;
        }

        // Every tyre of the rules that is neither beside the camera nor far up the hill is drawn, and what is drawn is at the place of a tyre.
        private void PictureIsRight(AreaData hill, List<Renderer> parts)
        {
            V3 eye = Stage.View.Eye;
            var from = new Vector3(eye.X, eye.Y, eye.Z);
            var places = new List<Vector3>();
            int expected = 0;
            foreach (TyreBody tyre in Session.Tyres.Bodies)
            {
                V3 at = Session.Tyres.MiddleOf(tyre);
                places.Add(new Vector3(at.X, at.Y, at.Z));
                expected += (places[places.Count - 1] - from).magnitude > 6f && at.Z - eye.Z < SeenWhole ? 1 : 0;
            }

            int drawn = 0;
            foreach (Renderer part in parts)
            {
                if (part.enabled)
                {
                    drawn++;
                    Assert.That(places.Exists(at => (at - part.transform.position).magnitude < 0.01f), Is.True, "a tyre is drawn at " + part.transform.position);
                }
            }

            Assert.That(drawn, Is.InRange(expected, places.Count), "tyres in the picture");
            Assert.That(Stage.Tyres.Drawn, Is.EqualTo(drawn));
            int bands = 0;
            foreach (MarkArea mark in Session.Danger.Marks)
            {
                if (mark.Area != AreaId.Zone3)
                {
                    continue;
                }

                bands++;
                Assert.That(mark.HalfU, Is.EqualTo(0.5f * hill.lanes.width).Within(0.001f), "a band fills its lane");
                foreach (ShelterData shelter in hill.shelters)
                {
                    bool lies = Mathf.Abs(mark.U - HillShelter.LaneU(hill, shelter.lane)) < 1f && mark.M + mark.HalfM > shelter.m + 0.01f &&
                        mark.M - mark.HalfM < shelter.m + shelter.length - 0.01f;
                    Assert.That(lies, Is.False, "a band on the shelter at m " + shelter.m);
                }
            }

            Assert.That(bands, Is.GreaterThan(0));
            Assert.That(Stage.Tyres.Marks.BandCount, Is.EqualTo(bands), "bands in the picture");
            Assert.That(Stage.Tyres.Marks.TabCount, Is.GreaterThan(0), "tabs in the picture");
        }

        private ShelterData StandInShelter(int number)
        {
            AreaData hill = Session.Course.Data(AreaId.Zone3);
            ShelterData shelter = hill.shelters[number];
            Stage.HeldLevel = 4;
            Stage.Enter(AreaId.Zone3, shelter.m + 0.5f * HillShelter.Room, HillShelter.LaneU(hill, shelter.lane));
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "Tavi is in the run");
            return shelter;
        }

        private bool Covered(float m, float u)
        {
            foreach (MarkArea mark in Session.Danger.Marks)
            {
                if (mark.Area == AreaId.Zone3 && Mathf.Abs(mark.M - m) <= mark.HalfM && Mathf.Abs(mark.U - u) <= mark.HalfU)
                {
                    return true;
                }
            }

            return false;
        }

        // Seconds until the middle of the next tyre of a lane is at a place.
        private float Coming(float m, float u)
        {
            float speed = Session.Course.Data(AreaId.Zone3).tyres.speed;
            float soonest = float.MaxValue;
            foreach (TyreBody tyre in Session.Tyres.Bodies)
            {
                if (Mathf.Abs(tyre.U - u) < 1f && tyre.M > m - 3f)
                {
                    soonest = Mathf.Min(soonest, (tyre.M - m) / speed);
                }
            }

            return soonest;
        }
    }
}
