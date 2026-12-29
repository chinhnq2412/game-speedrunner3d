using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>Numbers of the keys and the search by place, over every built key of the road. No engine.</summary>
    public sealed class KeyMapTests
    {
        /// <summary>A key number leads back to its key, and the middle of a key finds that key.</summary>
        [Test]
        public void EveryKeyIsFoundAtItsMiddle()
        {
            KeyMap map = TestFloor.Map;
            var numbers = new HashSet<int>();
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                var area = (AreaId)i;
                for (int k = 0; k < map.CountOf(area); k++)
                {
                    int key = map.KeyOf(area, k);
                    Assert.That(numbers.Add(key), "number " + key + " is used twice");
                    Assert.That(map.TryResolve(key, out AreaId found, out int index));
                    Assert.That(found, Is.EqualTo(area));
                    Assert.That(index, Is.EqualTo(k));
                    KeyData keys = map.KeysOf(area);
                    map.Space.ToWorld(area, keys.m[k], keys.u[k], out float x, out _, out float z);
                    Assert.That(map.Find(area, x, z), Is.EqualTo(key), area + " key " + k);
                }
            }

            Assert.That(numbers.Count, Is.GreaterThan(1000));
        }

        /// <summary>A foot in the seam gets the nearest key, never nothing.</summary>
        [Test]
        public void AFootInTheSeamFindsANeighbour()
        {
            KeyMap map = TestFloor.Map;
            KeyData keys = map.KeysOf(AreaId.Zone1);
            map.Space.ToWorld(AreaId.Zone1, keys.m[0], keys.u[0] - keys.halfU[0] - 0.11f, out float x, out _, out float z);
            int found = map.Find(AreaId.Zone1, x, z);
            Assert.That(found, Is.EqualTo(map.KeyOf(AreaId.Zone1, 0)).Or.EqualTo(map.KeyOf(AreaId.Zone1, 1)));
        }

        /// <summary>The Bank key is the last key of a plaza; the floor sinks it with the dwell.</summary>
        /// <param name="plaza">Plaza.</param>
        [TestCase(AreaId.Plaza1)]
        [TestCase(AreaId.Plaza2)]
        [TestCase(AreaId.Plaza3)]
        public void TheBankKeyComesLast(AreaId plaza)
        {
            KeyMap map = TestFloor.Map;
            int count = map.CountOf(plaza);
            for (int k = 0; k < count; k++)
            {
                Assert.That(map.LookOf(plaza, k).Paint == CapPaint.Bank, Is.EqualTo(k == count - 1), plaza + " key " + k);
            }
        }

        /// <summary>There and back between road and world, on the level and on the ramp.</summary>
        /// <param name="area">Area.</param>
        /// <param name="m">Metres along the road.</param>
        [TestCase(AreaId.Hall, 4f)]
        [TestCase(AreaId.Zone1, 50f)]
        [TestCase(AreaId.Plaza1, 12f)]
        [TestCase(AreaId.Zone2, 30f)]
        [TestCase(AreaId.Zone3, 3f)]
        [TestCase(AreaId.Zone3, 90f)]
        [TestCase(AreaId.Plaza3, 12f)]
        public void RoadAndWorldAgree(AreaId area, float m)
        {
            AreaSpace space = TestFloor.Map.Space;
            space.ToWorld(area, m, 1.5f, out float x, out _, out float z);
            space.ToRoad(area, x, z, out float back, out float u);
            Assert.That(back, Is.EqualTo(m).Within(0.001f));
            Assert.That(u, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(x, Is.EqualTo(-1.5f).Within(0.001f), "u grows to the left");
        }

        /// <summary>A ring mark takes only keys that lie wholly inside it.</summary>
        [Test]
        public void AMarkTakesOnlyKeysInsideIt()
        {
            KeyMap map = TestFloor.Map;
            KeyData keys = map.KeysOf(AreaId.Zone2);
            var found = new List<int>();
            map.Collect(new MarkArea { Area = AreaId.Zone2, M = 30f, U = 0f, Radius = 3f }, found);
            Assert.That(found, Is.Not.Empty);
            foreach (int key in found)
            {
                Assert.That(map.TryResolve(key, out AreaId area, out int k));
                Assert.That(area, Is.EqualTo(AreaId.Zone2));
                float dm = System.Math.Abs(keys.m[k] - 30f) + keys.halfM[k];
                float du = System.Math.Abs(keys.u[k]) + keys.halfU[k];
                Assert.That((dm * dm) + (du * du), Is.LessThan(3.3f * 3.3f));
            }
        }
    }
}
