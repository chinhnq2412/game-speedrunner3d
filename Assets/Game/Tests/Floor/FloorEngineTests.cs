using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>
    /// The two components with real shaders and meshes, in Edit Mode. Needs the engine; the small runner of DevTools cannot run
    /// this class. The materials are made here, so the test does not depend on the material builder.
    /// </summary>
    public sealed class FloorEngineTests
    {
        private readonly List<Object> _made = new List<Object>();
        private KeyFloor _floor;
        private SnowKick _snow;

        /// <summary>Builds the whole floor and connects the snow.</summary>
        [SetUp]
        public void SetUp()
        {
            var art = Keep(ScriptableObject.CreateInstance<FloorArt>());
            art.Set(MaterialOf("SR/KeyCap"), MaterialOf("SR/Snow"), MaterialOf("SR/Particle"), MaterialOf("SR/Shade"), Data("keycaps"), Data("sr-palette"));
            var tuning = Keep(ScriptableObject.CreateInstance<SnowTuning>());
            tuning.Fill(JsonUtility.FromJson<SnowTiersData>(Data("snow-tiers").text));
            var host = Keep(new GameObject("floor under test"));
            _floor = host.AddComponent<KeyFloor>();
            _floor.Art = art;
            var keys = new List<KeyData>();
            foreach (string id in TestFloor.Ids)
            {
                keys.Add(AreaReader.Keys(id));
            }

            _floor.Load(AreaReader.FirstAreas(), keys);
            _snow = host.AddComponent<SnowKick>();
            _snow.Connect(art, tuning, _floor);
        }

        /// <summary>Removes everything again.</summary>
        [TearDown]
        public void TearDown()
        {
            // Outside Play Mode the engine does not call OnDestroy.
            _snow.Release();
            _floor.Unload();
            for (int i = _made.Count - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(_made[i]);
            }

            _made.Clear();
        }

        /// <summary>No shader of the floor has an error, and nothing falls back to the pink one.</summary>
        /// <param name="shader">Name of the shader.</param>
        [TestCase("SR/KeyCap")]
        [TestCase("SR/Snow")]
        [TestCase("SR/VertexLit")]
        [TestCase("SR/Mark")]
        [TestCase("SR/Beam")]
        [TestCase("SR/Particle")]
        [TestCase("SR/Shade")]
        [TestCase("SR/SignSdf")]
        public void ShadersCompile(string shader)
        {
            Shader found = Shader.Find(shader);
            Assert.That(found, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(found), Is.False);
        }

        /// <summary>A step writes the depth and the light of its key into the state texture, and the key comes back up.</summary>
        [Test]
        public void AStepReachesTheTexture()
        {
            KeyData keys = _floor.Map.KeysOf(AreaId.Zone1);
            _floor.Map.Space.ToWorld(AreaId.Zone1, keys.m[40], keys.u[40], out float x, out _, out float z);
            int key = _floor.FindKey(AreaId.Zone1, x, z);
            Assert.That(key, Is.EqualTo(_floor.Map.KeyOf(AreaId.Zone1, 40)));
            _floor.Press(key);
            _floor.Tick(0.1f);
            _floor.Present(new V3(x, 0f, z), 6f);
            KeyState down = StateOf(key);
            Assert.That(down.Depth, Is.EqualTo(0.07f).Within(0.001f));
            _floor.Tick(0.5f);
            _floor.Present(new V3(x, 0f, z), 6f);
            Assert.That(StateOf(key).Depth, Is.Zero);
        }

        /// <summary>
        /// Every danger has one red: the threat look of a key and the three materials of the marks on the floor. The materials are those
        /// of the project, so this fails when the palette was changed and the material builder was not run.
        /// </summary>
        [Test]
        public void EveryDangerHasTheSameRed()
        {
            PaletteData palette = JsonUtility.FromJson<PaletteData>(Data("sr-palette").text);
            Color coral = palette.Colour("coral");
            var seen = new List<string>();
            foreach ((string name, string slot) in new[] { ("SR_KeyCap", "_Coral"), ("SR_MarkFlat", "_Body"), ("SR_MarkRing", "_Body"), ("SR_MarkBand", "_Body") })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + name + ".mat");
                Assert.That(material, Is.Not.Null, name);
                Color red = material.GetColor(slot);
                seen.Add(name);
                Assert.That(new Vector3(red.r - coral.r, red.g - coral.g, red.b - coral.b).magnitude, Is.LessThan(0.004f), name + " has " + ColorUtility.ToHtmlStringRGB(red));
            }

            Assert.That(seen.Count, Is.EqualTo(4));
        }

        /// <summary>A shade lies under every runner: strong and tight under a foot on the ground, paler and wider in the air, none high up.</summary>
        [Test]
        public void ShadesLieUnderTheFeet()
        {
            FootShades shades = _floor.gameObject.AddComponent<FootShades>();
            shades.Connect(_floor.Art);
            shades.Begin();
            shades.Add(new Vector3(1f, 2f, 3f), 0f, 0f, 1f);
            shades.Add(new Vector3(1f, 2f, 3f), 17f, 1f, 0f);
            shades.Add(new Vector3(1f, 2f, 3f), 0f, 3f, 0f);
            Assert.That(shades.Count, Is.EqualTo(2));
            CardVertex down = shades.Cards[0];
            CardVertex up = shades.Cards[4];
            Assert.That(down.Colour.a, Is.EqualTo(255));
            Assert.That(up.Colour.a, Is.LessThan(140));
            Assert.That(shades.Cards[7].Position.x - up.Position.x, Is.GreaterThan(1.1f * (shades.Cards[3].Position.x - down.Position.x)));
            Assert.That(shades.Cards[5].Position.y - up.Position.y, Is.GreaterThan(0.3f), "it follows the ramp");
            shades.Add(new Vector3(1f, 2f, 3f), 0f, 0f, 1f, 2f);
            Assert.That(shades.Cards[11].Position.x - shades.Cards[8].Position.x, Is.EqualTo(2f * (shades.Cards[3].Position.x - down.Position.x)).Within(0.001f), "Klonk casts a larger one");
            shades.Show();
            Assert.That(_floor.transform.Find("Shades below the feet").GetComponent<MeshRenderer>().enabled, Is.True);
            shades.Release();
        }

        /// <summary>Marks turn keys to the threat look and back.</summary>
        [Test]
        public void MarksComeAndGo()
        {
            var mark = new MarkArea { Area = AreaId.Zone2, M = 30f, U = 0f, Radius = 3f };
            var inside = new List<int>();
            _floor.Map.Collect(mark, inside);
            _floor.SetMarks(new[] { mark });
            _floor.Present(default, 0f);
            Assert.That(StateOf(inside[0]).Coral, Is.EqualTo(1f).Within(0.01f));
            _floor.SetMarks(new MarkArea[0]);
            _floor.Present(default, 0f);
            Assert.That(StateOf(inside[0]).Coral, Is.Zero);
        }

        /// <summary>The Bank key sinks with the dwell and rises when the runner leaves.</summary>
        [Test]
        public void TheBankKeySinksWithTheDwell()
        {
            int bank = _floor.Map.KeyOf(AreaId.Plaza1, _floor.Map.CountOf(AreaId.Plaza1) - 1);
            _floor.SetDwell(AreaId.Plaza1, 0.5f);
            _floor.Tick(0.02f);
            _floor.Present(default, 0f);
            Assert.That(StateOf(bank).Dwell, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(StateOf(bank).Depth, Is.EqualTo(0.035f).Within(0.001f));
            _floor.SetDwell(AreaId.Plaza1, 0f);
            _floor.Tick(0.2f);
            _floor.Present(default, 0f);
            Assert.That(StateOf(bank).Depth, Is.Zero);
        }

        /// <summary>A step shows snow and a track; a running game allocates nothing.</summary>
        [Test]
        public void AStepShowsSnowAndMakesNoGarbage()
        {
            _floor.Present(new V3(0f, 0f, 40f), 12f);
            _snow.Step(new V3(0f, 0f, 40f), 12f, 0f, RunnerRank.Tavi);
            _snow.Present(new V3(0f, 3.4f, 33f), 0.05f);
            Assert.That(_snow.ShownPieces, Is.GreaterThanOrEqualTo(16));
            int key = _floor.FindKey(AreaId.Zone1, 0f, 40f);
            _floor.Present(new V3(0f, 0f, 40f), 12f);
            Assert.That(StateOf(key).Dwell, Is.GreaterThan(0.5f), "the track");
            var place = new V3(0f, 0f, 42f);
            var parts = new (string Name, TestDelegate Run)[]
            {
                ("find and press a key", () => _floor.Press(_floor.FindKey(AreaId.Zone1, 0f, 42f))),
                ("move the keys", () => _floor.Tick(0.02f)),
                ("show the keys", () => _floor.Present(place, 12f)),
                ("throw snow", () => _snow.Step(place, 12f, 0f, RunnerRank.Tavi)),
                ("show the snow", () => _snow.Present(new V3(0f, 3.4f, 35f), 0.0167f))
            };
            for (int i = 0; i < 3; i++)
            {
                foreach ((string _, TestDelegate run) in parts)
                {
                    run();
                }
            }

            var wasteful = new List<string>();
            foreach ((string name, TestDelegate run) in parts)
            {
                // Resolve() keeps the "not"; the bare constraint would answer the opposite.
                IConstraint clean = ((IResolveConstraint)Is.Not.AllocatingGCMemory()).Resolve();
                if (!clean.ApplyTo(run).IsSuccess)
                {
                    wasteful.Add(name);
                }
            }

            Assert.That(string.Join(", ", wasteful), Is.Empty);
        }

        /// <summary>A second Load leaves no object behind.</summary>
        [Test]
        public void LoadingTwiceLeavesNothingBehind()
        {
            int before = _floor.transform.childCount;
            var keys = new List<KeyData>();
            foreach (string id in TestFloor.Ids)
            {
                keys.Add(AreaReader.Keys(id));
            }

            _floor.Load(AreaReader.FirstAreas(), keys);
            Assert.That(_floor.transform.childCount, Is.EqualTo(before));
        }

        /// <summary>
        /// The road of all eleven files: ten groups with a texture of their own, pieces on a climb that reach one another, and a step on the
        /// last key of zone 9 that arrives in the texture of its group.
        /// </summary>
        [Test]
        public void TheWholeRoadLoads()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _floor.Load(TestFloor.WholeAreas(), TestFloor.WholeKeys());
            TestContext.WriteLine("whole road loaded in " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s, " + _floor.transform.childCount + " objects");
            for (int group = 0; group < KeyMap.GroupCount; group++)
            {
                Assert.That(_floor.StateTexture(group), Is.Not.Null, "group " + group);
                Assert.That(_floor.StateTexture(group).height, Is.EqualTo(KeyStatePacker.Height));
            }

            // Two pieces of the climb of zone 7: the end of the first is the start of the second.
            Transform first = _floor.transform.Find("Keys Zone7 60 near");
            Transform second = _floor.transform.Find("Keys Zone7 65 near");
            Assert.That((first.TransformPoint(0f, 0f, 5f) - second.position).magnitude, Is.LessThan(0.002f));
            Assert.That(second.position.y - first.position.y, Is.GreaterThan(0.4f));

            AreaSpace space = _floor.Map.Space;
            int last = _floor.Map.CountOf(AreaId.Zone9) - 1;
            KeyData keys = _floor.Map.KeysOf(AreaId.Zone9);
            space.ToWorld(AreaId.Zone9, keys.m[last], keys.u[last], out float x, out float y, out float z);
            int key = _floor.FindKey(AreaId.Zone9, x, z);
            Assert.That(key, Is.EqualTo(_floor.Map.KeyOf(AreaId.Zone9, last)));
            _floor.Press(key);
            _floor.Tick(0.1f);
            _floor.Present(new V3(x, y, z), 6f);
            Assert.That(StateOf(key).Depth, Is.EqualTo(0.07f).Within(0.001f));
        }

        private KeyState StateOf(int key)
        {
            Texture2D states = _floor.StateTexture(KeyMap.GroupOf(key));
            return KeyStatePacker.Read(states.GetRawTextureData(), KeyMap.SlotOf(key));
        }

        private Material MaterialOf(string shader)
        {
            return Keep(new Material(Shader.Find(shader)));
        }

        private T Keep<T>(T made)
            where T : Object
        {
            _made.Add(made);
            return made;
        }

        private static TextAsset Data(string file)
        {
            return AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Data/Art/" + file + ".json");
        }
    }
}
