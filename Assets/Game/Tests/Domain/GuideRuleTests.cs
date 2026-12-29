using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>V12, when the typed path shows and where it leads: LEVEL_DESIGN.md section 6.</summary>
    public sealed class GuideRuleTests
    {
        private const float Frame = 1f / 60f;

        private GuideRule _rule;

        /// <summary>A rule that has seen nothing yet.</summary>
        [SetUp]
        public void SetUp()
        {
            _rule = new GuideRule();
        }

        /// <summary>The target of every part of the game.</summary>
        /// <param name="phase">Part of the game.</param>
        /// <param name="hint">Hint of the next zone.</param>
        /// <param name="onPlaza">Tavi is on a plaza before its gate.</param>
        /// <param name="banked">He has banked once.</param>
        /// <param name="target">Where the path leads.</param>
        [TestCase(RunPhase.Hall, 2, false, false, GuideTarget.SpinBay)]
        [TestCase(RunPhase.Hall, 1, false, true, GuideTarget.SpinBay)]
        [TestCase(RunPhase.Hall, 0, false, false, GuideTarget.StartGate)]
        [TestCase(RunPhase.Plaza, 0, true, false, GuideTarget.BankPad)]
        [TestCase(RunPhase.Plaza, 2, true, false, GuideTarget.BankPad)]
        [TestCase(RunPhase.Plaza, 0, true, true, GuideTarget.None)]
        [TestCase(RunPhase.Plaza, 0, false, false, GuideTarget.None)]
        [TestCase(RunPhase.Zone, 0, false, false, GuideTarget.None)]
        [TestCase(RunPhase.PowderReturn, 0, false, false, GuideTarget.None)]
        [TestCase(RunPhase.KnockOut, 0, false, false, GuideTarget.None)]
        [TestCase(RunPhase.Result, 0, true, false, GuideTarget.None)]
        [TestCase(RunPhase.Arrival, 1, false, false, GuideTarget.None)]
        [TestCase(RunPhase.Paused, 1, false, false, GuideTarget.None)]
        [TestCase(RunPhase.Home, 1, false, false, GuideTarget.None)]
        [TestCase(RunPhase.Loading, 1, false, false, GuideTarget.None)]
        public void TheTargetFitsTheMoment(RunPhase phase, int hint, bool onPlaza, bool banked, GuideTarget target)
        {
            var now = new GuideInput { Phase = phase, Hint = hint, OnPlaza = onPlaza, Banked = banked, Visits = 1 };
            Assert.That(GuideRule.TargetOf(now), Is.EqualTo(target));
            Assert.That(_rule.Tick(now, Frame), Is.EqualTo(target != GuideTarget.None));
        }

        /// <summary>On the first two visits it shows from the moment of control, later only after 6 s without input.</summary>
        /// <param name="visit">Hall visit of the saved game.</param>
        /// <param name="atOnce">It shows at once.</param>
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(40, false)]
        public void ItShowsAtOnceOnTheFirstTwoVisits(int visit, bool atOnce)
        {
            GuideInput now = Hall(visit);
            now.Phase = RunPhase.Arrival;
            Assert.That(Play(now, 1f), Is.False, "he has no control yet");
            now.Phase = RunPhase.Hall;
            Assert.That(_rule.Tick(now, Frame), Is.EqualTo(atOnce));
            Assert.That(Play(now, 5.8f), Is.EqualTo(atOnce));
            Assert.That(Play(now, 0.3f), Is.True);
        }

        /// <summary>Any input begins the 6 s anew.</summary>
        [Test]
        public void InputBeginsTheSixSecondsAnew()
        {
            GuideInput now = Hall(3);
            Assert.That(Play(now, 5f), Is.False);
            now.Active = true;
            Assert.That(_rule.Tick(now, Frame), Is.False);
            now.Active = false;
            Assert.That(Play(now, 5.8f), Is.False);
            Assert.That(Play(now, 0.4f), Is.True);
        }

        /// <summary>It is not needed any more when Tavi has moved for 8 s; standing in between does not count.</summary>
        [Test]
        public void ItEndsAfterEightSecondsOnTheMove()
        {
            GuideInput now = Hall(1);
            now.Active = now.Moves = true;
            Assert.That(Play(now, 5f), Is.True);
            now.Active = now.Moves = false;
            Assert.That(Play(now, 20f), Is.True);
            now.Active = now.Moves = true;
            Assert.That(Play(now, 2.8f), Is.True);
            Assert.That(Play(now, 0.4f), Is.False);
            now.Active = now.Moves = false;
            Assert.That(Play(now, 5.8f), Is.False);
            Assert.That(Play(now, 0.4f), Is.True, "he stands and waits again");
        }

        /// <summary>The Spin Ring, a panel and the target end it for this visit; the 6 s begin when that is over.</summary>
        /// <param name="reason">0 the ring, 1 a panel, 2 the target.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void RingPanelAndTargetEndIt(int reason)
        {
            GuideInput now = Hall(1);
            Assert.That(Play(now, 1f), Is.True);
            GuideInput ended = now;
            ended.RingOn = reason == 0;
            ended.Phase = reason == 1 ? RunPhase.Paused : RunPhase.Hall;
            ended.Arrived = reason == 2;
            Assert.That(_rule.Tick(ended, Frame), Is.False);
            Assert.That(Play(ended, 30f), Is.False);
            Assert.That(Play(now, 5.8f), Is.False);
            Assert.That(Play(now, 0.4f), Is.True);
        }

        /// <summary>The second visit shows it again, also when it was not needed on the first one, and a new saved game begins anew.</summary>
        [Test]
        public void EveryVisitDecidesAnew()
        {
            GuideInput now = Hall(1);
            now.Active = now.Moves = true;
            Assert.That(Play(now, 9f), Is.False);
            now.Phase = RunPhase.Zone;
            Assert.That(Play(now, 9f), Is.False);
            now.Phase = RunPhase.Hall;
            now.Visits = 2;
            Assert.That(_rule.Tick(now, Frame), Is.True);
            Assert.That(Play(now, 9f), Is.False);
            now.Visits = 1;
            Assert.That(_rule.Tick(now, Frame), Is.True);
            Assert.That(Play(now, 9f), Is.False);
            now.Phase = RunPhase.Home;
            Assert.That(_rule.Tick(now, Frame), Is.False);
            now.Phase = RunPhase.Hall;
            Assert.That(_rule.Tick(now, Frame), Is.True, "the first visit after a reset on the first visit");
        }

        /// <summary>On a plaza it shows until the first bank, but not on the pad and not in the Spin Ring.</summary>
        [Test]
        public void OnAPlazaItLeadsToTheFirstBank()
        {
            var now = new GuideInput { Phase = RunPhase.Plaza, OnPlaza = true, Visits = 9, Active = true, Moves = true };
            Assert.That(Play(now, 30f), Is.True);
            now.RingOn = true;
            Assert.That(_rule.Tick(now, Frame), Is.False);
            now.RingOn = false;
            now.Arrived = true;
            Assert.That(_rule.Tick(now, Frame), Is.False);
            now.Arrived = false;
            Assert.That(_rule.Tick(now, Frame), Is.True, "he has left the pad without a bank");
            now.Banked = true;
            Assert.That(_rule.Tick(now, Frame), Is.False);
        }

        private static GuideInput Hall(int visit)
        {
            return new GuideInput { Phase = RunPhase.Hall, Visits = visit, Hint = 2 };
        }

        private bool Play(in GuideInput now, float seconds)
        {
            bool shows = false;
            for (int i = 0; i < (int)Math.Round(seconds / Frame); i++)
            {
                shows = _rule.Tick(now, Frame);
            }

            return shows;
        }
    }
}
