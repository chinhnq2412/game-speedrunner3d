using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The road up to plaza 3, held to the last bit. The numbers below were written down on 27 December 2026 with the course that knew only
    /// this road, before zones 4 to 9 came. Whoever changes the files, the walls or the motor of zones 1 to 3 on purpose writes down new
    /// ones: a case that fails names them. Ten of them are of 28 December: obstacles that begin at the same place now keep the order in which
    /// they were added, and in the corner of a gate post a runner is pushed out a little differently.
    /// </summary>
    public sealed class OldRoadTests
    {
        // A float formula worked out with 64 bits in between ends in other last bits than one with 32: the Editor and a phone.
        private static float _big = 16777216f;

        private ulong _hash;

        /// <summary>Ground, obstacles, height, width, ends and both conversions on a fine grid of every area give the numbers they gave before.</summary>
        /// <param name="area">The area.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase(AreaId.Hall, "07FD805CF7F72159", "0541B6674313E337")]
        [TestCase(AreaId.Zone1, "0B7BE8437905567E", "5ADE2618DEF1C657")]
        [TestCase(AreaId.Plaza1, "937A5D58686BDEE4", "7AADFA8BA1AA7079")]
        [TestCase(AreaId.Zone2, "E1B779A7A213003E", "80D5AC63B96720C4")]
        [TestCase(AreaId.Plaza2, "612C05EC36857E04", "2A55E3CC510EE243")]
        [TestCase(AreaId.Zone3, "B3C4F8289CCBD7E3", "B9E97D8FCA3E6796")]
        [TestCase(AreaId.Plaza3, "40A248C6BA120109", "3A04C463582858FC")]
        public void TheCourseAnswersAsBefore(AreaId area, string editor, string phone)
        {
            _hash = 14695981039346656037UL;
            foreach (CourseMap course in Roads())
            {
                AskGrid(course, area);
                AskAlong(course, area);
            }

            Check(area, editor, phone);
        }

        /// <summary>Runners who turn and jump at random come to the same places as before, at four levels.</summary>
        /// <param name="area">Where they start.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase(AreaId.Hall, "FAC58D2EBAF131CA", "3E57E8C96FC8CF15")]
        [TestCase(AreaId.Zone1, "06C98C1279EA0876", "9F5D4AFFF678A1A4")]
        [TestCase(AreaId.Plaza1, "4DB2B3A754C51FCE", "E405EA272F2E49F8")]
        [TestCase(AreaId.Zone2, "595EFC7BBBE10E1E", "3F4922D33088AAEA")]
        [TestCase(AreaId.Plaza2, "C65671674332D25B", "47FC88284A0B4DE8")]
        [TestCase(AreaId.Zone3, "1F1F7F1AAD57C5A7", "BB165A1B7731DBE7")]
        [TestCase(AreaId.Plaza3, "9525D186D7EE7CCC", "18E813C25519EB17")]
        public void RunnersComeToTheSamePlaces(AreaId area, string editor, string phone)
        {
            _hash = 14695981039346656037UL;
            CourseMap course = Road(3, 0f);
            var random = new Random((int)area + 11);
            foreach (int level in new[] { 0, 5, 20, 52 })
            {
                for (int walk = 0; walk < 24; walk++)
                {
                    float m = course.LengthOf(area) * (float)random.NextDouble();
                    RunnerMotion runner = Rig.Runner(level, course.ToWorld(area, m, 10f * (float)random.NextDouble() - 5f), 0f, course);
                    float degrees = 0f;
                    for (int step = 0; step < 240; step++)
                    {
                        degrees = step % 30 == 0 ? 360f * (float)random.NextDouble() : degrees;
                        runner.Tick(Rig.Push(walk % 3 == 0 ? 0.25f * (degrees - 180f) : degrees, step % 70 == 40, step % 70 >= 40), Rig.Step);
                        Add(runner.State.Feet);
                        Add(runner.State.Velocity);
                        Add(runner.State.M);
                        Add(runner.State.U);
                        Add((int)runner.State.Mode * 100 + (int)runner.State.Area * 10 + runner.State.Deck);
                    }
                }
            }

            Check(area, editor, phone);
        }

        // The road of the game, the one with every gate open, and the one that ends at a fence in the yard.
        private static IEnumerable<CourseMap> Roads()
        {
            yield return Road(3, 0f);
            yield return Road(0, 0f);
            yield return Road(3, 56f);
        }

        private static CourseMap Road(int shutFrom, float closedAt)
        {
            // With the shut gate all eleven files, as the game has them: what lies behind the gate must not be felt in front of it.
            List<AreaData> areas = shutFrom > 0 ? AreaReader.AllAreas() : AreaReader.FirstAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = shutFrom;
            areas.Find(area => area.id == "zone2").closedAt = closedAt;
            return new CourseMap(areas);
        }

        private void AskGrid(CourseMap course, AreaId area)
        {
            float from = (area == AreaId.Hall ? -18f : course.ToWorld(area, 0f, 0f).Z) - 1.5f;
            float to = course.ToWorld(area, course.LengthOf(area), 0f).Z + 1.5f;
            float side = area == AreaId.Hall ? 24.6f : 14.4f;
            int point = 0;
            for (int i = 0; from + 0.193f * i < to; i++)
            {
                float z = from + 0.193f * i;
                float height = course.RoadY(z);
                Add(height);
                Add((int)course.AreaAt(z));
                for (int k = 0; -side + 0.31f * k <= side; k++)
                {
                    float x = -side + 0.31f * k;
                    Add(course.TryGround(x, z, out GroundHit hit) ? 1 : 0);
                    Add(hit.Y);
                    Add(hit.SpeedShare);
                    Add(hit.Rise);
                    Add((int)hit.Area * 10 + hit.Deck);
                    course.ToRoad(area, x, z, out float m, out float u);
                    Add(m);
                    Add(u);
                    Add(course.ToWorld(area, m, u));

                    double way = point % 7 * Math.PI / 3.5 + 0.1;
                    var pushed = new Pushed { X = x, Z = z, Vx = 14f * (float)Math.Sin(way), Vz = 14f * (float)Math.Cos(way) };
                    float feet = height + (point % 5 == 4 ? 6.2f : point % 5 == 3 ? -3f : 0f);
                    course.PushOut(ref pushed.X, ref pushed.Z, ref pushed.Vx, ref pushed.Vz, feet, CourseMap.RunnerRadius);
                    Add(pushed.X);
                    Add(pushed.Z);
                    Add(pushed.Vx);
                    Add(pushed.Vz);
                    point++;
                }
            }
        }

        private void AskAlong(CourseMap course, AreaId area)
        {
            float length = course.LengthOf(area);
            Add(length);
            Add(course.WayEndM(area));
            Add(course.ClosedTouchM(area));
            Add(course.IsShut(area) ? 1 : 0);
            for (float m = -2f; m <= length + 2f; m += 0.107f)
            {
                Add(course.TryWidth(area, m, out float middle, out float half) ? 1 : 0);
                Add(middle);
                Add(half);
                Add(course.ToWorld(area, m, 1.7f));
            }
        }

        private void Check(AreaId area, string editor, string phone)
        {
            bool wide = _big + 1f - _big > 0.5f;
            string found = _hash.ToString("X16", CultureInfo.InvariantCulture);
            Assert.That(found, Is.EqualTo(wide ? editor : phone), area + (wide ? ", 64 bits in between" : ", 32 bits"));
        }

        private void Add(V3 point)
        {
            Add(point.X);
            Add(point.Y);
            Add(point.Z);
        }

        private void Add(float value)
        {
            Add(new Bits { Number = value }.Whole);
        }

        // FNV-1a over whole numbers.
        private void Add(int value)
        {
            _hash = unchecked((_hash ^ (uint)value) * 1099511628211UL);
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct Bits
        {
            [FieldOffset(0)]
            public float Number;

            [FieldOffset(0)]
            public int Whole;
        }

        private struct Pushed
        {
            public float X, Z, Vx, Vz;
        }
    }
}
