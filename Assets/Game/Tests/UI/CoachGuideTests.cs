using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T12: the coach marks come one at a time, end by what they teach, and never come back by themselves (UI_DESIGN.md section 6.11).</summary>
    public sealed class CoachGuideTests
    {
        private const float Frame = 0.05f;

        private readonly List<int> _told = new List<int>();
        private CoachGuide _guide;
        private ProgressData _save;
        private HudModel _model;
        private bool _covered;

        /// <summary>Begins with a new game in the hall.</summary>
        [SetUp]
        public void Begin()
        {
            _guide = new CoachGuide();
            _save = new ProgressData { hallVisits = 1 };
            _model = new HudModel { Phase = RunPhase.Hall, Area = AreaId.Hall };
            _covered = false;
            _told.Clear();
        }

        /// <summary>The first run of a new game from the first step to the second visit: marks 1 to 5 and 7 in their order, each told once.</summary>
        [Test]
        public void ANewGameSeesEveryMarkOnce()
        {
            Run(0.1f);
            AssertMark(CoachGuide.Run, false);
            _model.StepsTaken = 2;
            Run(0.1f);
            AssertMark(CoachGuide.Run, false);
            _model.StepsTaken = 3;
            Run(0.1f);
            AssertMark(CoachGuide.Run, true);
            Run(CoachGuide.DoneSeconds);
            AssertMark(CoachGuide.Steps, false);
            Run(60f);
            AssertMark(CoachGuide.Steps, false);
            _model.Level = 1;
            Run(0.1f);
            AssertMark(CoachGuide.Steps, true);
            Run(CoachGuide.DoneSeconds);
            AssertMark(CoachGuide.Spin, false);
            _model.RingOn = true;
            Run(0.1f);
            AssertMark(CoachGuide.Spin, true);
            Run(CoachGuide.DoneSeconds);
            AssertMark(CoachGuide.None, false);

            _model.RingOn = false;
            _model.Phase = RunPhase.Zone;
            _model.Area = AreaId.Zone1;
            Run(1f);
            AssertMark(CoachGuide.None, false);
            _model.GapAhead = true;
            Run(0.1f);
            AssertMark(CoachGuide.Jump, false);
            _model.GapAhead = false;
            Run(0.5f);
            AssertMark(CoachGuide.Jump, false);
            _model.GapsCleared = 1;
            Run(0.1f);
            AssertMark(CoachGuide.Jump, true);
            Run(CoachGuide.DoneSeconds);

            _model.Phase = RunPhase.Plaza;
            _model.Area = AreaId.Plaza1;
            _model.OnPlatform = true;
            Run(30f);
            AssertMark(CoachGuide.Bank, false);
            _model.Phase = RunPhase.Result;
            Run(0.1f, false);
            AssertMark(CoachGuide.None, false);

            _model.Phase = RunPhase.Hall;
            _model.Area = AreaId.Hall;
            _model.OnPlatform = false;
            _save.hallVisits = 2;
            Run(0.1f);
            AssertMark(CoachGuide.Look, false);
            _model.ViewTurns = true;
            Run(0.1f);
            AssertMark(CoachGuide.Look, true);
            Run(CoachGuide.DoneSeconds);
            AssertMark(CoachGuide.None, false);
            Run(60f);
            Assert.That(_told, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 7 }));
        }

        /// <summary>Whoever does not follow a mark is not held up by it: the marks 3 and 7 go after their time, without a tick.</summary>
        /// <param name="mark">The mark.</param>
        /// <param name="seconds">How long it stays.</param>
        [TestCase(CoachGuide.Spin, 10f)]
        [TestCase(CoachGuide.Look, 8f)]
        public void AMarkThatNobodyFollowsGoesByItself(int mark, float seconds)
        {
            _save.hallVisits = 2;
            _save.tips = AllBut(mark);
            Run(seconds - 0.5f);
            AssertMark(mark, false);
            Run(1f);
            AssertMark(CoachGuide.None, false);
            Assert.That(_told, Is.EqualTo(new[] { mark }));
        }

        /// <summary>Its time stands still while a panel lies over the game and while something else has its place.</summary>
        [Test]
        public void TimeThatNobodyCanReadDoesNotCount()
        {
            _save.tips = AllBut(CoachGuide.Spin);
            Run(6f);
            Run(30f, false);
            Assert.That(_guide.Mark, Is.EqualTo(CoachGuide.None), "nothing shows under a panel");
            _covered = true;
            Run(30f);
            _covered = false;
            Run(3f);
            AssertMark(CoachGuide.Spin, false);
            Run(2f);
            AssertMark(CoachGuide.None, false);
        }

        /// <summary>What was learnt without the mark needs no mark.</summary>
        [Test]
        public void WhatIsDoneAlreadyIsNotTaught()
        {
            Run(0.1f);
            _model.RingOn = true;
            Run(0.1f);
            Assert.That(_told, Is.EqualTo(new[] { CoachGuide.Spin }));
            AssertMark(CoachGuide.Run, false);
            _model.Phase = RunPhase.Zone;
            _model.Area = AreaId.Zone1;
            _model.GapsCleared = 1;
            Run(0.1f);
            _model.GapAhead = true;
            Run(0.1f);
            AssertMark(CoachGuide.None, false);
            Assert.That(_told, Is.EqualTo(new[] { CoachGuide.Spin, CoachGuide.Jump }));
        }

        /// <summary>A level that was reached before the mark about sparks came up does not end it: a new game reaches its first one at the fifth step.</summary>
        [Test]
        public void TheMarkAboutSparksIsRead()
        {
            Run(0.1f);
            _model.StepsTaken = 3;
            Run(0.1f);
            _model.Level = 1;
            Run(CoachGuide.DoneSeconds);
            AssertMark(CoachGuide.Steps, false);
            Run(2f);
            AssertMark(CoachGuide.Steps, false);
            _model.Level = 2;
            Run(0.1f);
            AssertMark(CoachGuide.Steps, true);
        }

        /// <summary>After "Show tips again" a level may be far away, so the mark about sparks goes after 10 s there. An Overdrive does not end it.</summary>
        [Test]
        public void TheMarkAboutSparksDoesNotStayForHours()
        {
            _model.Level = 18;
            _save.tips = AllBut(CoachGuide.Steps);
            Run(5f);
            _model.Level = 0;
            Run(1f);
            AssertMark(CoachGuide.Steps, false);
            _model.Level = 1;
            Run(0.1f);
            AssertMark(CoachGuide.Steps, true);

            Begin();
            _model.Level = 18;
            _save.tips = AllBut(CoachGuide.Steps);
            Run(CoachGuide.StepsAgainSeconds + 0.5f);
            AssertMark(CoachGuide.None, false);
        }

        /// <summary>The gate answers the question of the plaza as the Bank key does; stepping back into the zone answers nothing.</summary>
        [Test]
        public void TheGateAnswersTheMarkOfThePlaza()
        {
            _save.tips = AllBut(CoachGuide.Bank);
            _model.Phase = RunPhase.Plaza;
            _model.Area = AreaId.Plaza1;
            _model.OnPlatform = true;
            Run(1f);
            AssertMark(CoachGuide.Bank, false);
            _model.Phase = RunPhase.Zone;
            _model.Area = AreaId.Zone1;
            _model.OnPlatform = false;
            Run(1f);
            AssertMark(CoachGuide.None, false);
            _model.Phase = RunPhase.Result;
            Run(0.1f, false);
            Assert.That(_told, Is.Empty, "a knock-out in the zone is no answer");
            _model.Phase = RunPhase.Plaza;
            _model.Area = AreaId.Plaza1;
            _model.OnPlatform = true;
            Run(1f);
            AssertMark(CoachGuide.Bank, false);
            _model.OnPlatform = false;
            Run(0.1f);
            Assert.That(_told, Is.EqualTo(new[] { CoachGuide.Bank }));
        }

        /// <summary>Mark 7 is for the second visit, and never for somebody who has turned the camera already.</summary>
        /// <param name="visits">Visits to the hall.</param>
        /// <param name="dragged">The camera was turned before.</param>
        /// <param name="mark">What shows.</param>
        [TestCase(1, false, CoachGuide.None)]
        [TestCase(2, false, CoachGuide.Look)]
        [TestCase(9, false, CoachGuide.Look)]
        [TestCase(2, true, CoachGuide.None)]
        public void TheMarkAboutTheCameraWaitsForTheSecondVisit(int visits, bool dragged, int mark)
        {
            _save.tips = AllBut(CoachGuide.Look);
            _save.hallVisits = visits;
            _save.dragged = dragged;
            Run(1f);
            AssertMark(mark, false);
        }

        /// <summary>A mark that is over stays away also when the saved game has not heard of it, and all come again after "Show tips again".</summary>
        [Test]
        public void OnlyTheSettingBringsThemBack()
        {
            _model.StepsTaken = 100;
            Run(0.1f);
            _model.StepsTaken = 103;
            Run(5f);
            AssertMark(CoachGuide.Steps, false);
            Assert.That(_save.tips, Is.Zero, "this test keeps it from the saved game");
            _guide.Restart();
            Run(0.1f);
            AssertMark(CoachGuide.Run, false);
            _save.tips = AllBut(CoachGuide.None);
            Run(0.1f);
            AssertMark(CoachGuide.None, false);
        }

        /// <summary>Without a saved game there is nothing to remember a mark in, so none shows.</summary>
        [Test]
        public void WithoutASavedGameThereAreNoMarks()
        {
            _guide.Tick(_model, null, true, false, Frame);
            Assert.That(_guide.Mark, Is.EqualTo(CoachGuide.None));
            Assert.That(_guide.Ended, Is.Zero);
        }

        private static int AllBut(int mark)
        {
            int all = (1 << CoachGuide.Last) - 1;
            return mark == CoachGuide.None ? all : all & ~(1 << (mark - 1));
        }

        private void Run(float seconds, bool free = true)
        {
            for (int left = (int)System.Math.Ceiling(seconds / Frame); left > 0; left--)
            {
                _guide.Tick(_model, _save, free, _covered, Frame);
                for (int mark = 1; mark <= CoachGuide.Last; mark++)
                {
                    if ((_guide.Ended & (1 << (mark - 1))) != 0)
                    {
                        _told.Add(mark);
                    }
                }
            }
        }

        private void AssertMark(int mark, bool done)
        {
            Assert.That(_guide.Mark, Is.EqualTo(mark));
            Assert.That(_guide.Done, Is.EqualTo(done), "tick on mark " + mark);
        }
    }
}
