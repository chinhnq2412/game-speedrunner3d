using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>Two assemblies hold the rule of the road and two readers read its files: here they are compared.</summary>
    public sealed class RoadDataTests
    {
        private static IEnumerable<string> Ids => AreaReader.Ids;

        /// <summary>The keys stand where the runner's ground is: AreaSpace and CourseMap agree along the whole road with its nine zones.</summary>
        [Test]
        public void KeysAndGroundUseOneRule()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "zone2").closedAt = 0f;
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            var course = new CourseMap(areas);
            var space = new AreaSpace(areas);
            int points = 0;
            for (var area = AreaId.Hall; area < AreaId.Crown; area++)
            {
                for (float m = area == AreaId.Hall ? -17f : 0f; m <= course.LengthOf(area); m += 0.7f)
                {
                    for (float u = -5f; u <= 5f; u += 2.5f)
                    {
                        V3 ground = course.ToWorld(area, m, u);
                        space.ToWorld(area, m, u, out float x, out float y, out float z);
                        string where = area + " m " + m + " u " + u;
                        Assert.That(Vector3.Distance(new Vector3(x, y, z), new Vector3(ground.X, ground.Y, ground.Z)), Is.LessThan(0.001f), where);
                        course.ToRoad(area, x, z, out float m1, out float u1);
                        space.ToRoad(area, x, z, out float m2, out float u2);
                        Assert.That(new Vector2(m1 - m2, u1 - u2).magnitude, Is.LessThan(0.001f), where + " and back");
                        points++;
                    }
                }
            }

            Assert.That(points, Is.GreaterThan(16000));
        }

        /// <summary>Test T13: JsonUtility reads every value of the area and key files that the strict reader reads.</summary>
        /// <param name="id">Id of the area file.</param>
        [TestCaseSource(nameof(Ids))]
        public void BothReadersReadTheSame(string id)
        {
            TextAsset area = Text("Areas/" + id + ".json");
            TextAsset keys = Text("Keys/keys-" + id + ".json");
            int values = Same(AreaReader.Area(id), AreaFiles.ReadAreas(new[] { area })[0], id);
            values += Same(AreaReader.Keys(id), AreaFiles.ReadKeys(new[] { keys })[0], "keys-" + id);
            TestContext.WriteLine(id + ": " + values + " values");
            Assert.That(values, Is.GreaterThan(500));
        }

        /// <summary>A danger that a file does not name is not there in the game either: JsonUtility would make an empty one, which the rules take for real.</summary>
        /// <param name="id">Id of the area file.</param>
        [TestCaseSource(nameof(Ids))]
        public void ADangerThatIsNotNamedIsNotThere(string id)
        {
            AreaData strict = AreaReader.Area(id);
            AreaData read = AreaFiles.ReadAreas(new[] { Text("Areas/" + id + ".json") })[0];
            Assert.That(read.wind == null, Is.EqualTo(strict.wind == null), "wind");
            Assert.That(read.press == null, Is.EqualTo(strict.press == null), "presses");
            Assert.That(read.belts == null, Is.EqualTo(strict.belts == null), "belts");
            Assert.That(read.fade == null, Is.EqualTo(strict.fade == null), "keys that fall");
            Assert.That(read.swing == null, Is.EqualTo(strict.swing == null), "bolsters");
            Assert.That(read.tyres == null, Is.EqualTo(strict.tyres == null), "tyres");
            Assert.That(read.beacons == null, Is.EqualTo(strict.beacons == null), "beacons");
            Assert.That(read.chase == null, Is.EqualTo(strict.chase == null), "chase");
            Assert.That(read.steps == null, Is.EqualTo(strict.steps == null), "steps");
            Assert.That(read.bank == null, Is.EqualTo(strict.bank == null), "Bank key");
            Assert.That(read.go == null, Is.EqualTo(strict.go == null), "Go gate");
            Assert.That(read.light == null, Is.EqualTo(strict.light == null), "light");
        }

        private static TextAsset Text(string path)
        {
            return new TextAsset(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data", path))) { name = path };
        }

        // Compares two objects field by field. The strict reader leaves out what a file does not name; JsonUtility makes it empty.
        private static int Same(object strict, object unity, string where)
        {
            if (strict == null || (strict is System.Array none && none.Length == 0) || (strict is string text && text.Length == 0))
            {
                Assert.That(IsEmpty(unity), Is.True, where + ": only JsonUtility has a value");
                return 0;
            }

            if (strict is System.Array list)
            {
                var other = (System.Array)unity;
                Assert.That(other, Is.Not.Null, where);
                Assert.That(other.Length, Is.EqualTo(list.Length), where);
                int sum = 0;
                for (int i = 0; i < list.Length; i++)
                {
                    sum += Same(list.GetValue(i), other.GetValue(i), where + "[" + i + "]");
                }

                return sum;
            }

            if (strict is float number)
            {
                Assert.That((float)unity, Is.EqualTo(number).Within(1e-5f), where);
                return 1;
            }

            if (strict.GetType().IsPrimitive || strict is string)
            {
                Assert.That(unity, Is.EqualTo(strict), where);
                return 1;
            }

            int values = 0;
            foreach (FieldInfo field in strict.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                values += Same(field.GetValue(strict), unity == null ? null : field.GetValue(unity), where + "." + field.Name);
            }

            return values;
        }

        private static bool IsEmpty(object value)
        {
            if (value == null || (value is string text && text.Length == 0) || (value is System.Array list && list.Length == 0))
            {
                return true;
            }

            if (value.GetType().IsPrimitive)
            {
                return System.Convert.ToDouble(value) == 0.0;
            }

            foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!IsEmpty(field.GetValue(value)))
                {
                    return false;
                }
            }

            return !(value is string) && !(value is System.Array);
        }
    }
}
