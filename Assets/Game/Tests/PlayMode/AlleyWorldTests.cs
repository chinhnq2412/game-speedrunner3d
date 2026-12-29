using System.Collections.Generic;
using System.Linq;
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
    /// Gust Alley in the scene: the automatic player gets through, the picture shows the wind that the rules have, who is blown off the deck
    /// is seen falling into the clouds and gets the panel of a fall, and the road ends at the shut gate behind the zone.
    /// </summary>
    public sealed class AlleyWorldTests : WorldFixture
    {
        private const float Gone = KnockOutTimeline.Gone;
        private const float Slack = 0.02f;

        // Columns 3 and 5 are open; the wind of the first one blows to the hill side, that of the other to the sky.
        private const float ColumnToHill = 45f, ColumnToSky = 81f, Railed = 9f, Pocket = 36f;

        private WindView _wind;

        private WindView Wind => _wind != null ? _wind : _wind = ViewOf<WindView>(AreaId.Zone4);

        /// <summary>
        /// V4 for zone 4: the automatic player waits in the pockets, leans against the wind and takes the prize of 16 Medals on plaza 4.
        /// </summary>
        /// <param name="level">Level, held.</param>
        [TestCase(5)]
        [TestCase(12)]
        [TestCase(20)]
        [TestCase(52)]
        public void TheAlleyCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            GoData go = Session.Course.Data(AreaId.Plaza3).go;
            Stage.Enter(AreaId.Plaza3, go.lineM - 3f, go.u);
            RunPilot pilot = Stage.Pilot();
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza4;
            pilot.Begin();
            float took = Stage.Drive(pilot, () => Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut, 120f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends; he is in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "blown off at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza4));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(4)), "Medals");
            TestContext.WriteLine("level " + level + ": " + Session.Rules.ZoneTimes[3] + " s in zone 4");
        }

        /// <summary>
        /// The picture has the wind of the rules in every step: a lamp is coral exactly while it blows, aqua for the first 0.3 s of the pause
        /// and amber after that, its ring fills before the way opens, the ribbons are seen only in a gust, and the blades never stand still.
        /// </summary>
        [Test]
        public void ThePictureShowsTheWindOfTheRules()
        {
            WindData data = Session.Course.Data(AreaId.Zone4).wind;
            Stage.Enter(AreaId.Zone4, Pocket);
            var seen = new Dictionary<LampSign, float>();
            float turned = 0f;
            float fullest = 0f;
            float before = Wind.Turn;
            float pause = data.calm + data.spin;
            for (float time = 0f; time < 3f * (data.gust + pause); time += Dt)
            {
                Stage.Step();
                WindPhase phase = Session.Danger.Wind;
                LampSign sign = Wind.Lamps.Sign;
                seen[sign] = (seen.TryGetValue(sign, out float so) ? so : 0f) + Dt;
                Assert.That(sign == LampSign.Stop, Is.EqualTo(phase.Blows), "coral means that it blows, " + time);
                if (sign == LampSign.Go)
                {
                    Assert.That(pause - phase.NextIn, Is.LessThan(WindView.GoLasts + Dt), "aqua only at the start of a pause");
                    Assert.That(Wind.RibbonsShown, Is.Zero, "no streak crosses the deck while the lamp says go, " + time);
                }

                fullest = Mathf.Max(fullest, Wind.Lamps.Ring01);
                Assert.That(Wind.Lamps.Ring01 > 0f, Is.EqualTo(phase.Blows && phase.EndsIn < LampFaces.RingLasts), "the ring, " + time);
                Assert.That(Mathf.DeltaAngle(before * Mathf.Rad2Deg, Wind.Turn * Mathf.Rad2Deg), Is.GreaterThan(0f), "the blades turn on, " + time);
                turned += Mathf.DeltaAngle(before * Mathf.Rad2Deg, Wind.Turn * Mathf.Rad2Deg) / 360f;
                before = Wind.Turn;
                if (phase.Blows && phase.EndsIn < data.gust - 0.3f && phase.EndsIn > WindView.DiesFrom)
                {
                    Assert.That(Wind.Strength, Is.EqualTo(1f), "the ribbons are there, " + time);
                    Assert.That(Wind.RibbonsShown, Is.InRange(2, 6), "columns with ribbons, " + time);
                }

                if (!phase.Blows && phase.NextIn < pause - 0.3f)
                {
                    Assert.That(Wind.RibbonsShown, Is.Zero, "nothing flies in still air, " + time);
                }
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "nobody is blown out of a pocket");
            Assert.That(fullest, Is.GreaterThan(0.9f), "the ring fills");
            Assert.That(turned, Is.GreaterThan(4f), "turns of a fan");
            Assert.That(seen[LampSign.Stop], Is.EqualTo(3f * data.gust).Within(0.1f));
            Assert.That(seen[LampSign.Go], Is.EqualTo(3f * WindView.GoLasts).Within(0.1f));
            Assert.That(seen[LampSign.Late], Is.EqualTo(3f * (pause - WindView.GoLasts)).Within(0.1f));
        }

        /// <summary>
        /// Who stands still in an open column is blown off its edge, falls into the clouds and is gone, and the panel names the fall. The
        /// camera stays above the deck and looks after him. In the first two columns the railing holds him.
        /// </summary>
        /// <param name="m">Where he stands.</param>
        /// <param name="side">1 when the wind blows him to the hill side, -1 to the sky.</param>
        [TestCase(ColumnToHill, 1f)]
        [TestCase(ColumnToSky, -1f)]
        public void TheWindBlowsHimOffTheDeck(float m, float side)
        {
            Stage.HeldLevel = 4;
            Stage.Enter(AreaId.Zone4, m);
            float road = Session.Course.RoadY(Session.Tavi.Feet.Z);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 6f), Is.GreaterThan(0f), "the wind takes him");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Fall));
            Assert.That(Session.Tavi.U * side, Is.GreaterThan(3f), "over the edge to which it blows");
            Assert.That(Session.Rules.KnockOut.Falling, Is.True);
            float deepest = 0f;
            bool inPicture = true;
            float time = 0f;
            Assert.That(Stage.RunUntil(() =>
            {
                time += Dt;
                Assert.That(Stage.View.Eye.Y, Is.GreaterThan(road + 1f), "the camera stays above the deck, " + time);
                deepest = Mathf.Min(deepest, Session.Tavi.Feet.Y - road);
                if (time < Gone - Slack)
                {
                    inPicture &= Stage.View.TryProject(Session.Tavi.Feet, out _, out float y, out _) && y > 0f;
                    Assert.That(BodyIsShown(), Is.True, "he is seen while he falls, " + time);
                }
                else if (time > Gone + Slack)
                {
                    Assert.That(BodyIsShown(), Is.False, "the cloud has closed over him, " + time);
                }

                return Session.Phase == RunPhase.Result;
            }, 4f), Is.GreaterThan(0f), "the panel opens");
            Assert.That(inPicture, Is.True, "the camera looks after him");
            Assert.That(deepest, Is.LessThan(-4f), "metres below the deck");
            Assert.That(Session.Result.Banked, Is.False);
            Session.Command(UiCommand.TryAgain, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 2f), Is.GreaterThan(0f), "back in the hall");
            Stage.Step();
            Assert.That(BodyIsShown(), Is.True, "and he is there again");
        }

        /// <summary>Whoever runs or jumps over an open edge at top speed, on either side, is out once and gets the panel of a fall like everybody else.</summary>
        /// <param name="yaw">Heading; the left side is the hill.</param>
        /// <param name="jumps">He jumps before the edge.</param>
        [TestCase(-60f, false)]
        [TestCase(-60f, true)]
        [TestCase(60f, false)]
        [TestCase(60f, true)]
        public void HeFallsAtTopSpeedToo(float yaw, bool jumps)
        {
            Stage.HeldLevel = 52;
            Stage.Enter(AreaId.Zone4, 37f, 0f);
            Stage.Head(0f);
            Stage.RunUntil(() => Session.Tavi.M > 41f, 3f);
            Stage.Head(yaw);
            if (jumps)
            {
                Stage.Jump();
            }

            int hits = 0;
            float took = Stage.RunUntil(() =>
            {
                hits += (Session.Events & RunEvents.KnockedOut) != 0 ? 1 : 0;
                return Session.Panels > 0;
            }, 6f);
            Assert.That(took, Is.GreaterThan(0f), "the panel opens; he is in " + Session.Tavi.Area + " at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(hits, Is.EqualTo(1), "out once");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Fall));
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result));
        }

        /// <summary>A pause in the middle of a gust holds the wind, its lamps and its ribbons, and afterwards the gust goes on where it was.</summary>
        [Test]
        public void APauseHoldsTheGust()
        {
            Stage.Enter(AreaId.Zone4, Pocket);
            Assert.That(Stage.RunUntil(() => Session.Danger.Wind.Blows && Session.Danger.Wind.EndsIn < 0.7f, 6f), Is.GreaterThan(0f), "a gust");
            Session.Command(UiCommand.Pause, 0);
            Stage.Step();
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
            float left = Session.Danger.Wind.EndsIn;
            float turn = Wind.Turn;
            Stage.Run(2f);
            Assert.That(Session.Danger.Wind.EndsIn, Is.EqualTo(left), "seconds of the gust");
            Assert.That(Wind.Turn, Is.EqualTo(turn), "the blades");
            Assert.That(Wind.Lamps.Sign, Is.EqualTo(LampSign.Stop));
            Session.Command(UiCommand.Resume, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Zone, 5f), Is.GreaterThanOrEqualTo(0f), "he runs again");
            Assert.That(Stage.RunUntil(() => !Session.Danger.Wind.Blows, 3f), Is.InRange(left - 0.1f, left + 0.1f), "and the gust ends");
        }

        /// <summary>With Calm dangers a round of the wind takes a quarter longer, and the lamps still tell exactly what it does.</summary>
        [Test]
        public void CalmDangersSlowTheLampsWithTheWind()
        {
            Session.Progress.ApplySettings(data => data.calmDangers = true);
            Stage.Enter(AreaId.Zone4, Pocket);
            WindData data = Session.Course.Data(AreaId.Zone4).wind;
            Assert.That(Stage.RunUntil(() => Session.Danger.Wind.Blows, 6f), Is.GreaterThanOrEqualTo(0f));
            Assert.That(Stage.RunUntil(() => !Session.Danger.Wind.Blows, 6f), Is.GreaterThan(0f));
            float blows = 0f, round = 0f;
            bool Same()
            {
                round += Dt;
                blows += Session.Danger.Wind.Blows ? Dt : 0f;
                Assert.That(Wind.Lamps.Sign == LampSign.Stop, Is.EqualTo(Session.Danger.Wind.Blows), "coral means that it blows");
                return false;
            }

            float whole = (data.gust + data.calm + data.spin) / DangerClock.CalmPace;
            Stage.RunUntil(Same, 2f * whole);
            Assert.That(round, Is.EqualTo(2f * whole).Within(0.05f));
            Assert.That(blows, Is.EqualTo(2f * data.gust / DangerClock.CalmPace).Within(0.05f), "seconds of wind in two rounds");
        }

        /// <summary>He leans against each gust, and the camera does not go after his legs: the picture keeps its heading, and so does the stick.</summary>
        [Test]
        public void ThePictureDoesNotSwingWithTheGusts()
        {
            Stage.HeldLevel = 12;
            Stage.Enter(AreaId.Zone4, 1f);
            WindData data = Session.Course.Data(AreaId.Zone4).wind;
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            float most = 0f, swing = 0f, leans = 0f;
            float before = Stage.View.Yaw;
            bool wasCarried = false;
            Stage.Drive(pilot, () =>
            {
                bool carried = Session.Danger.Wind.Blows && WindClock.ColumnAt(data, Session.Tavi.M) >= 0;
                float turned = Mathf.Abs(Mathf.DeltaAngle(before, Stage.View.Yaw));
                swing = carried && wasCarried ? Mathf.Max(swing, turned) : swing;
                leans = carried ? Mathf.Max(leans, Mathf.Abs(Mathf.DeltaAngle(0f, Session.Tavi.Yaw))) : leans;
                most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(0f, Stage.View.Yaw)));
                before = Stage.View.Yaw;
                wasCarried = carried;
                return Session.Tavi.Area != AreaId.Zone4 || Session.Phase != RunPhase.Zone;
            }, 90f);
            TestContext.WriteLine("he leans " + leans + " degrees, the picture turns " + most);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Plaza), "he gets through");
            Assert.That(leans, Is.GreaterThan(10f), "he leans against it");
            Assert.That(swing, Is.LessThan(0.01f), "degrees in a step in a gust");
            Assert.That(most, Is.LessThan(20f), "degrees in the whole alley");
        }

        /// <summary>Who comes out of a snow hut is led by a script: his legs run at their pace all the same. Tavi, thrown by the powder, does not run in the air.</summary>
        [Test]
        public void WhoComesOutOfAHutRuns()
        {
            var state = new RunnerState { Mode = RunnerMode.Scripted, Velocity = new V3(-3.5f, 0f, 0f), Area = AreaId.Zone4 };
            Assert.That(RunnerPoses.Of(new RunnerLook { State = state, Crew = true, Speed = 3.5f, TopSpeed = 10f }), Is.EqualTo(RunnerPose.Gait));
            Assert.That(RunnerPoses.Of(new RunnerLook { State = state, Speed = 3.5f, TopSpeed = 10f }), Is.EqualTo(RunnerPose.Idle), "Tavi at the top of a throw");
            var track = new RunnerTrack();
            track.Cut(state);
            for (int i = 0; i < 10; i++)
            {
                state.Feet = new V3(state.Feet.X + (state.Velocity.X * Dt), 0f, 0f);
                track.Record(state, 0, 0f, 0f, Dt);
            }

            float half = track.Look(1f, 10f).Stride;
            track.Record(state, 0, 0f, 0f, Dt);
            Assert.That(track.Look(1f, 10f).Stride, Is.GreaterThan(half), "the legs go on");
        }

        /// <summary>The first two columns have a railing on the side to which the wind blows: there he learns it without a loss.</summary>
        [Test]
        public void ARailingHoldsHimInTheFirstColumns()
        {
            Stage.HeldLevel = 4;
            foreach (float m in new[] { Railed, Railed + 18f })
            {
                Stage.Enter(AreaId.Zone4, m);
                float farthest = 0f;
                Stage.RunUntil(() =>
                {
                    farthest = Mathf.Max(farthest, Session.Tavi.U);
                    return false;
                }, 6f);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "m " + m);
                Assert.That(farthest, Is.InRange(2f, 3f), "the wind pushes him against it, m " + m);
            }
        }

        /// <summary>Each gust is heard before it comes and when it comes, from the fans of the column that he runs to; elsewhere nobody hears them.</summary>
        [Test]
        public void EachGustIsHeardBeforeItComes()
        {
            Stage.Enter(AreaId.Zone4, Pocket);
            Assert.That(Stage.RunUntil(() => Session.Danger.Wind.Blows, 6f), Is.GreaterThan(0f));
            Assert.That(Stage.RunUntil(() => !Session.Danger.Wind.Blows, 6f), Is.GreaterThan(0f));
            Assert.That(Stage.RunUntil(() => Session.Sounds.Last == SoundBoard.FanSpin, 3f), Is.GreaterThan(0f), "the fans spin up");
            Assert.That(Session.Danger.Wind.NextIn, Is.EqualTo(SoundCaption.SpinSounds).Within(0.05f), "seconds before the gust");
            Assert.That(Stage.RunUntil(() => Session.Danger.Wind.Blows, 3f), Is.GreaterThan(0f));
            Assert.That(Session.Sounds.Last, Is.EqualTo(SoundBoard.WindGust), "and the gust in its first step");
            Stage.Enter(AreaId.Plaza3, 8f);
            Stage.RunUntil(() =>
            {
                Assert.That(Session.Sounds.Last, Is.Not.EqualTo(SoundBoard.FanSpin).And.Not.EqualTo(SoundBoard.WindGust), "on the plaza");
                return false;
            }, 5f);
        }

        /// <summary>
        /// The ribbons of a column lie over it and blow to the edge without a railing, and the picture of the wind goes with its zone: nothing
        /// of it is drawn from the hall.
        /// </summary>
        [Test]
        public void TheRibbonsLieOverTheirColumns()
        {
            AreaData alley = Session.Course.Data(AreaId.Zone4);
            List<Renderer> ribbons = Wind.GetComponentsInChildren<Renderer>(true).Where(part => part.name.StartsWith("Gust ")).ToList();
            Assert.That(ribbons.Count, Is.EqualTo(alley.wind.push.Length));
            for (int i = 0; i < ribbons.Count; i++)
            {
                V3 middle = Session.Course.ToWorld(AreaId.Zone4, WindClock.StartOf(alley.wind, i) + 0.5f * alley.wind.length, 0f);
                Vector3 at = ribbons[i].transform.position;
                Assert.That(new Vector3(at.x - middle.X, at.y - middle.Y, at.z - middle.Z).magnitude, Is.LessThan(0.01f), ribbons[i].name);
            }

            Session.OpenHall("S0");
            Stage.Step();
            Assert.That(Wind.gameObject.activeInHierarchy, Is.False, "the zone is far away");
        }

        /// <summary>With less motion nothing runs across the picture: the ribbons only come and go, and the streamers do not flutter.</summary>
        [Test]
        public void LessMotionCalmsTheAir()
        {
            Session.Progress.ApplySettings(data => data.lessMotion = true);
            Stage.Enter(AreaId.Zone4, Pocket);
            Assert.That(Stage.RunUntil(() => Session.Danger.Wind.Blows && Wind.RibbonsShown > 0, 6f), Is.GreaterThan(0f), "a gust");
            Renderer ribbon = Wind.GetComponentsInChildren<Renderer>().First(part => part.enabled && part.name.StartsWith("Gust "));
            Renderer moving = Wind.GetComponentsInChildren<Renderer>().First(part => part.name == "Blades and streamers");
            Assert.That(ribbon.sharedMaterial.GetFloat("_Still"), Is.EqualTo(1f));
            Assert.That(moving.sharedMaterial.GetFloat("_Clock"), Is.Zero);
        }

        private bool BodyIsShown()
        {
            return Stage.Tavi.Body.gameObject.activeInHierarchy && Stage.Tavi.Body.GetComponentsInChildren<Renderer>().Any(part => part.enabled);
        }
    }
}
