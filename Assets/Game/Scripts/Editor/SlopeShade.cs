using System;
using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// The long shadow of Gust Alley on the slope of the mountain, as in picture 28. It lies 30 to 40 m beside the road, too far away for the
    /// shadow map, so it is a flat mesh that is laid on the snow while the scene is built. Every shape is drawn as the sun sees it, on an
    /// upright plane along the middle of the road, and is then thrown from there onto the triangles of the snow.
    /// </summary>
    internal sealed class SlopeShade
    {
        private const string Batch = "zone4-slope-shade";

        // Lit snow of picture 28 is #EAD3D8, its shadow #9B9FBD: this colour with this cover makes the one from the other.
        private static readonly Color32 Shade = new Color32(0x5A, 0x7D, 0xAF, 170);
        private const float BladeShare = 0.4f;

        // The deck with its skirt, the low walls, and the legs of the masts, which fade out downwards.
        private const float Step = 1.5f, Skirt = 0.95f, WallHeight = 0.9f, LegHalf = 0.35f, LegLength = 14f, LegStep = 2f;
        private const int BandRows = 3;

        private const int RingSides = 24, LampSides = 12, HutSides = 8;
        private const float MastHalf = 0.2f, PostHalf = 0.08f, LampRadius = 0.55f, HutHalf = 1f, HutHeight = 2.3f;

        // Above the snow, because one triangle of the shadow may lie over an edge between two triangles of the snow.
        private const float Above = 0.2f;
        private const float Farthest = 90f, Bin = 5f;

        private readonly AlleyPlan _plan;
        private readonly Vector3 _sun;
        private readonly Vector3 _start;
        private readonly Dictionary<int, List<Vector3[]>> _snow = new Dictionary<int, List<Vector3[]>>();
        private readonly List<Vector3> _at = new List<Vector3>();
        private readonly List<Color32> _colours = new List<Color32>();
        private readonly List<int> _corners = new List<int>();
        private readonly Dictionary<(Vector3 At, byte Cover), int> _made = new Dictionary<(Vector3 At, byte Cover), int>();

        /// <summary>Reads the snow beside the zone.</summary>
        /// <param name="plan">Where everything stands.</param>
        /// <param name="ground">Maker of the open snow.</param>
        public SlopeShade(AlleyPlan plan, GroundMeshBuilder ground)
        {
            _plan = plan;
            _sun = AreaLight.TowardsSun(plan.Data.light.height, plan.Data.light.turn);
            _start = plan.World(0f, 0f);
            float end = _start.z + plan.Data.length;
            foreach (Vector2 piece in ground.Pieces().Where(piece => piece.y > _start.z && piece.x < end + Farthest))
            {
                MeshLists<SurfaceVertex> mesh = ground.Build(piece.x, piece.y);
                for (int i = 0; i < mesh.Triangles.Count; i += 3)
                {
                    Keep(mesh.Vertices[mesh.Triangles[i]].Position, mesh.Vertices[mesh.Triangles[i + 1]].Position, mesh.Vertices[mesh.Triangles[i + 2]].Position);
                }
            }
        }

        /// <summary>Makes the mesh and shows it.</summary>
        /// <param name="parent">Folder of the zone, at the origin of the world.</param>
        /// <returns>The object with the mesh.</returns>
        public MeshRenderer Build(Transform parent)
        {
            Band();
            Legs();
            foreach (Stand fan in _plan.Fans)
            {
                Fan(fan);
            }

            foreach (Stand lamp in _plan.Lamps)
            {
                Lamp(lamp);
            }

            foreach (Stand hut in _plan.Huts)
            {
                Hut(hut);
            }

            Mesh mesh = SceneryBatches.Refill(Batch, made =>
            {
                made.indexFormat = IndexFormat.UInt16;
                made.SetVertices(_at);
                made.SetColors(_colours);
                made.SetTriangles(_corners, 0, true);
            });
            MeshRenderer shown = WindMeshes.Show("Shadow on the slope", parent, mesh, MaterialBuilder.MarkFlat);
            shown.receiveShadows = false;
            return shown;
        }

        // The two edges of the deck are not the same height for the sun: the far one shows above the near one.
        private void Band()
        {
            float low = Seen(new Vector3(_plan.Half, -Skirt, 0f)).y;
            for (float m = 0f; m < _plan.Data.length - 0.01f; m += Step)
            {
                float to = Mathf.Min(m + Step, _plan.Data.length);
                float high = Top(0.5f * (m + to));
                for (int i = 0; i < BandRows; i++)
                {
                    float from01 = i / (float)BandRows;
                    float to01 = (i + 1f) / BandRows;
                    Quad(new Vector2(m, Mathf.Lerp(low, high, from01)), new Vector2(m, Mathf.Lerp(low, high, to01)),
                        new Vector2(to, Mathf.Lerp(low, high, to01)), new Vector2(to, Mathf.Lerp(low, high, from01)), 1f, 1f);
                }
            }
        }

        private void Legs()
        {
            float low = Seen(new Vector3(_plan.Half, -Skirt, 0f)).y;
            foreach (Stand mast in _plan.Pylons)
            {
                float m = Along(mast.At);
                for (float down = 0f; down < LegLength; down += LegStep)
                {
                    Quad(new Vector2(m - LegHalf, low - down - LegStep), new Vector2(m - LegHalf, low - down), new Vector2(m + LegHalf, low - down),
                        new Vector2(m + LegHalf, low - down - LegStep), 1f - ((down + LegStep) / LegLength), 1f - (down / LegLength));
                }
            }
        }

        // The ring, the blades as a lighter disc, for they turn, and the mast up to the ring. What lies behind the deck is part of its band.
        private void Fan(Stand fan)
        {
            const float Outer = AlleyPlan.Ring + (0.5f * AlleyPlan.Tube), Inner = AlleyPlan.Ring - (0.5f * AlleyPlan.Tube);
            var rim = new Vector2[RingSides + 1];
            var hole = new Vector2[RingSides + 1];
            for (int i = 0; i <= RingSides; i++)
            {
                float turn = 2f * Mathf.PI * i / RingSides;
                var way = new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0f);
                rim[i] = Clear(SeenIn(fan, AlleyPlan.Hub + (Outer * way)));
                hole[i] = Clear(SeenIn(fan, AlleyPlan.Hub + (Inner * way)));
            }

            Vector2 hub = Clear(SeenIn(fan, AlleyPlan.Hub));
            for (int i = 0; i < RingSides; i++)
            {
                Quad(hole[i], rim[i], rim[i + 1], hole[i + 1], 1f, 1f);
                Triangle(hub, hole[i], hole[i + 1], BladeShare);
            }

            Upright(SeenIn(fan, Vector3.zero).x, MastHalf, rim.Min(point => point.y));
        }

        private void Lamp(Stand lamp)
        {
            Vector2 face = SeenIn(lamp, MeshSheet.LampFace);
            Upright(SeenIn(lamp, Vector3.zero).x, PostHalf, face.y - LampRadius);
            for (int i = 0; i < LampSides; i++)
            {
                Triangle(Clear(face), Clear(face + On(i, LampSides, LampRadius)), Clear(face + On(i + 1, LampSides, LampRadius)), 1f);
            }
        }

        private void Hut(Stand hut)
        {
            Vector2 foot = SeenIn(hut, Vector3.zero);
            for (int i = 0; i < HutSides; i++)
            {
                float from = Mathf.Lerp(-1f, 1f, i / (float)HutSides);
                float to = Mathf.Lerp(-1f, 1f, (i + 1f) / HutSides);
                Quad(Clear(foot + new Vector2(from * HutHalf, 0f)), Clear(foot + new Vector2(from * HutHalf, Dome(from))),
                    Clear(foot + new Vector2(to * HutHalf, Dome(to))), Clear(foot + new Vector2(to * HutHalf, 0f)), 1f, 1f);
            }

            float Dome(float across)
            {
                return HutHeight * Mathf.Pow(1f - (across * across), 0.3f);
            }
        }

        private static Vector2 On(int number, int sides, float radius)
        {
            float turn = 2f * Mathf.PI * number / sides;
            return radius * new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
        }

        private void Upright(float m, float half, float to)
        {
            float from = Top(m);
            if (to > from)
            {
                Quad(new Vector2(m - half, from), new Vector2(m - half, to), new Vector2(m + half, to), new Vector2(m + half, from), 1f, 1f);
            }
        }

        // Upper edge of the band at a place: the far edge of the deck with or without its low wall.
        private float Top(float m)
        {
            Vector2 edge = Seen(new Vector3(-_plan.Half, 0f, 0f));
            bool wall = _plan.Closed.Any(run => m - edge.x >= run.From && m - edge.x <= run.To);
            return edge.y + (wall ? WallHeight : 0f);
        }

        // Nothing is drawn twice: a shape begins where the band ends.
        private Vector2 Clear(Vector2 at)
        {
            return new Vector2(at.x, Mathf.Max(at.y, Top(at.x)));
        }

        private float Along(Vector3 world)
        {
            return world.z - _start.z;
        }

        private Vector2 SeenIn(Stand thing, Vector3 at)
        {
            Vector3 world = thing.Place.MultiplyPoint3x4(at) - _start;
            return Seen(world);
        }

        // The place on the upright plane over the middle of the road at which the sun sees a point: metres along the zone and above the road.
        private Vector2 Seen(Vector3 fromStart)
        {
            Vector3 there = fromStart - (fromStart.x / _sun.x * _sun);
            return new Vector2(there.z, there.y);
        }

        // lowShare and highShare: opacity at the first and last corner, and at the two between them.
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float lowShare, float highShare)
        {
            Face((a, lowShare), (b, highShare), (c, highShare));
            Face((a, lowShare), (c, highShare), (d, lowShare));
        }

        private void Triangle(Vector2 a, Vector2 b, Vector2 c, float share)
        {
            Face((a, share), (b, share), (c, share));
        }

        private void Face((Vector2 At, float Share) a, (Vector2 At, float Share) b, (Vector2 At, float Share) c)
        {
            if (!Land(a.At, out Vector3 first) || !Land(b.At, out Vector3 second) || !Land(c.At, out Vector3 third))
            {
                return;
            }

            // A shape that hides behind the band has no size there.
            Vector3 up = Vector3.Cross(second - first, third - first);
            if (up.sqrMagnitude < 1e-5f)
            {
                return;
            }

            Corner(first, a.Share);
            Corner(up.y > 0f ? second : third, up.y > 0f ? b.Share : c.Share);
            Corner(up.y > 0f ? third : second, up.y > 0f ? c.Share : b.Share);
        }

        private void Corner(Vector3 at, float share)
        {
            Color32 colour = Shade;
            colour.a = (byte)Mathf.RoundToInt(Shade.a * Mathf.Clamp01(share));
            if (!_made.TryGetValue((at, colour.a), out int number))
            {
                number = _at.Count;
                _made.Add((at, colour.a), number);
                _at.Add(at);
                _colours.Add(colour);
            }

            _corners.Add(number);
        }

        private void Keep(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > -_plan.Half)
            {
                return;
            }

            int from = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Bin);
            int to = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Bin);
            for (int bin = from; bin <= to; bin++)
            {
                if (!_snow.TryGetValue(bin, out List<Vector3[]> there))
                {
                    _snow.Add(bin, there = new List<Vector3[]>());
                }

                there.Add(new[] { a, b, c });
            }
        }

        // The first snow behind a place on the plane, seen from the sun.
        private bool Land(Vector2 seen, out Vector3 at)
        {
            Vector3 from = _start + new Vector3(0f, seen.y, seen.x);
            Vector3 way = -_sun;
            float least = Farthest;
            Vector3 normal = Vector3.up;
            int first = Mathf.FloorToInt(Mathf.Min(from.z, from.z + (Farthest * way.z)) / Bin);
            int last = Mathf.FloorToInt(Mathf.Max(from.z, from.z + (Farthest * way.z)) / Bin);
            for (int bin = first; bin <= last; bin++)
            {
                if (!_snow.TryGetValue(bin, out List<Vector3[]> there))
                {
                    continue;
                }

                foreach (Vector3[] face in there)
                {
                    if (Hits(from, way, face, out float distance) && distance > _plan.Half && distance < least)
                    {
                        least = distance;
                        normal = Vector3.Cross(face[1] - face[0], face[2] - face[0]).normalized;
                    }
                }
            }

            at = from + (least * way) + (Above * normal);
            return least < Farthest;
        }

        private static bool Hits(Vector3 from, Vector3 way, Vector3[] face, out float distance)
        {
            distance = 0f;
            Vector3 one = face[1] - face[0];
            Vector3 two = face[2] - face[0];
            Vector3 across = Vector3.Cross(way, two);
            float size = Vector3.Dot(one, across);
            if (Math.Abs(size) < 1e-7f)
            {
                return false;
            }

            Vector3 corner = from - face[0];
            float u = Vector3.Dot(corner, across) / size;
            Vector3 beside = Vector3.Cross(corner, one);
            float v = Vector3.Dot(way, beside) / size;
            distance = Vector3.Dot(two, beside) / size;
            const float Edge = 1e-4f;
            return u >= -Edge && v >= -Edge && u + v <= 1f + Edge;
        }
    }
}
