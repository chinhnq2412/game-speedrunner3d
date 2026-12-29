using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Press Hall in the scene: the automatic player gets through, the picture shows the presses that the rules have, a head that is down
    /// stops whoever leans on it, one that lands knocks out whoever is under it, and none of them ever covers Tavi.
    /// </summary>
    public sealed class PressWorldTests : WorldFixture
    {
        // In the rest behind the first pair, and in the middle of the second one.
        private const float Rest = 28f, Under = 46f;

        private PressView _view;

        private PressView View => _view != null ? _view : _view = ViewOf<PressView>(AreaId.Zone5);

        private PressData Press => Session.Course.Data(AreaId.Zone5).press;

        /// <summary>V4 for zone 5: the automatic player waits in the rests, runs in as the heads lift, and takes the prize on plaza 5.</summary>
        /// <param name="level">Level, held.</param>
        [TestCase(9)]
        [TestCase(16)]
        [TestCase(36)]
        [TestCase(52)]
        public void TheHallCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            GoData go = Session.Course.Data(AreaId.Plaza4).go;
            Stage.Enter(AreaId.Plaza4, go.lineM - 3f, go.u);
            RunPilot pilot = Stage.Pilot();
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza5;
            pilot.Begin();
            float took = Stage.Drive(pilot, () => Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut, 120f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends; he is in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "caught at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza5));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(5)), "Medals");
            TestContext.WriteLine("level " + level + ": " + Session.Rules.ZoneTimes[4] + " s in zone 5");
        }

        /// <summary>
        /// The picture has the presses of the rules in every step: the height of each head, tilt and tabs only while it shakes, and before
        /// each pair a lamp that is aqua for the first 0.45 s of the opening, amber until the drop and coral until the pair opens again.
        /// </summary>
        [Test]
        public void ThePictureShowsThePressesOfTheRules()
        {
            Stage.Enter(AreaId.Zone5, Rest);
            Stage.RunUntil(() => View.ShutterOpen >= 1f, 5f);
            PressData press = Press;
            double cycle = PressClock.CycleOf(press);
            var seen = new Dictionary<LampSign, float>();
            float fullest = 0f;
            for (float time = 0f; time < 3.0 * cycle; time += Dt)
            {
                Stage.Step();
                for (int pair = 0; pair < press.count; pair++)
                {
                    PressPhase phase = PressClock.PhaseOf(press, Session.Danger.PressTime, pair);
                    string where = "pair " + pair + ", " + time;
                    LampSign sign = View.Lamps.SignOf(pair);
                    Assert.That(sign == LampSign.Stop, Is.EqualTo(phase.OpensIn > 0f), "coral means that nobody gets in, " + where);
                    Assert.That(View.Lamps.RingOf(pair) > 0f, Is.EqualTo(phase.OpensIn > 0f && phase.OpensIn < LampFaces.RingLasts), "the ring, " + where);
                    if (sign == LampSign.Go)
                    {
                        Assert.That(press.open - phase.EndsIn, Is.LessThan(PressView.GoLasts + Dt), "aqua only at the start, " + where);
                    }

                    for (int i = 0; i < press.heads; i++)
                    {
                        int head = (pair * press.heads) + i;
                        Assert.That(PressView.HeightOf(head), Is.EqualTo(phase.Height).Within(1e-3f), "the head, " + where);
                        Assert.That(phase.Step == PressStep.Shake || PressView.TiltOf(head) == 0f, Is.True, "only a head that shakes is tilted, " + where);
                        Assert.That(PressView.TabsOf(head) > 0f, Is.EqualTo(phase.Step == PressStep.Drop || (phase.Step == PressStep.Shake && phase.EndsIn < press.shake)), "the tabs, " + where);
                    }

                    if (pair == 1)
                    {
                        seen[sign] = (seen.TryGetValue(sign, out float so) ? so : 0f) + Dt;
                        fullest = Mathf.Max(fullest, View.Lamps.RingOf(pair));
                    }
                }
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "a rest is safe");
            Assert.That(fullest, Is.GreaterThan(0.9f), "the ring fills");
            Assert.That(seen[LampSign.Stop], Is.EqualTo(3f * (press.drop + press.down)).Within(0.1f));
            Assert.That(seen[LampSign.Go], Is.EqualTo(3f * PressView.GoLasts).Within(0.1f));
            Assert.That(seen[LampSign.Late], Is.EqualTo(3f * (press.open + press.shake - PressView.GoLasts)).Within(0.1f));
        }

        /// <summary>The shutter is down for one full cycle after the gate, holds him, and goes up as the first pair opens.</summary>
        [Test]
        public void TheShutterShowsHimOneFullCycle()
        {
            Stage.HeldLevel = 16;
            GoData go = Session.Course.Data(AreaId.Plaza4).go;
            Stage.Enter(AreaId.Plaza4, go.lineM - 0.5f, go.u);
            Stage.Head(0f);
            Assert.That(Stage.RunUntil(() => Session.Danger.Presses, 2f), Is.GreaterThanOrEqualTo(0f), "the gate starts the presses");
            float held = Stage.RunUntil(() => Session.Tavi.Area == AreaId.Zone5 && Session.Tavi.M > 0.5f, 6f);
            Assert.That(held, Is.EqualTo((float)PressClock.CycleOf(Press)).Within(0.3f), "seconds before the shutter");
            Assert.That(View.ShutterOpen, Is.GreaterThan(0f));
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone));
        }

        /// <summary>Who stands under a head is knocked out by the landing one, which then gives way in the picture, and the panel names the press.</summary>
        [Test]
        public void AHeadKnocksHimOut()
        {
            Stage.Enter(AreaId.Zone5, Under);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 8f), Is.GreaterThan(0f), "a head lands on him");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Press));
            Stage.Run(0.1f);
            int head = (int)(Under / Press.every) * Press.heads;
            Assert.That(PressView.HeightOf(head), Is.LessThan(0.5f), "it lies on the floor");
            Assert.That(PressView.OpacityOf(head), Is.Zero, "and does not cover him");
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 6f), Is.GreaterThan(0f), "the panel opens");
            Assert.That(Session.Result.Banked, Is.False);
        }

        /// <summary>
        /// No head ever covers him: on a run through the hall, in every step in which he is not under a head himself, the line from the camera
        /// to him meets no solid one; and a head that may still land on him is solid.
        /// </summary>
        /// <param name="level">Level, held.</param>
        [TestCase(9)]
        [TestCase(16)]
        [TestCase(36)]
        public void NoHeadHidesHim(int level)
        {
            const float Solid = 0.5f, HeadTall = 3f, Chest = 1f;
            Stage.HeldLevel = level;
            Stage.Enter(AreaId.Zone5, Rest);
            PressData press = Press;
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            float length = press.length / press.heads;
            float zero = Session.Course.ToWorld(AreaId.Zone5, 0f, 0f).Z;
            var hidden = new List<string>();
            Stage.Drive(pilot, () =>
            {
                RunnerState tavi = Session.Tavi;
                V3 eye = Stage.View.Eye;
                float road = Session.Course.RoadY(eye.Z);
                for (int head = 0; head < press.count * press.heads && tavi.Area == AreaId.Zone5; head++)
                {
                    float from = PressClock.StartOf(press, head / press.heads) + (length * (head % press.heads));
                    float to = from + length;
                    if (tavi.M > from && tavi.M < to)
                    {
                        Assert.That(PressView.OpacityOf(head), Is.EqualTo(1f), "the head over him is solid, m " + tavi.M);
                        continue;
                    }

                    if (PressView.OpacityOf(head) < Solid || tavi.M < from)
                    {
                        continue;
                    }

                    // The height of the line over the near and the far edge of the head.
                    float eyeM = eye.Z - zero;
                    float near = Mathf.InverseLerp(eyeM, tavi.M, from);
                    float far = Mathf.InverseLerp(eyeM, tavi.M, to);
                    float high = Mathf.Lerp(eye.Y - road, Chest, near);
                    float low = Mathf.Lerp(eye.Y - road, Chest, far);
                    float pad = PressView.HeightOf(head);
                    if (far > 0f && low < pad + HeadTall && high > pad)
                    {
                        hidden.Add("head " + head + " at " + pad + " m, he at m " + tavi.M + ", the camera at m " + eyeM);
                    }
                }

                return tavi.Area != AreaId.Zone5 || Session.Phase == RunPhase.KnockOut;
            }, 60f);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza5), "he gets through");
            Assert.That(string.Join("\n", hidden), Is.Empty);
        }

        /// <summary>A pause holds the heads, and afterwards they go on where they were.</summary>
        [Test]
        public void APauseHoldsTheHeads()
        {
            Stage.Enter(AreaId.Zone5, Rest);
            Assert.That(Stage.RunUntil(() => PressClock.PhaseOf(Press, Session.Danger.PressTime, 1).Step == PressStep.Shake, 8f), Is.GreaterThan(0f), "a shake");
            Session.Command(UiCommand.Pause, 0);
            Stage.Step();
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
            double at = Session.Danger.PressTime;
            float height = PressView.HeightOf(2);
            Stage.Run(2f);
            Assert.That(Session.Danger.PressTime, Is.EqualTo(at));
            Assert.That(PressView.HeightOf(2), Is.EqualTo(height));
        }

        /// <summary>The shaders know where the ceiling is closed: over every pair and nowhere else, up to the ceiling and out to the walls.</summary>
        [Test]
        public void TheSunComesInThroughTheSkylights()
        {
            Stage.Enter(AreaId.Zone5, Rest);
            Vector4 hall = Shader.GetGlobalVector("_SRHall");
            Vector4 bays = Shader.GetGlobalVector("_SRHallBays");
            V3 begins = Session.Course.ToWorld(AreaId.Zone5, 0f, 0f);
            Assert.That(hall.x, Is.EqualTo(begins.Z).Within(1e-3f), "it begins with the zone");
            Assert.That(hall.y, Is.EqualTo(Session.Course.LengthOf(AreaId.Zone5)).Within(1e-3f), "and is as long");
            Assert.That(hall.z, Is.EqualTo(begins.Y + PressView.Ceiling).Within(1e-3f));
            Assert.That(hall.w, Is.GreaterThan(0.5f * Session.Course.Data(AreaId.Zone5).width));
            for (int pair = 0; pair < Press.count; pair++)
            {
                Assert.That(PressClock.StartOf(Press, pair), Is.EqualTo(pair * bays.x).Within(1e-3f), "pair " + pair + " lies under a closed ceiling");
            }

            Assert.That(bays.y, Is.EqualTo(Press.length));
            Assert.That(bays.x * bays.w, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(2f * bays.z, Is.LessThan(bays.x - bays.y), "the light is whole in the middle of a rest");
        }

        /// <summary>
        /// He hears the pair before him shake, land and lift, in this order, each once in a cycle; a landing answers in the hand. In a rest that is
        /// so, and at the shutter while it still holds him.
        /// </summary>
        /// <param name="atTheShutter">Before the hall, else in the first rest.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void HeHearsThePairBeforeHim(bool atTheShutter)
        {
            if (atTheShutter)
            {
                // He leans on the shutter: the first cycle is all that he hears before it opens.
                Stage.HeldLevel = 16;
                GoData go = Session.Course.Data(AreaId.Plaza4).go;
                Stage.Enter(AreaId.Plaza4, go.lineM - 0.5f, go.u);
                Stage.Head(0f);
                Assert.That(Stage.RunUntil(() => Session.Danger.Presses, 2f), Is.GreaterThanOrEqualTo(0f), "the gate starts the presses");
            }
            else
            {
                Stage.Enter(AreaId.Zone5, Rest);
                Assert.That(Stage.RunUntil(() => Session.Sounds.Last == SoundBoard.PressLift, 6f), Is.GreaterThanOrEqualTo(0f), "a lift to begin with");
            }

            var heard = new List<string>();
            int pulses = Session.Haptics.Played(HapticPulse.Light);
            int landings = 0;
            foreach (string cue in new[] { SoundBoard.PressShake, SoundBoard.PressLand, SoundBoard.PressLift })
            {
                string last = Session.Sounds.Last;
                Assert.That(Stage.RunUntil(() => Session.Sounds.Last == cue, 4f), Is.GreaterThan(0f), cue + " after " + last);
                heard.Add(cue);
                landings += cue == SoundBoard.PressLand ? 1 : 0;
                Assert.That(Session.Haptics.Played(HapticPulse.Light) - pulses, Is.EqualTo(landings), "light pulses after " + string.Join(", ", heard));
            }
        }

        /// <summary>
        /// A finger can turn the camera round while he waits: then the pair ahead of him lies between him and the camera, and it gives way as it
        /// comes down like one behind him.
        /// </summary>
        [Test]
        public void NoHeadHidesHimFromACameraThatLooksBack()
        {
            Stage.Enter(AreaId.Zone5, Press.every - 0.6f);
            Stage.Look(new Vector2(180f, 0f));
            Stage.Run(0.5f);
            Assert.That(Stage.View.Eye.Z, Is.GreaterThan(Session.Tavi.Feet.Z + 3f), "the camera stands before him");
            int low = 0;
            for (float time = 0f; time < 2.0 * PressClock.CycleOf(Press); time += Dt)
            {
                Stage.Run(Dt);
                int head = Press.heads;
                float eye = Stage.View.Eye.Y - Session.Course.RoadY(Stage.View.Eye.Z);
                if (Session.Danger.Presses && PressView.HeightOf(head) < 0.5f * eye)
                {
                    low++;
                    Assert.That(PressView.OpacityOf(head), Is.LessThan(0.5f), "a head at " + PressView.HeightOf(head) + " m, the camera at " + eye + " m");
                }
            }

            Assert.That(low, Is.GreaterThan(30), "steps with the head on the floor");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone));
        }
    }
}
