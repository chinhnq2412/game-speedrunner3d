using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V5 and V6: what Klonk's ring hits and what it does not, measured in box B, and in the boxes B, C and D that who stays is hit and
    /// that every landing is announced long enough. The numbers are those of the pure tests; here they come out of the session with
    /// crew, camera and pictures.
    /// </summary>
    public sealed class YardTests : WorldFixture
    {
        private const float LeastWarning = 0.9f;
        private const float RunUp = 18f;

        // Metres behind the line of a box, where a runner is in it for certain.
        private const float InBox = 6f;

        // Seconds, LEVEL_DESIGN.md 4.2.
        private const float CleanLine = 21.4f;

        /// <summary>V5: a straight run is hit by the landing in box B.</summary>
        /// <param name="level">Level, held.</param>
        /// <param name="place">m of the hit.</param>
        [TestCase(1, 48.2f)]
        [TestCase(4, 52.2f)]
        public void StraightRunIsHit(int level, float place)
        {
            RunIntoTheYard(level);
            RunnerState hit = default;
            Assert.That(Stage.RunUntil(() =>
            {
                bool over = Session.Phase == RunPhase.KnockOut;
                hit = over ? hit : Session.Tavi;
                return over;
            }, 12f), Is.GreaterThan(0f), "Klonk hits");
            Assert.That(Session.Klonk.Box, Is.EqualTo(1), "in box B");
            Assert.That(Session.Klonk.LandedNow, Is.True, "by the landing");
            Assert.That(hit.M, Is.EqualTo(place).Within(0.5f), "m of the hit");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Boot));

            // The boot does not stand in him: with the hit he is beside it, back on the way he came or to a side.
            V3 boot = Session.Danger.Boot;
            V3 feet = Session.Tavi.Feet;
            float beside = Mathf.Sqrt((feet.X - boot.X) * (feet.X - boot.X) + (feet.Z - boot.Z) * (feet.Z - boot.Z));
            Assert.That(beside, Is.GreaterThan(1.1f), "metres from the middle of the boot");
        }

        /// <summary>V5: who stays where he stands in a box is hit by the next landing on him, and it is Klonk of that box.</summary>
        /// <param name="box">Number of the box, 1 to 3 for B to D.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void WhoStaysIsHit(int box)
        {
            StandInBox(box);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 12f), Is.GreaterThan(0f), "Klonk hits");
            Assert.That(Session.Klonk.Box, Is.EqualTo(box));
            Assert.That(Session.Klonk.LandedNow, Is.True, "by the landing");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Boot));
        }

        /// <summary>V5: a turn to the left after the lock gets away, and by how much. At level 4 a quarter of a second is early enough.</summary>
        /// <param name="level">Level, held.</param>
        /// <param name="degrees">Angle of the turn.</param>
        /// <param name="delay">Seconds after the lock.</param>
        /// <param name="distance">Metres from the middle of the ring at the landing.</param>
        [TestCase(4, 45f, 0.25f, 3.41f)]
        [TestCase(1, 60f, 0.25f, 3.79f)]
        [TestCase(1, 45f, 0.15f, 3.45f)]
        public void TurningAwayIsSafe(int level, float degrees, float delay, float distance)
        {
            Assert.That(Dodge(level, degrees, delay, out float away), Is.False, "the landing hits");
            Assert.That(away, Is.EqualTo(distance).Within(0.05f));
        }

        /// <summary>V5: the same turn a quarter of a second after the lock is too late at level 1, so the ring is a real danger.</summary>
        [Test]
        public void TheSameTurnIsTooLateAtLevelOne()
        {
            Assert.That(Dodge(1, 45f, 0.25f, out float away), Is.True, "2.96 m is inside");
            Assert.That(away, Is.LessThan(3f));
        }

        /// <summary>V5: a jump inside the ring does not help.</summary>
        [Test]
        public void JumpingInsideDoesNotHelp()
        {
            StandInBox(1);
            Assert.That(Stage.RunUntil(AimedRing, 10f), Is.GreaterThan(0f));
            Assert.That(Stage.RunUntil(() => Session.Danger.Marks[0].TimeLeft < 0.4f, 2f), Is.GreaterThan(0f));
            Stage.Jump();
            bool flew = false;
            Stage.RunUntil(() =>
            {
                flew |= Session.Tavi.Mode == RunnerMode.Air && Session.Tavi.Feet.Y > 1f;
                return Session.Klonk.LandedNow;
            }, 2f);
            Assert.That(flew, Is.True, "Tavi was in the air");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.KnockOut), "he is hit all the same");
        }

        /// <summary>V5: who stands just outside the ring at the landing is safe, who stands just inside is not.</summary>
        /// <param name="away">Metres from the middle of the ring.</param>
        /// <param name="hit">Whether the landing hits.</param>
        [TestCase(3.1f, false)]
        [TestCase(2.9f, true)]
        public void TheEdgeOfTheRingCounts(float away, bool hit)
        {
            StandInBox(1);
            Assert.That(Stage.RunUntil(AimedRing, 10f), Is.GreaterThan(0f));
            MarkArea ring = Session.Danger.Marks[0];
            Stage.Put(AreaId.Zone2, ring.M - away, ring.U, 0f);
            Assert.That(Stage.RunUntil(() => Session.Klonk.LandedNow, 2f), Is.GreaterThan(0f));
            Assert.That(Session.Phase, Is.EqualTo(hit ? RunPhase.KnockOut : RunPhase.Zone));
        }

        /// <summary>
        /// V6: for half a minute in a box every landing has a ring that lies still and can be seen for at least 0.9 s, with its tabs up,
        /// and the landing is where the ring was.
        /// </summary>
        /// <param name="box">Number of the box, 1 to 3 for B to D.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EveryLandingIsAnnounced(int box)
        {
            StandInBox(box);
            float middle = Session.Course.Data(AreaId.Zone2).boxes[box].line + InBox + 2f;
            int landings = 0;
            float shown = 0f;
            MarkArea ring = default;
            for (int i = 0; i < 1800; i++)
            {
                Stage.Step();
                DangerView danger = Session.Danger;
                if (Session.Klonk.LandedNow)
                {
                    landings++;

                    // Klonk trains in box A until somebody comes: the first landing may still be there.
                    Assert.That(Session.Klonk.Box, landings == 1 ? Is.EqualTo(box).Or.EqualTo(0) : Is.EqualTo(box), "box of landing " + landings);
                    Assert.That(shown, Is.GreaterThanOrEqualTo(LeastWarning - 1.5f * Dt), "seconds of warning before landing " + landings);
                    Assert.That(Session.Klonk.BodyM, Is.EqualTo(ring.M).Within(0.05f), "it lands in its ring");
                    Assert.That(Session.Klonk.BodyU, Is.EqualTo(ring.U).Within(0.05f), "it lands in its ring");
                    shown = 0f;
                    continue;
                }

                if (!danger.RingLocked || danger.BootDown || danger.Marks.Count == 0)
                {
                    shown = 0f;
                    continue;
                }

                if (shown > 0f)
                {
                    Assert.That(danger.Marks[0].M, Is.EqualTo(ring.M).Within(1e-3f), "a locked ring lies still");
                    Assert.That(danger.Marks[0].U, Is.EqualTo(ring.U).Within(1e-3f), "a locked ring lies still");
                }

                ring = danger.Marks[0];
                shown += Dt;
                Assert.That(Stage.Klonk.RingShown, Is.True, "the ring is drawn");
                if (shown > 0.3f)
                {
                    Assert.That(Stage.Klonk.TabsUp, Is.GreaterThan(0.9f), "the tabs stand up");
                }

                // Out of the way in time, and back again: Klonk aims at a runner who is there.
                if (ring.TimeLeft < 0.15f && Mathf.Abs(Session.Tavi.M - ring.M) < 3.5f && Mathf.Abs(Session.Tavi.U - ring.U) < 3.5f)
                {
                    Stage.Put(AreaId.Zone2, ring.M > middle ? ring.M - 5f : ring.M + 5f, ring.U, 0f);
                }
            }

            Assert.That(landings, Is.GreaterThanOrEqualTo(6), "landings in half a minute");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "nobody was hit without being in a ring");
        }

        /// <summary>
        /// A boot that is stuck between Tavi and the camera: Klonk's body thins out to 30% or less, so that Tavi and the way ahead stay
        /// in sight. The boot is the danger and keeps its place.
        /// </summary>
        [Test]
        public void KlonkBetweenTaviAndTheCameraLetsTheViewThrough()
        {
            StandInBox(1);
            Assert.That(Stage.RunUntil(AimedRing, 10f), Is.GreaterThan(0f));
            MarkArea ring = Session.Danger.Marks[0];
            Stage.Put(AreaId.Zone2, ring.M + 3.6f, ring.U, 0f);
            Assert.That(Stage.RunUntil(() => Session.Klonk.LandedNow, 2f), Is.GreaterThan(0f));
            Stage.Run(0.8f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "he is not hit");
            Assert.That(Session.Klonk.Stage, Is.EqualTo(KlonkStage.Stuck));
            Assert.That(Session.ViewYaw, Is.EqualTo(0f).Within(5f), "the camera looks past Klonk at Tavi");
            Assert.That(Stage.Klonk.Opacity, Is.LessThanOrEqualTo(0.31f));
            int found = 0;
            var block = new MaterialPropertyBlock();
            foreach (SkinnedMeshRenderer part in Stage.Klonk.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (part.name == "Klonk")
                {
                    found++;
                    part.GetPropertyBlock(block);
                    Assert.That(!part.enabled || (block.HasFloat("_Opacity") && block.GetFloat("_Opacity") <= 0.31f), Is.True, "what is drawn of his body");
                }
            }

            Assert.That(found, Is.EqualTo(1), "his body is one mesh");
        }

        /// <summary>
        /// V4 for zone 2, and the way out of it: the automatic player waits in the boxes B, C and D until the ring has locked on it, runs
        /// out through the mouth of each fence, and takes the prize on plaza 2. At level 4 it needs the time of the clean line.
        /// </summary>
        /// <param name="level">Level, held.</param>
        [TestCase(1)]
        [TestCase(4)]
        [TestCase(20)]
        [TestCase(52)]
        public void TheWholeYardCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            Stage.Enter(AreaId.Plaza1, RunUp);
            var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass };
            pilot.Begin();
            int boxes = 0;
            float took = Stage.Drive(pilot, () =>
            {
                boxes |= Session.Klonk.LandedNow ? 1 << Session.Klonk.Box : 0;
                return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut;
            }, 60f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "hit in box " + Session.Klonk.Box + " at m " + Session.Tavi.M);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza2));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(2)), "Medals");
            Assert.That(boxes & 0b1110, Is.EqualTo(0b1110), "Klonk landed in the boxes B, C and D");
            TestContext.WriteLine("level " + level + ": " + Session.Rules.ZoneTimes[1] + " s in zone 2");
            if (level == 4)
            {
                Assert.That(Session.Rules.ZoneTimes[1], Is.EqualTo(CleanLine).Within(0.2f * CleanLine), "seconds in zone 2");
            }
        }

        /// <summary>The arrow points at Klonk while Tavi has a fence before him. Past the last one he is safe, and it is gone.</summary>
        [Test]
        public void NoArrowPastTheLastFence()
        {
            float fence = Session.Course.Data(AreaId.Zone2).boxes[3].fence;
            StandInBox(3);
            Assert.That(Stage.RunUntil(() => Session.Klonk.Box == 3 && AimedRing(), 15f), Is.GreaterThan(0f), "Klonk aims in box D");
            RectTransform arrow = UiProbe.Find("Screen/World/DangerArrow");
            Stage.Put(AreaId.Zone2, fence - 1.5f, 0f, 0f);
            Assert.That(Stage.RunUntil(() => Session.Klonk.LandedNow, 2f), Is.GreaterThan(0f), "he lands behind Tavi");
            Stage.Cut();
            Assert.That(Session.Hud.DangerNear, Is.True, "before the fence");
            Assert.That(Session.Hud.DangerPassed, Is.False, "before the fence");
            Assert.That(arrow.gameObject.activeSelf, Is.True, "Klonk is behind him, so the arrow shows the way");
            Stage.Put(AreaId.Zone2, fence + 1.5f, 0f, 0f);
            Stage.Step();
            Stage.Cut();
            Assert.That(Session.Hud.DangerNear, Is.True, "Klonk is at work, and his ring keeps its place free of labels");
            Assert.That(Session.Hud.DangerPassed, Is.True, "past the fence");
            Assert.That(arrow.gameObject.activeSelf, Is.False, "no arrow past the fence");
        }

        /// <summary>
        /// The road of this version ends at the shut gate of plaza 2: who runs at it from anywhere stands before it, stays in the run and
        /// may still bank, and the light of a zone 3 never comes in.
        /// </summary>
        /// <param name="level">Level, held.</param>
        [TestCase(4)]
        [TestCase(52)]
        public void NobodyGetsPastTheShutGate(int level)
        {
            Stage.HeldLevel = level;
            float line = Session.Course.Data(AreaId.Plaza2).go.lineM;
            foreach (float u in new[] { -7f, -2f, 0f, 3f, 7f })
            {
                Stage.Enter(AreaId.Plaza2, 11f, u);
                Stage.Head(0f);
                float farthest = 0f;
                for (int i = 0; i < 180; i++)
                {
                    if (i % 60 == 30)
                    {
                        Stage.Jump();
                    }

                    Stage.Step();
                    farthest = Mathf.Max(farthest, Session.Tavi.M);
                }

                Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza2), "from u " + u);
                Assert.That(farthest, Is.InRange(line - 2f, line), "from u " + u + " he runs up to the gate and not past it");
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Plaza), "from u " + u);
                AreaStreamer light = Object.FindFirstObjectByType<AreaStreamer>();
                Assert.That(light.From, Is.EqualTo(2), "the light of zone 2");
                Assert.That(light.Weight, Is.EqualTo(0f), "nothing of another light");
            }

            BankData bank = Session.Course.Data(AreaId.Plaza2).bank;
            Stage.LetGo();
            Stage.Put(AreaId.Plaza2, bank.m, bank.u, 0f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 2f), Is.GreaterThan(0f), "he can still bank");
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(2)));
        }

        private void RunIntoTheYard(int level)
        {
            Stage.HeldLevel = level;
            Stage.Enter(AreaId.Plaza1, RunUp);
            Stage.Head(0f);
        }

        private void StandInBox(int box)
        {
            Stage.HeldLevel = 1;
            StandInYard(Session.Course.Data(AreaId.Zone2).boxes[box].line + InBox);
        }

        private bool AimedRing()
        {
            return Session.Danger.RingLocked && Session.Klonk.Stage == KlonkStage.Stomping;
        }

        private bool Dodge(int level, float degrees, float delay, out float away)
        {
            RunIntoTheYard(level);
            Assert.That(Stage.RunUntil(AimedRing, 12f), Is.GreaterThan(0f), "Klonk aims");
            Assert.That(Session.Klonk.Box, Is.EqualTo(1), "in box B");
            Stage.Run(delay);
            Stage.Head(-degrees);
            Assert.That(Stage.RunUntil(() => Session.Klonk.LandedNow, 2f), Is.GreaterThan(0f));
            float m = Session.Tavi.M - Session.Klonk.BodyM;
            float u = Session.Tavi.U - Session.Klonk.BodyU;
            away = Mathf.Sqrt(m * m + u * u);
            return Session.Phase == RunPhase.KnockOut;
        }
    }
}
