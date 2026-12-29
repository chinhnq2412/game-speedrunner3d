using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Turns the cap templates into the meshes of the key floor, in the order that DevTools/formats.md section 3 lays down:
    /// stretch, bend, legend coordinates, tilt and lift, place. A chunk is built flat in its own space (x right, y up, z along
    /// the road from its start); the ramp comes from the turn of the chunk's transform. Plain numbers, no engine calls.
    /// </summary>
    public sealed class KeyMeshBuilder
    {
        /// <summary>Added to the part of a vertex: middle detail (no letters, far blocks only), and the flat strip.</summary>
        public const int FarPart = 8, StripPart = 16;

        private const string Cap = "cap", Bar = "bar", GoBar = "gobar", Bank = "bank", FarCap = "cap-far", FarBank = "bank-far", Seam = "seam";
        private const int SeamSnow = 4, Ink = 5, Shoulder = 1, Top = 2, Dish = 3;
        private const int BankSides = 8;
        private const float EdgeRange = 2.55f;
        private const float ShoulderWidth = 0.14f;
        private const float ShoulderDrop = 0.07f;

        // Farthest point of a key from its middle along the road that its vertices can name, metres; SRKeyCap.shader knows it too.
        private const float TipRange = 1.27f;

        // The same across the road for the flat seams, whose normal names it: half a wide key and its seam.
        private const float SideRange = 1.62f;
        private const float DegreesToRadians = (float)(Math.PI / 180.0);

        // Snow at the edge of a cap: here it lies up to so many metres over the shoulder, there it has sunk and the dark side shows.
        private const float CreepScale = 0.5f;
        private const float CreepMost = 0.10f;
        private const float GapMost = 0.075f;
        private const float InnerLeast = 0.02f;
        private const float InnerTuck = 0.01f;

        // The ring of snow: steps in a metre close by and farther away, and how far neighbours overlap so that no pixel shows through.
        private const int SeamFine = 4, SeamPlain = 2;
        private const float SeamOverlap = 0.004f;

        // On a winding road: no point of the ring lies closer than this to the bare end of a row; the crest wanders up to 4.5 cm.
        private const float EdgeFree = 0.06f;
        private const float SeamMiddle = 0.42f;
        private const float StripHeight = -0.02f;
        private const float LeastFace = 1e-6f;

        // The frames of the hatches between belts lie flat on the keys: no snow stands up through them. Half a frame with a hand's breadth
        // around it, metres across from the middle of the road to the hatch as in CrewDirector.HatchU, and the height of the snow there.
        private const float HatchHalf = 0.95f, HatchU = 4.9f, BelowPlates = -0.02f;

        private static readonly ushort SeamPart = Pack.Half(SeamSnow), FlatSeamPart = Pack.Half(FarPart + SeamSnow);
        private static readonly KeySides[] Sides = { KeySides.Far, KeySides.Right, KeySides.Near, KeySides.Left };

        private readonly List<SeamPoint> _ring = new List<SeamPoint>();
        private readonly List<int> _faces = new List<int>();
        private readonly List<float> _across = new List<float>();
        private readonly Dictionary<string, KeycapTemplate> _templates = new Dictionary<string, KeycapTemplate>();
        private readonly PaletteData _palette;
        private readonly float _corner;
        private readonly float _seamOut;
        private readonly Color32 _cream;
        private readonly Color32 _amber;
        private readonly Color32 _aqua;
        private readonly Color32 _snow;
        private readonly KeyTray _tray;

        /// <summary>Creates a builder.</summary>
        /// <param name="caps">Checked cap shapes.</param>
        /// <param name="palette">Checked colours.</param>
        public KeyMeshBuilder(KeycapsData caps, PaletteData palette)
        {
            if (caps == null)
            {
                throw new ArgumentNullException(nameof(caps));
            }

            _palette = palette ?? throw new ArgumentNullException(nameof(palette));
            foreach (KeycapTemplate template in caps.templates)
            {
                _templates[template.id] = template;
            }

            _corner = caps.cornerRadius;
            KeycapTemplate seam = _templates[Seam];
            _seamOut = float.MinValue;
            for (int i = 0; i < seam.offX.Length; i++)
            {
                // Away from the cap is positive: only the outer points stand out.
                _seamOut = Math.Max(_seamOut, seam.offX[i] * seam.signX[i]);
            }

            _cream = palette.Colour("cream");
            _amber = palette.Colour("amber");
            _aqua = palette.Colour("aqua");
            _snow = palette.Colour("snow");
            _tray = new KeyTray(palette);
        }

        /// <summary>Where a key stands inside its area.</summary>
        public readonly struct Place
        {
            /// <summary>File of the area, and its keys.</summary>
            public readonly AreaData Area;

            /// <summary>Key file of the area.</summary>
            public readonly KeyData Keys;

            /// <summary>Entry in the key file, and place in the state texture.</summary>
            public readonly int Index, Slot;

            /// <summary>Its look at rest.</summary>
            public readonly KeyLook Look;

            /// <summary>The belts of the area, or null where nothing travels.</summary>
            public readonly KeyBelts Belts;

            /// <summary>Names a key.</summary>
            /// <param name="area">File of the area.</param>
            /// <param name="keys">Key file of the area.</param>
            /// <param name="index">Entry in the key file.</param>
            /// <param name="slot">Place in the state texture of the group.</param>
            /// <param name="look">Its look at rest.</param>
            /// <param name="belts">The belts of the area, or null.</param>
            public Place(AreaData area, KeyData keys, int index, int slot, in KeyLook look, KeyBelts belts)
            {
                Belts = belts;
                Area = area;
                Keys = keys;
                Index = index;
                Slot = slot;
                Look = look;
            }

            /// <summary>Gives the point whose snow lies at a point of this key: on a belt all rows have that of the first one.</summary>
            /// <param name="m">Metres along the road.</param>
            /// <returns>Metres along the road.</returns>
            internal float Along(float m)
            {
                return Belts == null ? m : Belts.Along(Index, m);
            }
        }

        /// <summary>Adds one cap.</summary>
        /// <param name="into">Mesh of the chunk.</param>
        /// <param name="key">The key.</param>
        /// <param name="plain">True for the middle detail: few corners, no skirt, no dish.</param>
        /// <param name="originM">Place along the road where the space of the chunk starts.</param>
        /// <returns>Triangles added.</returns>
        public int AddCap(MeshLists<KeyVertex> into, in Place key, bool plain, float originM)
        {
            int before = into.TriangleCount;
            KeycapTemplate shape = Shape(key.Keys.kind[key.Index], plain);
            Paint paint = PaintOf(key);
            int first = into.Vertices.Count;
            for (int i = 0; i < shape.part.Length; i++)
            {
                into.Vertices.Add(CapVertex(shape, i, key, paint, plain, originM));
            }

            AddTriangles(into, shape, first);
            return into.TriangleCount - before;
        }

        /// <summary>
        /// Adds the ring of snow around a cap. It does not move with the key; the Bank key has none. The ring is finer than the
        /// "seam" template: it follows the round corners of the cap and lies unevenly over its shoulder. Its outer points lie a
        /// quarter of a metre apart, counted from where the borders of all staggered rows meet, so the piled snow has the same height
        /// on both sides of a seam and shows no crack. Farther away half as many points and no middle line are enough.
        /// </summary>
        /// <param name="into">Mesh of the chunk.</param>
        /// <param name="key">The key.</param>
        /// <param name="originM">Place along the road where the space of the chunk starts.</param>
        /// <param name="fine">True close to the runner.</param>
        /// <returns>Triangles added.</returns>
        public int AddSeam(MeshLists<KeyVertex> into, in Place key, float originM, bool fine)
        {
            int k = key.Index;
            if (key.Keys.kind[k] == KeyKind.Bank)
            {
                return 0;
            }

            int before = into.TriangleCount;
            KeySides bare = KeyEdges.Of(key.Area, key.Keys, k);
            Color32 shade = Hex.Parse(GroupOf(key).snowShade);
            int pointsAcross = fine ? 3 : 2;
            int perMetre = fine ? SeamFine : SeamPlain;
            RowBorder far = RowBorder.Of(key.Area, key.Keys.m[k], true, 1f / perMetre);
            RowBorder near = RowBorder.Of(key.Area, key.Keys.m[k], false, 1f / perMetre);
            _ring.Clear();
            _faces.Clear();

            // Clockwise: far side to the right, right side towards the start, near side to the left, left side back.
            for (int side = 0; side < 4; side++)
            {
                bool across = side % 2 == 0;

                // The right side ends at the near border; the left side stops before the far one.
                RowBorder border = side == 0 ? far : near;
                if (across && border.IsShifted)
                {
                    AddShiftedSide(key, bare, shade, side, fine, border);
                    continue;
                }

                int steps = StepsOf(key.Keys, k, across) * perMetre;
                for (int i = side == 0 ? 0 : 1; i <= steps - (side == 3 ? 1 : 0); i++)
                {
                    AddSeamPoints(key, bare, shade, side, i / (float)steps, fine, border);
                }
            }

            int around = _ring.Count / pointsAcross;
            for (int i = 0; i < around; i++)
            {
                int next = (i + 1) % around;
                for (int c = 0; c < pointsAcross - 1; c++)
                {
                    int a = (i * pointsAcross) + c;
                    int b = (next * pointsAcross) + c;
                    AddFace(a, a + 1, b + 1);
                    AddFace(a, b + 1, b);
                }
            }

            int first = into.Vertices.Count;
            foreach (SeamPoint p in _ring)
            {
                Vector3 normal = p.Fixed ? p.Normal : p.Normal.normalized;
                Vector3 at = p.At - new Vector3(0f, 0f, originM);
                into.Vertices.Add(Vertex(at, normal, p.Colour, p.LatticeX, p.LatticeZ, key.Slot, SeamSnow));
            }

            foreach (int corner in _faces)
            {
                into.Triangles.Add(first + corner);
            }

            return into.TriangleCount - before;
        }

        /// <summary>
        /// Adds the snow around a cap of the middle detail: one flat piece below it that ends where the piece of its neighbour starts.
        /// It carries the colour of the far strip as well, because far away the seams fade into it instead of flickering.
        /// </summary>
        /// <param name="into">Mesh of the chunk.</param>
        /// <param name="key">The key.</param>
        /// <param name="originM">Place along the road where the space of the chunk starts.</param>
        /// <returns>Triangles added.</returns>
        public int AddFlatSeam(MeshLists<KeyVertex> into, in Place key, float originM)
        {
            KeyData keys = key.Keys;
            int k = key.Index;
            if (keys.kind[k] == KeyKind.Bank)
            {
                return 0;
            }

            PaletteGroup group = GroupOf(key);
            Color32 far = Hex.Parse(group.farStrip);
            Color32 colour = Hex.Mix(Hex.Parse(group.snowShade), _snow, 0.62f);
            colour.a = far.b;
            int first = into.Vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = SeamCorner(key, i);
                at.z -= originM;
                at.y = SnowShape.SeamLine;
                into.Vertices.Add(Vertex(at, Vector3.up, colour, far.r / 255f, far.g / 255f, key.Slot, FarPart + SeamSnow));
            }

            into.Triangle(first, first + 1, first + 2);
            into.Triangle(first, first + 2, first + 3);
            return 2;
        }

        /// <summary>
        /// Adds what carries a key where the road falls away, and gives all points of the key from a place in the mesh the way to its middle:
        /// along the road in the normal, across it in the legend coordinates, which only the cap uses otherwise. A flat seam has a colour there
        /// and its way in the normal, which always looks up.
        /// </summary>
        /// <param name="into">Mesh of the chunk.</param>
        /// <param name="key">A key of a section that fades. Its cap and its snow are in the mesh already.</param>
        /// <param name="first">Number of the first vertex of its cap.</param>
        /// <param name="plain">True for the middle detail.</param>
        /// <param name="originM">Place along the road where the space of the chunk starts.</param>
        public void AddTray(MeshLists<KeyVertex> into, in Place key, int first, bool plain, float originM)
        {
            int tray = into.Vertices.Count;
            _tray.Add(into, key, _seamOut, plain, originM);
            float middle = key.Keys.m[key.Index] - originM;
            for (int i = first; i < into.Vertices.Count; i++)
            {
                KeyVertex vertex = into.Vertices[i];
                float across = vertex.Position.x + key.Keys.u[key.Index];
                vertex.NormalW = Pack.Normal((vertex.Position.z - middle) / TipRange);
                if (vertex.Part == FlatSeamPart)
                {
                    vertex.NormalX = Pack.Normal(across / SideRange);
                }
                else if (vertex.Part == SeamPart || i >= tray)
                {
                    vertex.LocalX = Pack.Half(across);
                }

                into.Vertices[i] = vertex;
            }
        }

        /// <summary>Adds the flat stand-in of a cap and its seams for the far strip, two triangles in world space.</summary>
        /// <param name="into">Mesh of the strip.</param>
        /// <param name="key">The key.</param>
        /// <param name="space">Where the areas lie.</param>
        /// <param name="area">Area of the key.</param>
        public void AddStrip(MeshLists<KeyVertex> into, in Place key, AreaSpace space, AreaId area)
        {
            KeyData keys = key.Keys;
            int k = key.Index;
            bool round = keys.kind[k] == KeyKind.Bank;
            Paint paint = PaintOf(key);
            Color32 colour = round || paint.Look.Paint == CapPaint.TakeOff ? paint.Top : Hex.Parse(GroupOf(key).farStrip);
            colour.a = 0;
            int first = into.Vertices.Count;
            int corners = round ? BankSides : 4;
            for (int i = 0; i < corners; i++)
            {
                double turn = Math.PI * 2.0 * (i + 0.5) / corners;
                Vector3 flat = round
                    ? new Vector3(((float)Math.Sin(turn) * keys.halfU[k]) - keys.u[k], 0f, ((float)Math.Cos(turn) * keys.halfM[k]) + keys.m[k])
                    : SeamCorner(key, i);
                space.ToWorld(area, flat.z, -flat.x, out float x, out float y, out float z);
                into.Vertices.Add(Vertex(new Vector3(x, y + StripHeight, z), Vector3.up, colour, 0f, 0f, key.Slot, StripPart + Top));
            }

            for (int i = 2; i < corners; i++)
            {
                into.Triangle(first, first + i - 1, first + i);
            }
        }

        private static void AddTriangles(MeshLists<KeyVertex> into, KeycapTemplate shape, int first)
        {
            foreach (int corner in shape.triangles)
            {
                into.Triangles.Add(first + corner);
            }
        }

        internal static KeyVertex Vertex(Vector3 at, Vector3 normal, Color32 colour, float localX, float localZ, int slot, int part)
        {
            return new KeyVertex
            {
                Position = at,
                NormalX = Pack.Normal(normal.x),
                NormalY = Pack.Normal(normal.y),
                NormalZ = Pack.Normal(normal.z),
                Colour = colour,
                LocalX = Pack.Half(localX),
                LocalZ = Pack.Half(localZ),
                Slot = Pack.Half(slot),
                Part = Pack.Half(part)
            };
        }

        // Steps 2 of the format: roll the cap along its circle, then turn it so that its far side looks away from the centre.
        private static void Bend(in Place key, ref Vector3 at, ref Vector3 normal)
        {
            float bend = key.Keys.bend[key.Index];
            if (bend <= 0f)
            {
                return;
            }

            float[] centre = key.Area.deck.centre;
            double outward = Math.Atan2(-key.Keys.u[key.Index] - centre[0], key.Keys.m[key.Index] - centre[1]);
            double a = at.x / bend;
            double z = bend + at.z;
            at = Turned(new Vector3((float)(z * Math.Sin(a)), at.y, (float)((z * Math.Cos(a)) - bend)), outward);
            normal = Turned(normal, a + outward);
        }

        // Clockwise as seen from above.
        private static Vector3 Turned(Vector3 v, double angle)
        {
            float sin = (float)Math.Sin(angle);
            float cos = (float)Math.Cos(angle);
            return new Vector3((v.x * cos) + (v.z * sin), v.y, (v.z * cos) - (v.x * sin));
        }

        private KeycapTemplate Shape(int kind, bool plain)
        {
            string id = plain ? (kind == KeyKind.Bank ? FarBank : FarCap)
                : kind == KeyKind.Bank ? Bank
                : kind == KeyKind.GoBar ? GoBar
                : kind == KeyKind.Bar ? Bar
                : Cap;
            return _templates[id];
        }

        // Colours of the area, or of the part of a zone in which the key lies.
        private PaletteGroup GroupOf(in Place key)
        {
            return _palette.Group(AreaParts.PaletteAt(key.Area, key.Keys.m[key.Index]));
        }

        private Paint PaintOf(in Place key)
        {
            PaletteGroup group = GroupOf(key);
            KeyLook look = key.Look;
            bool amberTop = look.Paint == CapPaint.Bank || look.Paint == CapPaint.TakeOff;
            return new Paint
            {
                Look = look,
                Skirt = _palette.Colour("skirt"),
                Shoulder = amberTop ? _cream : look.Paint == CapPaint.GoBar ? _aqua : Hex.Parse(group.shoulder),
                Top = amberTop ? _amber : Hex.Parse(group.top),
                Dish = amberTop ? _amber : Hex.Parse(group.dish),
                Ink = _palette.Colour("ink")
            };
        }

        private KeyVertex CapVertex(KeycapTemplate shape, int i, in Place key, in Paint paint, bool plain, float originM)
        {
            KeyData keys = key.Keys;
            int k = key.Index;
            var at = new Vector3((shape.signX[i] * keys.halfU[k]) + shape.offX[i], shape.offY[i], (shape.signZ[i] * keys.halfM[k]) + shape.offZ[i]);
            var normal = new Vector3(shape.normalX[i], shape.normalY[i], shape.normalZ[i]);
            Color32 colour = paint.Of(shape.tint[i], _cream, shape.signZ[i] > 0f);
            colour.a = (byte)Math.Round(Math.Min(1f, EdgeDistance(at, keys, k) / EdgeRange) * 255f);
            Bend(key, ref at, ref normal);
            Vector3 legend = Turned(at, keys.turn[k] * DegreesToRadians);
            int like = key.Belts?.LikeOf(k) ?? k;
            float tiltM = keys.tiltM[like] * DegreesToRadians;
            float tiltU = keys.tiltU[like] * DegreesToRadians;
            at.y += keys.lift[like] + (at.z * tiltM) - (at.x * tiltU);
            normal = new Vector3(normal.x + (normal.y * tiltU), normal.y, normal.z - (normal.y * tiltM));
            at += new Vector3(-keys.u[k], 0f, keys.m[k] - originM);
            return Vertex(at, normal, colour, legend.x, legend.z, key.Slot, shape.part[i] + (plain ? FarPart : 0));
        }

        // The far or the near side of a cap whose neighbours there stand shifted.
        private void AddShiftedSide(in Place key, KeySides bare, Color32 shade, int side, bool fine, in RowBorder border)
        {
            float way = side == 0 ? 1f : -1f;
            float half = key.Keys.halfU[key.Index];
            float left = -half - ((bare & KeySides.Left) != 0 ? 0f : _seamOut) - key.Keys.u[key.Index];
            float right = half + ((bare & KeySides.Right) != 0 ? 0f : _seamOut) - key.Keys.u[key.Index];
            float from = side == 0 ? left : right;
            float first = left + ((bare & KeySides.Left) != 0 ? EdgeFree : 0f);
            float last = right - ((bare & KeySides.Right) != 0 ? EdgeFree : 0f);
            _across.Clear();
            border.AddPoints(side == 0 ? first : last, side == 0 ? last : first, _across);
            if (side == 0)
            {
                AddSeamPoints(key, bare, shade, side, 0f, fine, border);
            }

            foreach (float x in _across)
            {
                AddSeamPoints(key, bare, shade, side, (x - from) * way / (right - left), fine, border);
            }

            AddSeamPoints(key, bare, shade, side, 1f, fine, border);
        }

        // Rows meet at whole metres. The loop and the rim of the hall meet on 192 points around the circle.
        private static int StepsOf(KeyData keys, int k, bool across)
        {
            if (keys.bend[k] > 0f)
            {
                return !across ? 2 : keys.kind[k] == KeyKind.Rim ? 4 : keys.kind[k] == KeyKind.Loop ? 3 : 2;
            }

            return Math.Max(1, (int)Math.Round(2f * (across ? keys.halfU[k] : keys.halfM[k])));
        }

        // The points across the snow at one place of the ring, from the cap to the middle of the seam. share: 0 to 1 along a side,
        // clockwise. At the edge of a deck there is no seam: the ring ends at the outline of the cap. border: the one on which the side lies
        // or ends.
        private void AddSeamPoints(in Place key, KeySides bare, Color32 shade, int side, float share, bool fine, in RowBorder border)
        {
            bool across = side % 2 == 0;
            int k = key.Index;
            float half = across ? key.Keys.halfU[k] : key.Keys.halfM[k];
            float deep = across ? key.Keys.halfM[k] : key.Keys.halfU[k];
            float outBefore = (bare & Sides[(side + 3) % 4]) != 0 ? 0f : _seamOut;
            float outAfter = (bare & Sides[(side + 1) % 4]) != 0 ? 0f : _seamOut;
            float outHere = (bare & Sides[side]) != 0 ? 0f : _seamOut;
            float t = SnowShape.Lerp(-half - outBefore, half + outAfter, share);

            // The nearest point of the cap: straight along the side, and round the corner towards both ends.
            float straight = half - _corner;
            float beyond = Math.Abs(t) - straight;
            double turn = beyond <= 0f ? 0.0 : Math.PI * 0.25 * Math.Min(1f, beyond / (_corner + (t < 0f ? outBefore : outAfter)));
            float turned = t < 0f ? -(float)Math.Sin(turn) : (float)Math.Sin(turn);
            var away = new Vector2(turned, (float)Math.Cos(turn));
            var cap = new Vector2(Math.Max(-straight, Math.Min(straight, t)), deep - _corner) + (away * _corner);
            var middle = new Vector2(t, deep + outHere);

            bool open = outHere <= 0f || (share <= 0f && outBefore <= 0f) || (share >= 1f && outAfter <= 0f);
            Vector3 foot = OnRoad(key, side, cap);
            float noise = SnowShape.Layers(foot.x / CreepScale, key.Along(foot.z) / CreepScale, 23);
            float creep = CreepMost * SnowShape.Step(0.46f, 0.74f, noise);
            float gap = GapMost * SnowShape.Step(0.40f, 0.27f, noise);
            float inside = InnerLeast + creep;
            float edge = SnowShape.SeamLine - gap + (creep * ShoulderDrop / ShoulderWidth);

            // On the shoulder: just below its surface, so the line where snow and cap meet runs as the snow does.
            Vector3 inner = OnRoad(key, side, cap - (away * inside));
            inner.y = -ShoulderDrop + (inside * ShoulderDrop / ShoulderWidth) - InnerTuck - gap;
            AddSeamPoint(inner, Vector3.zero, false, Hex.Mix(shade, _snow, 0.55f + (creep * 3.5f) - (gap * 5f)), 255, inner);

            // The middle of a seam is the same place for both neighbours, and so are its height, its light and its way.
            Vector3 lattice = OnRoad(key, side, middle);
            bool shifted = border.IsShifted && (across || share >= 1f);
            float along = key.Along(lattice.z);
            Vector3 crest = shifted ? border.Crest(lattice.x, lattice.z) : SnowShape.Wander(lattice.x, along);
            if (shifted && open && (across ? outHere : outAfter) > 0f && border.GoesOnAt(lattice.x))
            {
                // The next row goes on beside the end of this one, so the snow does not run down to an edge here. The corner has no seam
                // beside it and may only move away from the cap, or the snow would fold over.
                open = false;
                crest.x = lattice.x > -key.Keys.u[k] ? Math.Max(0f, crest.x) : Math.Min(0f, crest.x);
                crest.z = side == 0 ? Math.Max(0f, crest.z) : Math.Min(0f, crest.z);
            }

            float most = UnderHatch(key.Area, lattice) ? BelowPlates : float.MaxValue;
            float ridge = Math.Min(most, open ? SnowShape.SeamLine : shifted ? crest.y : SnowShape.Ridge(lattice.x, along));
            Vector3 outer = open ? lattice : OnRoad(key, side, middle + new Vector2(0f, SeamOverlap)) + crest;
            outer.y = ridge;

            if (fine)
            {
                Vector3 between = OnRoad(key, side, cap + ((middle - cap) * SeamMiddle));
                between.y = Math.Min(most, SnowShape.Lerp(edge, ridge, 0.62f) + (open ? 0f : SnowShape.Crumble(between.x, key.Along(between.z))));
                AddSeamPoint(between, Vector3.zero, false, Hex.Mix(shade, _snow, 0.66f + ((between.y - SnowShape.SeamLine) * 3f)), 128, between);
            }

            AddSeamPoint(outer, open ? Vector3.up : SnowShape.RidgeNormal(lattice.x, along), true, Hex.Mix(shade, _snow, 0.62f + ((ridge - SnowShape.SeamLine) * 3f)), 0, lattice);
        }

        private static bool UnderHatch(AreaData area, Vector3 at)
        {
            float[] hatches = area.belts?.blocks == null ? null : area.crew?.entryM;
            for (int i = 0; hatches != null && i < hatches.Length; i++)
            {
                if (Math.Abs(at.z - hatches[i]) < HatchHalf && Math.Abs(Math.Abs(at.x) - HatchU) < HatchHalf)
                {
                    return true;
                }
            }

            return false;
        }

        private void AddSeamPoint(Vector3 at, Vector3 normal, bool hasNormal, Color32 colour, byte near, Vector3 lattice)
        {
            colour.a = near;
            _ring.Add(new SeamPoint { At = at, Normal = normal, Fixed = hasNormal, Colour = colour, LatticeX = lattice.x, LatticeZ = lattice.z });
        }

        // A face without an area, where the ring has no width, is left out.
        private void AddFace(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(_ring[b].At - _ring[a].At, _ring[c].At - _ring[a].At);
            if (face.magnitude < LeastFace)
            {
                return;
            }

            _faces.Add(a);
            _faces.Add(b);
            _faces.Add(c);
            foreach (int corner in new[] { a, b, c })
            {
                SeamPoint p = _ring[corner];
                p.Normal += p.Fixed ? Vector3.zero : face;
                _ring[corner] = p;
            }
        }

        // Corner of the rectangle that a cap covers with its share of the seams, clockwise from the far right one.
        private Vector3 SeamCorner(in Place key, int corner)
        {
            int k = key.Index;
            KeySides bare = KeyEdges.Of(key.Area, key.Keys, k);
            bool right = corner < 2;
            bool far = corner == 0 || corner == 3;
            float outX = (bare & (right ? KeySides.Right : KeySides.Left)) != 0 ? 0f : _seamOut;
            float outZ = (bare & (far ? KeySides.Far : KeySides.Near)) != 0 ? 0f : _seamOut;
            var at = new Vector3((right ? 1f : -1f) * (key.Keys.halfU[k] + outX), 0f, (far ? 1f : -1f) * (key.Keys.halfM[k] + outZ));
            Vector3 unused = Vector3.up;
            Bend(key, ref at, ref unused);
            return new Vector3(at.x - key.Keys.u[k], 0f, at.z + key.Keys.m[k]);
        }

        // From the space of a side (x clockwise along it, y away from the middle of the key) to a point of the road, height 0.
        private static Vector3 OnRoad(in Place key, int side, Vector2 at)
        {
            Vector3 place = side == 0 ? new Vector3(at.x, 0f, at.y) : side == 1 ? new Vector3(at.y, 0f, -at.x) : side == 2 ? new Vector3(-at.x, 0f, -at.y) : new Vector3(-at.y, 0f, at.x);
            Vector3 unused = Vector3.up;
            Bend(key, ref place, ref unused);
            return new Vector3(place.x - key.Keys.u[key.Index], 0f, place.z + key.Keys.m[key.Index]);
        }

        // Distance to the rounded outline, inside positive.
        private float EdgeDistance(Vector3 at, KeyData keys, int k)
        {
            float corner = keys.kind[k] == KeyKind.Bank ? keys.halfM[k] : _corner;
            float x = Math.Abs(at.x) - keys.halfU[k] + corner;
            float z = Math.Abs(at.z) - keys.halfM[k] + corner;
            double outside = Math.Sqrt((Math.Max(0f, x) * Math.Max(0f, x)) + (Math.Max(0f, z) * Math.Max(0f, z)));
            return Math.Max(0f, corner - (float)outside - Math.Min(0f, Math.Max(x, z)));
        }

        // A point of a ring of snow while it is built. Lattice: where the unmoved point lies, the same for both neighbours.
        private struct SeamPoint
        {
            public Vector3 At, Normal;
            public Color32 Colour;
            public float LatticeX, LatticeZ;
            public bool Fixed;
        }

        private struct Paint
        {
            public KeyLook Look;
            public Color32 Skirt;
            public Color32 Shoulder;
            public Color32 Top;
            public Color32 Dish;
            public Color32 Ink;

            public readonly Color32 Of(int tint, Color32 cream, bool farSide)
            {
                switch (tint)
                {
                    case KeyMeshBuilder.Shoulder:
                        return Look.Paint == CapPaint.Lip && farSide ? cream : Shoulder;
                    case KeyMeshBuilder.Top:
                        return Top;
                    case KeyMeshBuilder.Dish:
                        return Dish;
                    case KeyMeshBuilder.Ink:
                        return Ink;
                    default:
                        return Skirt;
                }
            }
        }
    }
}
