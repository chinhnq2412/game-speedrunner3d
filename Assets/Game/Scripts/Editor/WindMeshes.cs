using System;
using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Makes what the wind of a zone moves, and the view that moves it: two meshes with the blades of all fans and all streamers, one with
    /// the faces of the lamps, and for each fan column one with ribbons and grains of snow. The shaders SR/Wind, SR/Lamp and SR/Gust say what
    /// the numbers in these meshes mean.
    /// </summary>
    internal sealed class WindMeshes
    {
        private const string Batch = "-wind", SecondBatch = "-wind-2", LampBatch = "-lamp-faces", GustBatch = "-gust-";

        // The heights at which the two bands of a streamer are tied to its pole.
        private static readonly float[] TiedAt = { 2.95f, 2.61f };

        // The ribbons of a column as in picture 28: four rows across the road, three heights, and every fourth ribbon left out.
        private const int Rows = 4, LeftOut = 4;
        private static readonly float[] Heights = { 0.55f, 1.75f, 2.95f };
        private const int WayPoints = 14, CurlPoints = 12;
        private const float RibbonAlpha = 0.9f, GrainAlpha = 0.95f;

        // The ribbons of a wide road blow in several rows side by side, each about this wide.
        private const float RibbonsWide = 8f;

        // Grains start at the rings of the fans and fly a little beyond the other edge: this far more than the road is wide.
        private const int Grains = 70, GrainsMore = 35;
        private const float GrainStart = 0.4f, GrainBeyond = 2.6f, GrainHigh = 3f;

        private readonly AlleyPlan _plan;
        private readonly string _name;
        private readonly Color32 _white;

        /// <summary>Creates the maker.</summary>
        /// <param name="plan">Where everything stands.</param>
        /// <param name="palette">All colours.</param>
        public WindMeshes(AlleyPlan plan, PaletteData palette)
        {
            _plan = plan;
            _name = plan.Area.ToString().ToLowerInvariant();
            _white = palette.Colour("white");
        }

        /// <summary>Names of the models that are not there yet. A plain bar moves in their place.</summary>
        public SortedSet<string> Missing { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The blades with the streamers, and the faces of the lamps. The ribbons come and go by themselves.</summary>
        public List<Renderer> Small { get; } = new List<Renderer>();

        /// <summary>Makes the meshes and the view.</summary>
        /// <param name="parent">Root of the zone, at the origin of the world.</param>
        /// <returns>The view. The game gives it the clock.</returns>
        public WindView Build(Transform parent)
        {
            Transform root = new GameObject("Wind").transform;
            root.SetParent(parent, false);
            Renderer[] moving = { Show("Blades and streamers", root, Moving(false), MaterialBuilder.Wind), Show("Blades and streamers further on", root, Moving(true), MaterialBuilder.Wind) };
            MeshRenderer faces = Show("Faces of the lamps", root, Faces(), MaterialBuilder.Lamp);
            var ribbons = new Renderer[_plan.Columns.Count];
            for (int i = 0; i < ribbons.Length; i++)
            {
                MeshRenderer ribbon = Show("Gust " + (i + 1), root, Gust(i), MaterialBuilder.Gust);
                ribbon.transform.position = _plan.Columns[i];
                ribbon.receiveShadows = false;
                ribbon.enabled = false;
                ribbons[i] = ribbon;
            }

            Small.AddRange(moving);
            Small.Add(faces);
            LampFaces lamps = faces.gameObject.AddComponent<LampFaces>();
            lamps.Configure(faces);
            WindView view = root.gameObject.AddComponent<WindView>();
            view.Configure(Road.NumberOf(_plan.Area), moving, lamps, ribbons);
            return view;
        }

        /// <summary>Shows a mesh that throws no shadow.</summary>
        /// <param name="title">Name of its object.</param>
        /// <param name="parent">Its parent, at the origin of the world.</param>
        /// <param name="mesh">The mesh, an asset.</param>
        /// <param name="material">Name of the material.</param>
        /// <returns>The renderer.</returns>
        internal static MeshRenderer Show(string title, Transform parent, Mesh mesh, string material)
        {
            var thing = new GameObject(title);
            thing.transform.SetParent(parent, false);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer shown = thing.AddComponent<MeshRenderer>();
            shown.sharedMaterial = PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(material));
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.lightProbeUsage = LightProbeUsage.Off;
            shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return shown;
        }

        // The blades and streamers of the first half of the columns, or of the second one: from Tumble Hill only the first one is near enough
        // to be drawn. The dice go on through both halves.
        private Mesh Moving(bool second)
        {
            var sheet = new MeshSheet();
            var random = new Dice(4);
            int half = _plan.Columns.Count / 2;
            SceneryBatches.Source blades = MeshSheet.ModelOf(PropList.WindBlades, Missing);
            for (int i = 0; i < _plan.Fans.Count; i++)
            {
                // Each fan stands at another angle, or twenty of them would turn like one.
                float angle = 90f * random.Share();
                if (i / 2 >= half != second)
                {
                    continue;
                }

                Stand fan = _plan.Fans[i];
                Quaternion turn = Quaternion.Euler(0f, fan.Turn, 0f);
                Quaternion spin = turn * Quaternion.AngleAxis(angle, Vector3.forward);
                float axle = fan.Turn * Mathf.Deg2Rad;
                Vector3 hub = fan.At + (turn * AlleyPlan.Hub);
                sheet.AddTurning(blades, at => spin * at, spin, _ => hub, _ => Vector4.zero, axle);
            }

            SceneryBatches.Source bands = MeshSheet.ModelOf(PropList.WindBand, Missing);
            float length = bands.At.Max(at => Mathf.Abs(at.x));
            float lies = Mathf.Sign(bands.At.Sum(at => at.x));
            for (int i = 0; i < _plan.Streamers.Count; i++)
            {
                float random01 = random.Share();
                if (i / 2 >= half != second)
                {
                    continue;
                }

                float flies = _plan.WayOf(i / 2);
                Quaternion turn = Quaternion.Euler(0f, flies == lies ? 0f : 180f, 0f);

                // The axis round which a band sinks when the wind drops: it turns the way of the wind downwards.
                float axle = flies < 0f ? 0f : Mathf.PI;
                Vector3 pole = _plan.Streamers[i].At;
                sheet.AddTurning(bands, at => turn * (at - (TiedTo(at) * Vector3.up)), turn, at => pole + (TiedTo(at) * Vector3.up),
                    at => new Vector4(1f, Mathf.Abs(at.x) / length, 6f * (random01 + (TiedTo(at) == TiedAt[0] ? 0f : 0.4f)), 0f), axle);
            }

            return SceneryBatches.Refill(_name + (second ? SecondBatch : Batch), sheet.Fill);
        }

        private static float TiedTo(Vector3 at)
        {
            return Mathf.Abs(at.y - TiedAt[0]) < Mathf.Abs(at.y - TiedAt[1]) ? TiedAt[0] : TiedAt[1];
        }

        private Mesh Faces()
        {
            var sheet = new MeshSheet();
            foreach (Stand lamp in _plan.Lamps)
            {
                sheet.AddLamp(lamp.Place, 0, _white);
            }

            return SceneryBatches.Refill(_name + LampBatch, sheet.Fill);
        }

        private Mesh Gust(int column)
        {
            var sheet = new MeshSheet();
            var random = new Dice(50 + column);
            float way = _plan.WayOf(column);
            float steep = _plan.SteepOf(column);
            float wide = 2f * _plan.Half;
            int fields = Mathf.Max(1, Mathf.RoundToInt(wide / RibbonsWide));
            for (int field = 0; field < fields; field++)
            {
                float x = wide * (((field + 0.5f) / fields) - 0.5f);
                for (int i = 0; i < Rows * Heights.Length; i++)
                {
                    if ((i + column + field) % LeftOut != LeftOut - 1)
                    {
                        float across = Mathf.Lerp(0.1f, 0.9f, (i / Heights.Length) / (Rows - 1f)) - 0.5f;
                        float z = (across * _plan.Data.wind.length) + Between(random, -0.5f, 0.5f);
                        AddRibbon(sheet, random, way, new Vector3(x, Heights[i % Heights.Length] + Between(random, -0.25f, 0.25f) + (steep * z), z), i);
                    }
                }
            }

            for (int i = 0; i < Grains + (GrainsMore * (fields - 1)); i++)
            {
                AddGrain(sheet, random, way, steep);
            }

            return SceneryBatches.Refill(_name + GustBatch + (column + 1), mesh =>
            {
                sheet.Fill(mesh);

                // The grains fly out of the box that Unity finds round their starts.
                float side = _plan.Half + wide + GrainBeyond;
                float climbs = steep * _plan.Data.wind.length;
                mesh.bounds = new Bounds(new Vector3(0f, 0.5f * GrainHigh, 0f), new Vector3(2f * side, GrainHigh + climbs + 2f, _plan.Data.wind.length + 2f));
            });
        }

        // A long flat wave; every second one ends in a curl.
        private void AddRibbon(MeshSheet sheet, Dice random, float way, Vector3 middle, int number)
        {
            float from = -way * Between(random, 2f, 3.8f);
            float length = Between(random, 4.6f, 7.2f);
            float wave = Between(random, 0.1f, 0.2f);
            var line = new List<Vector2>();
            for (int i = 0; i < WayPoints; i++)
            {
                float t = i / (WayPoints - 1f);
                line.Add(new Vector2(from + (way * length * t), wave * Mathf.Sin((5f * t) + (0.8f * number))));
            }

            if (number % 2 == 0)
            {
                Vector2 end = line[line.Count - 1];
                float radius = Between(random, 0.3f, 0.46f);
                for (int i = 0; i < CurlPoints; i++)
                {
                    float turn = Mathf.Lerp(0.25f, 5.2f, i / (CurlPoints - 1f));
                    line.Add(end + new Vector2(way * radius * Mathf.Sin(turn), radius * (1f - Mathf.Cos(turn)) * (1f - (0.06f * turn))));
                }
            }

            float start = random.Share();
            float all = Enumerable.Range(1, line.Count - 1).Sum(i => (line[i] - line[i - 1]).magnitude);
            float gone = 0f;
            int first = sheet.Count;
            Color32 colour = _white;
            colour.a = (byte)(255f * RibbonAlpha);
            for (int i = 0; i < line.Count; i++)
            {
                gone += i > 0 ? (line[i] - line[i - 1]).magnitude : 0f;
                Vector2 along = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;

                // Thin at both ends, a tenth of a metre in the middle.
                float half = 0.01f + (0.05f * Mathf.Pow(Mathf.Sin(Mathf.PI * (i + 0.5f) / line.Count), 0.7f));
                foreach (float edge in new[] { -half, half })
                {
                    Vector2 at = line[i] + (edge * new Vector2(-along.y, along.x));
                    sheet.Point(middle + new Vector3(at.x, at.y, 0f), Vector3.back, colour, new Vector4(gone / all, start, 0f, 0f), Vector4.zero);
                }

                if (i > 0)
                {
                    int here = first + (2 * i);
                    sheet.Corners.AddRange(new[] { here - 2, here - 1, here, here, here - 1, here + 1 });
                }
            }
        }

        private void AddGrain(MeshSheet sheet, Dice random, float way, float steep)
        {
            // More of them near the ground: they are blown off the keys.
            float high = random.Share();
            var start = new Vector3(-way * (_plan.Half + GrainStart), 0.1f + (GrainHigh * high * high), (random.Share() - 0.5f) * _plan.Data.wind.length);
            start.y += steep * start.z;
            float half = Between(random, 0.018f, 0.05f);
            float bob = Between(random, 0.05f, 0.3f);
            float begins = random.Share();
            Color32 colour = _white;
            colour.a = (byte)(255f * GrainAlpha);
            int first = sheet.Count;
            foreach (Vector2 corner in new[] { new Vector2(-half, 0f), new Vector2(0f, half), new Vector2(half, 0f), new Vector2(0f, -half) })
            {
                sheet.Point(start + (Vector3)corner, Vector3.back, colour, new Vector4(0f, begins, 1f, 0f), new Vector4(corner.x, corner.y, way * ((2f * _plan.Half) + GrainBeyond), bob));
            }

            sheet.Corners.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        private static float Between(Dice random, float low, float high)
        {
            return Mathf.Lerp(low, high, random.Share());
        }

        // The same numbers in every build, so that the meshes stay as they are.
        private sealed class Dice
        {
            private readonly System.Random _random;

            public Dice(int seed)
            {
                _random = new System.Random(seed);
            }

            public float Share()
            {
                return (float)_random.NextDouble();
            }
        }
    }
}
