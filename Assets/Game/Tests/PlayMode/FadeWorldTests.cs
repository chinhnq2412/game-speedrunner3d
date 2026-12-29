using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Keys;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Fade Bridge in the scene: the automatic player gets over it, the keys shake, fall and come back as the rules have it, whoever stops goes
    /// down with them, he hears them come nearer, and the strip beside its first rows shows a whole fall.
    /// </summary>
    public sealed class FadeWorldTests : WorldFixture
    {
        private const float OnTheFirst = 20f, OnTheIsland = 140f;

        // Fall that a state of the texture may be off by: two steps of the game and one step of its byte.
        private const float Slack = (2f * Dt / FadeView.FallLasts) + 0.006f;

        private FadeView _view;

        private FadeView View => _view != null ? _view : _view = ViewOf<FadeView>(AreaId.Zone7);

        private FadeData Fade => Session.Course.Data(AreaId.Zone7).fade;

        private FadeClock Clock => Session.Clocks.OfType<FadeClock>().Single(clock => clock.Zone == Road.NumberOf(AreaId.Zone7));

        /// <summary>V4 for zone 7: the automatic player gets over the bridge and takes the prize on plaza 7.</summary>
        /// <param name="level">Level, held.</param>
        [TestCase(26)]
        [TestCase(29)]
        [TestCase(52)]
        public void TheBridgeCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            GoData go = Session.Course.Data(AreaId.Plaza6).go;
            Stage.Enter(AreaId.Plaza6, go.lineM - 3f, go.u);
            RunPilot pilot = Stage.Pilot();
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza7;
            pilot.Begin();
            float took = Stage.Drive(pilot, () => Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut, 60f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends; he is in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "he fell at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza7));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(7)), "Medals");
        }

        /// <summary>
        /// The picture has the fall of the rules: rows go in order as he runs on, each shakes before, is on its way down after, and is out of the
        /// picture a moment later; the rows of the island and of the section behind it never move.
        /// </summary>
        [Test]
        public void TheKeysFallAsTheRulesHaveIt()
        {
            Stage.HeldLevel = QuickEnough(AreaId.Zone7);
            Stage.Enter(AreaId.Zone7, 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            float[] rows = { 1f, 9f, 17f, 41f };
            var shook = new bool[rows.Length];
            var fell = new float[rows.Length];
            for (float time = Dt; time < 5f; time += Dt)
            {
                Stage.Drive(pilot, () => true, Dt);
                for (int i = 0; i < rows.Length; i++)
                {
                    // By the clock and not by the row: a key that he has touched goes earlier.
                    KeyState state = StateOf(KeyAt(rows[i]));
                    float gone = Clock.FallenFor(rows[i], AcrossAt(rows[i]));
                    string at = "row at m " + rows[i] + ", " + gone + " s after its fall";
                    shook[i] |= state.Shake > 0f && state.Drop == 0f;
                    fell[i] = state.Drop > 0f && fell[i] == 0f ? time : fell[i];
                    Assert.That(state.Drop, Is.EqualTo(Mathf.Clamp01(gone / FadeView.FallLasts)).Within(Slack), at);
                    Assert.That(state.Shake, Is.EqualTo(Mathf.Clamp01(1f + (gone / FadeView.ShakeLasts))).Within(2f * Slack), at);
                }

                Assert.That(StateOf(KeyAt(OnTheIsland)).Drop, Is.Zero, "the island is solid");
                Assert.That(StateOf(KeyAt(200f)).Drop, Is.Zero, "the second section sleeps");
            }

            Assert.That(shook, Is.All.True, "they shake first");
            Assert.That(fell, Is.All.GreaterThan(0f), "all of them fall");
            Assert.That(fell, Is.Ordered, "one after the other");
        }

        /// <summary>Who stands still goes down with his key: the run ends with a fall, and the panel says so.</summary>
        [Test]
        public void WhoStopsGoesDown()
        {
            StandInTheMiddle(OnTheFirst);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 6f), Is.GreaterThan(Fade.touched - (3f * Dt)), "his key falls, and not before its time");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Fall));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 8f), Is.GreaterThan(0f), "the panel opens");
            Assert.That(Session.Result.Banked, Is.False);
        }

        /// <summary>
        /// Whom the fall catches at full speed goes on over rows that are falling themselves. The camera knows from the start where he goes down.
        /// </summary>
        [Test]
        public void TheCameraLooksWhereHeGoesDown()
        {
            Stage.HeldLevel = 20;
            StandInTheMiddle(1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => Session.Phase == RunPhase.KnockOut, 20f), Is.GreaterThan(0f), "at this level the fall catches him");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Fall));
            V3 from = Session.Tavi.Feet, told = Session.RestsAt;
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 8f), Is.GreaterThan(0f), "the panel opens");
            TestContext.WriteLine("he falls on for " + Flat(from, Session.Tavi.Feet) + " m, the camera was told a place " + Flat(told, Session.Tavi.Feet) + " m away from it");
            Assert.That(Flat(told, Session.Tavi.Feet), Is.LessThan(0.3f));
        }

        /// <summary>
        /// With the Safety bar he comes back to the gate once, and the others line up before the bridge in the same step: in the first picture
        /// after the cut they stand at their new places already.
        /// </summary>
        [Test]
        public void TheOthersLineUpBehindTheCut()
        {
            Session.Progress.ApplySettings(data => data.safetyBar = true);
            Stage.HeldLevel = QuickEnough(AreaId.Zone7);
            Stage.Enter(AreaId.Zone7, 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => Session.Tavi.M > 40f, 20f), Is.GreaterThan(0f), "he runs onto the bridge");
            Stage.Head(90f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.FreeReturn) != 0, 6f), Is.GreaterThan(0f), "over the side, and back");
            Stage.LetGo();
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza6), "in the gate, on solid ground");
            Assert.That(Clock.IsAwake(0), Is.False, "the bridge sleeps");
            CrewView[] before = Session.Crew.Crew.ToArray();
            Assert.That(before.Count(mate => mate.Drawn && mate.State.Area == AreaId.Zone7 && mate.State.M > 20f && mate.State.M < 35f), Is.EqualTo(2), "the first two wait behind the gate, in his picture");
            Stage.Run(Dt);
            foreach (CrewView mate in Session.Crew.Crew)
            {
                Assert.That(!mate.Drawn || Flat(before[mate.Id].State.Feet, mate.State.Feet) < 1f, Is.True, Session.Crew.Roster[mate.Id].name + " jumps a step after the cut");
            }
        }

        /// <summary>Who rests on the island sits. Up again it runs, whatever it did before.</summary>
        [Test]
        public void WhoRestsSits()
        {
            var state = new RunnerState { Grounded = true, Area = AreaId.Zone7 };
            Assert.That(RunnerPoses.Of(new RunnerLook { State = state, Crew = true, Sits = true, LandTime = 9f, TopSpeed = 10f }), Is.EqualTo(RunnerPose.Sit));
            Assert.That(RunnerPoses.Of(new RunnerLook { State = state, Crew = true, Sits = true, LandTime = 9f, Speed = 8f, TopSpeed = 10f }), Is.EqualTo(RunnerPose.Gait));
            Assert.That(RunnerAnimator.StateNames, Is.EqualTo(System.Enum.GetNames(typeof(RunnerPose))), "one state of the animator for each pose");
        }

        /// <summary>Three seconds after he has solid ground the rules have all rows back, and so has the picture in the same step: they rise before,
        /// without coral.</summary>
        [Test]
        public void TheRowsComeBack()
        {
            Stage.HeldLevel = 40;
            StandInTheMiddle(100f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => Session.Tavi.M > OnTheIsland, 10f), Is.GreaterThan(0f), "he reaches the island");
            Stage.LetGo();
            Assert.That(StateOf(KeyAt(1f)).Drop, Is.GreaterThan(0f));
            int key = KeyAt(1f);
            float down = StateOf(key).Drop, before = down, rose = 0f;
            float took = Stage.RunUntil(
                () =>
                {
                    KeyState state = StateOf(key);
                    before = down;
                    down = state.Drop;
                    rose += down > 0f && down < before ? Dt : 0f;
                    Assert.That(down < before && state.Shake > 0f, Is.False, "it comes back without coral");
                    return !Clock.IsAwake(0);
                },
                Fade.back + 0.5f);
            Assert.That(took, Is.GreaterThan(0f), "the rules have them back");
            Assert.That(rose, Is.EqualTo(FadeView.RiseLasts).Within(0.1f), "seconds in which it rises");
            for (float m = 1f; m < 130f; m += 2f)
            {
                KeyState state = StateOf(KeyAt(m));
                Assert.That(state.Drop, Is.Zero, "m " + m);
                Assert.That(state.Shake, Is.Zero, "m " + m);
            }
        }

        /// <summary>He hears the road go behind him: crackles again and again while it falls near him, none before it is awake.</summary>
        [Test]
        public void HeHearsTheRoadGo()
        {
            Stage.Enter(AreaId.Plaza6, 18f);
            Stage.Run(0.5f);
            Assert.That(Session.Sounds.Last, Is.Not.EqualTo(SoundBoard.FadeCrackle));
            Stage.HeldLevel = QuickEnough(AreaId.Zone7);
            Stage.Enter(AreaId.Zone7, 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            int crackles = 0;
            Stage.Drive(pilot, () => Crackled(ref crackles) && false, 4f);
            Assert.That(crackles, Is.InRange(3, 7), "crackles in 4 s");
        }

        /// <summary>The road goes on falling when he is off it, and he hears that until its last row has gone, but he feels it no more.</summary>
        [Test]
        public void HeHearsItToItsEnd()
        {
            Stage.HeldLevel = QuickEnough(AreaId.Zone7);
            Stage.Enter(AreaId.Zone7, 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => Session.Tavi.M > 131f && Session.Tavi.Grounded, 15f), Is.GreaterThan(0f), "he reaches the island");
            float left = 130f - Clock.FrontOf(0);
            Assert.That(left, Is.InRange(1f, 40f), "metres that still fall");
            Stage.LetGo();
            Session.Sounds.Play(SoundBoard.Click);
            int crackles = 0;
            Stage.RunUntil(() => Session.Sounds.Last == SoundBoard.FadeTick || (Crackled(ref crackles) && false), (left / Fade.speed) + 0.2f);
            Assert.That(Session.Sounds.Last, Is.Not.EqualTo(SoundBoard.FadeTick), "nothing comes nearer on solid ground");
            Assert.That(crackles, Is.InRange(Mathf.FloorToInt(left / 8f), Mathf.CeilToInt(left / 8f)), "one for each 8 m");
            Assert.That(Stage.RunUntil(() => Crackled(ref crackles), 1f), Is.EqualTo(-1f), "then it is quiet");
        }

        /// <summary>
        /// Beside the first rows of the bridge a strip of the same keys shakes, falls row after row until nothing is left, and is whole again, over
        /// and over. It shows from the plaza, nobody can walk on it, and far away it is not drawn.
        /// </summary>
        /// <param name="calm">Whether the player has calm dangers: then it takes its time as the road does.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheStripShowsAWholeFall(bool calm)
        {
            Session.Progress.ApplySettings(data => data.calmDangers = calm);
            var strip = View.GetComponentInChildren<FadeStrip>(true);
            Assert.That(strip, Is.Not.Null);
            Stage.Enter(AreaId.Plaza6, 6f);
            Assert.That(strip.Triangles, Is.GreaterThan(0));
            V3 place = Session.Course.ToWorld(AreaId.Zone7, FadeStrip.FromM, FadeStrip.SideU);
            Assert.That(Vector3.Distance(strip.transform.position, new Vector3(place.X, place.Y, place.Z)), Is.LessThan(0.01f));

            float loop = FadeView.StripLasts(Fade, Clock.Pace);
            var shook = new bool[FadeStrip.Rows];
            var fell = new float[FadeStrip.Rows];
            int mostDown = 0;
            for (float time = Dt; time < loop - Dt; time += Dt)
            {
                Stage.Step();
                Assert.That(strip.Shown.enabled, Is.True);
                int down = 0;
                for (int row = 0; row < FadeStrip.Rows; row++)
                {
                    KeyState state = strip.StateOf(row);
                    shook[row] |= state.Shake > 0f && state.Drop == 0f;
                    fell[row] = state.Drop > 0f && fell[row] == 0f ? time : fell[row];
                    down += state.Drop == 1f ? 1 : 0;
                }

                mostDown = Mathf.Max(mostDown, down);
            }

            Assert.That(shook, Is.All.True, "every row shakes first");
            Assert.That(mostDown, Is.EqualTo(FadeStrip.Rows), "rows out of the picture at once");
            for (int row = 0; row < FadeStrip.Rows; row++)
            {
                float fallsAt = (1f + (row * FadeStrip.RowDepth / Fade.speed)) / Clock.Pace;
                Assert.That(fell[row], Is.EqualTo(fallsAt).Within(3f * Dt), "seconds until row " + row + " falls");
            }

            Stage.Step(3);
            for (int row = 0; row < FadeStrip.Rows; row++)
            {
                Assert.That(strip.StateOf(row).Drop, Is.Zero, "whole again, row " + row);
            }

            Stage.Enter(AreaId.Zone4, 20f);
            Stage.Run(0.1f);
            Assert.That(strip.Shown.enabled, Is.False);
        }

        /// <summary>The camera stands further back in this zone, so that he sees the road that is left.</summary>
        [Test]
        public void TheCameraStepsBack()
        {
            Stage.Enter(AreaId.Zone7, OnTheIsland);
            Stage.Run(1.5f);
            float far = Flat(Stage.View.Eye, Session.Tavi.Feet);
            Stage.Enter(AreaId.Zone4, 2f);
            Stage.Run(1.5f);
            Assert.That(far, Is.EqualTo(Flat(Stage.View.Eye, Session.Tavi.Feet) + 2f).Within(0.3f));
        }

        // The road winds: 20 m along it u 0 is beside it already.
        private void StandInTheMiddle(float m)
        {
            Stage.Enter(AreaId.Zone7, m, Session.Course.CentreU(AreaId.Zone7, m));
        }

        private float AcrossAt(float m)
        {
            return Session.Course.CentreU(AreaId.Zone7, m) + 0.3f;
        }

        private int KeyAt(float m)
        {
            V3 at = Session.Course.ToWorld(AreaId.Zone7, m, AcrossAt(m));
            return Stage.Floor.FindKey(AreaId.Zone7, at.X, at.Z);
        }

        // Counts a crackle and puts another sound behind it, so that the next one can be told from it.
        private bool Crackled(ref int count)
        {
            bool crackles = Session.Sounds.Last == SoundBoard.FadeCrackle;
            if (crackles)
            {
                count++;
                Session.Sounds.Play(SoundBoard.Click);
            }

            return crackles;
        }
    }
}
