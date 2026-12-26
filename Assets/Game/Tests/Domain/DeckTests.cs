using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>T10 and the first half of F4: line-ups, forms and mistake cards, all from the number of the run.</summary>
    public sealed class DeckTests
    {
        private const int Runs = 20000;

        private static CrewRoster Roster()
        {
            return new CrewRoster(AreaReader.ReadFile<CrewData>("Crew/crew.json"));
        }

        private static CrewDeck Deck(bool first = true)
        {
            return new CrewDeck(Roster(), first ? Rig.Course.Data(AreaId.Zone1).crew.firstVisit : null);
        }

        /// <summary>The eight names in the order of the contract.</summary>
        [Test]
        public void RosterOrder()
        {
            CrewRoster roster = Roster();
            var names = new List<string>();
            for (int i = 0; i < CrewRoster.Count; i++)
            {
                names.Add(roster[i].name);
                Assert.That(roster[i].pair, Is.EqualTo(i / 2));
            }

            Assert.That(string.Join(" ", names), Is.EqualTo("Bax Tabbo Enta Tilda Uppa Altie Eski Asti"));
            Assert.That(roster.TargetLevel(7, 5, 1), Is.EqualTo(8));
            Assert.That(roster.TargetLevel(0, 0, 1), Is.EqualTo(0));
            Assert.That(roster.TargetLevel(7, 52, 1), Is.EqualTo(52));
            Assert.That(roster.TargetLevel(0, 0, 2), Is.EqualTo(SpeedLadder.FloorLevel(2)));
        }

        /// <summary>Gear is Tavi's pair or the one before it, never better.</summary>
        [Test]
        public void GearIsNeverBetter()
        {
            for (int pair = 1; pair <= GearTable.SneakerCount; pair++)
            {
                foreach (int medals in new[] { 0, 5, 50, 100000 })
                {
                    int worn = CrewRoster.SneakersFor(pair, medals);
                    Assert.That(worn, Is.InRange(Math.Max(1, pair - 1), pair));
                }
            }

            Assert.That(CrewRoster.SneakersFor(1, 0), Is.EqualTo(1));
        }

        /// <summary>Every deck of ten holds the exact number of mistakes; the rules of a run hold in every run.</summary>
        [Test]
        public void DecksAreExact()
        {
            CrewRoster roster = Roster();
            CrewDeck deck = Deck();
            var starts = new int[CrewRoster.Count];
            var mistakes = new int[CrewRoster.Count];
            var satOut = new int[CrewRoster.Count];
            var lineups = new HashSet<string>();
            var failures = new List<int>();
            for (int run = 1; run <= Runs; run++)
            {
                CrewDraw draw = deck.Draw(run);
                Assert.That(draw.Run, Is.EqualTo(run));
                Assert.That(new HashSet<int>(draw.Starters).Count, Is.EqualTo(5));
                int found = 0;
                var places = new List<int>();
                for (int i = 0; i < 5; i++)
                {
                    CrewPart part = draw.Parts[i];
                    Assert.That(part.Id, Is.EqualTo(draw.Starters[i]));
                    Assert.That((int)part.Role, Is.EqualTo(i));
                    if (i < 4 && !draw.Fixed)
                    {
                        Assert.That(roster[part.Id].pair, Is.EqualTo(i), "one of each pair");
                    }

                    if (part.Slip != Slip.None)
                    {
                        found++;
                        places.Add(part.SlipAt);
                        mistakes[part.Id]++;
                        Assert.That(part.SlipAt, Is.InRange(2, 5), "never at the first gap");
                    }

                    if (++starts[part.Id] % 10 == 0)
                    {
                        Assert.That(mistakes[part.Id], Is.EqualTo(roster[part.Id].mistakes[0] * starts[part.Id] / 10), roster[part.Id].name + " after " + starts[part.Id] + " starts");
                    }
                }

                Assert.That(found, Is.LessThanOrEqualTo(2));
                Assert.That(draw.Failures, Is.EqualTo(found));
                Assert.That(places.Count < 2 || Math.Abs(places[0] - places[1]) >= 1, Is.True, "two mistakes are at two places");
                failures.Add(found);
                if (run >= 3)
                {
                    int clean = 0;
                    for (int back = 1; back <= 3; back++)
                    {
                        clean += failures[failures.Count - back] == 0 ? 1 : 0;
                    }

                    Assert.That(clean, Is.InRange(1, 2), "runs " + (run - 2) + " to " + run);
                }

                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    satOut[id] = Array.IndexOf(draw.Starters, id) >= 0 ? 0 : satOut[id] + 1;
                    Assert.That(satOut[id], Is.LessThanOrEqualTo(2), "nobody sits out more than two runs");
                }

                if (!draw.Fixed)
                {
                    lineups.Add(string.Join(",", draw.Starters));
                }
            }

            Assert.That(lineups.Count, Is.EqualTo(64));
        }

        /// <summary>The first two runs have the cast that teaches: Altie in front and clean, Tabbo off the lip of gap 2.</summary>
        [Test]
        public void FirstRunsTeach()
        {
            CrewRoster roster = Roster();
            CrewDeck deck = Deck();
            for (int run = 1; run <= 2; run++)
            {
                CrewDraw draw = deck.Draw(run);
                Assert.That(draw.Fixed, Is.True);
                Assert.That(string.Join(" ", Array.ConvertAll(draw.Starters, id => roster[id].name)), Is.EqualTo("Altie Enta Uppa Eski Tabbo"));
                Assert.That(draw.Failures, Is.EqualTo(1));
                Assert.That(draw.Parts[4].Slip, Is.EqualTo(Slip.Lip));
                Assert.That(draw.Parts[4].SlipAt, Is.EqualTo(2));
            }

            Assert.That(deck.Draw(3).Fixed, Is.False);
        }

        /// <summary>The same number gives the same draw, also after a jump back and in a new game.</summary>
        [Test]
        public void SameNumberSameDraw()
        {
            CrewDeck one = Deck();
            CrewDeck two = Deck();
            for (int run = 1; run < 300; run++)
            {
                string text = Text(one.Draw(run));
                Assert.That(Text(two.Draw(run)), Is.EqualTo(text));
                if (run % 50 == 0)
                {
                    one.Draw(7);
                    Assert.That(Text(one.Draw(run)), Is.EqualTo(text));
                }
            }
        }

        /// <summary>Behind a Go gate: at most two mistakes, and out of three runs at least one with and one without.</summary>
        /// <param name="zone">The zone.</param>
        [TestCase(2)]
        [TestCase(3)]
        public void GateDraws(int zone)
        {
            CrewDeck deck = Deck();
            var random = new Random(zone);
            var parts = new CrewPart[5];
            var again = new CrewPart[5];
            var failures = new List<int>();
            for (int run = 1; run <= 400; run++)
            {
                var ids = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 };
                while (ids.Count > 5)
                {
                    ids.RemoveAt(random.Next(ids.Count));
                }

                deck.DrawAtGate(run, zone, ids, parts);
                deck.DrawAtGate(run, zone, ids, again);
                Assert.That(again, Is.EqualTo(parts));
                int found = 0;
                foreach (CrewPart part in parts)
                {
                    found += part.Slip != Slip.None ? 1 : 0;
                    Assert.That(part.Slip == Slip.None || part.SlipAt >= 2, Is.True);
                }

                Assert.That(found, Is.LessThanOrEqualTo(2));
                failures.Add(found);
                if (run >= 3)
                {
                    int clean = failures.GetRange(run - 3, 3).FindAll(count => count == 0).Count;
                    Assert.That(clean, Is.InRange(1, 2));
                }
            }
        }

        private static string Text(CrewDraw draw)
        {
            string[] parts = Array.ConvertAll(
                draw.Parts, part => part.Id + "/" + part.Role + "/" + part.Form + "/" + part.Slip + part.SlipAt + "/" + part.LetsOnePass + part.Dice);
            return draw.Failures + ":" + string.Join(" ", parts);
        }
    }
}
