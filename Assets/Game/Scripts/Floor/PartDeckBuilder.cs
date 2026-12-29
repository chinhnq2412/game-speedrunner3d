using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Builds the decks of the zones that are made of parts, one <see cref="PartSlab"/> after the other. Where two slabs meet they share the
    /// corners of both on the line between them, so that a winding road shows no crack, and what the next one leaves free gets a wall with a
    /// lip of snow, also around a hole. A slab in the snow has banks beside it; one that hangs in the air is thicker, closed below and drips.
    /// </summary>
    internal sealed class PartDeckBuilder
    {
        private const float PieceLength = 100f;
        private const float Whole = float.MaxValue;
        private const float SamePlace = 0.001f;

        private readonly AreaSpace _space;
        private readonly DeckFaces _faces;
        private readonly SnowPiles _piles;

        /// <summary>Creates a builder.</summary>
        /// <param name="space">Where the areas lie.</param>
        /// <param name="faces">Colours and faces of the decks.</param>
        /// <param name="piles">Snow on the rows without keys.</param>
        public PartDeckBuilder(AreaSpace space, DeckFaces faces, SnowPiles piles)
        {
            _space = space;
            _faces = faces;
            _piles = piles;
        }

        /// <summary>Cuts a zone into pieces of about 100 m that can leave the picture one by one.</summary>
        /// <param name="zone">File of a zone of parts.</param>
        /// <returns>Places on row borders, rising, from the start of the zone to its end.</returns>
        public static List<float> CutsOf(AreaData zone)
        {
            List<PartRow> rows = AreaParts.RowsOf(zone);
            int pieces = Math.Max(1, (int)Math.Round(rows.Count * AreaParts.RowDepth / PieceLength));
            var cuts = new List<float>();
            for (int i = 0; i < pieces; i++)
            {
                cuts.Add(rows[rows.Count * i / pieces].Near);
            }

            cuts.Add(rows[rows.Count - 1].Far);
            return cuts;
        }

        /// <summary>Adds one piece of a zone.</summary>
        /// <param name="mesh">The mesh, in world space.</param>
        /// <param name="area">A built zone of parts.</param>
        /// <param name="piece">Number of the piece, see <see cref="CutsOf"/>.</param>
        public void Build(MeshLists<SurfaceVertex> mesh, AreaId area, int piece)
        {
            AreaData zone = _space.Data(area);
            List<float> cuts = CutsOf(zone);
            List<PartSlab> slabs = PartSlab.Of(zone, cuts);
            for (int i = 0; i < slabs.Count; i++)
            {
                PartSlab slab = slabs[i];
                if (slab.Near < cuts[piece] || slab.Near >= cuts[piece + 1] || slab.Fades)
                {
                    continue;
                }

                // What falls away leaves a free end.
                PartSlab? before = i > 0 && !slabs[i - 1].Fades ? slabs[i - 1] : (PartSlab?)null;
                PartSlab? behind = i < slabs.Count - 1 && !slabs[i + 1].Fades ? slabs[i + 1] : (PartSlab?)null;
                Color32 shade = _faces.ShadeOf(AreaParts.PaletteOf(zone, slab.Row.Part));
                AddPlane(mesh, area, slab, before, behind, shade);
                AddLongSides(mesh, area, slab, shade);
                AddFreeEnd(mesh, area, slab, before, false, shade);
                AddFreeEnd(mesh, area, slab, behind, true, shade);
                if (slab.Hangs)
                {
                    AddSheet(mesh, area, LevelsOf(zone, slab, Whole), -slab.Left, -slab.Right, DeckFaces.SlabLow, _faces.Indigo, before, behind, true);
                }

                if (slab.Row.IsBlank && !HasRoller(zone, slab))
                {
                    AddPile(mesh, area, zone, slab, shade);
                }
            }

            AddBank(mesh, area, zone, cuts[piece], cuts[piece + 1], true);
            AddBank(mesh, area, zone, cuts[piece], cuts[piece + 1], false);
        }

        // ---------------------------------------------------------------- plane under the seams

        private void AddPlane(MeshLists<SurfaceVertex> mesh, AreaId area, in PartSlab slab, PartSlab? before, PartSlab? behind, Color32 shade)
        {
            AreaData zone = _space.Data(area);
            List<float> levels = LevelsOf(zone, slab, DeckMeshBuilder.PlaneStep);
            Color32 colour = HasRoller(zone, slab) ? _faces.Indigo : DeckFaces.Mixed(shade, _faces.Snow, 0.35f, true);
            for (int lane = 0; lane < slab.Lanes; lane++)
            {
                StripOf(slab, lane, out float x0, out float x1);
                AddSheet(mesh, area, levels, x0, x1, DeckMeshBuilder.PlaneHeight, colour, before, behind, false);
            }

            // The dark strip in a lane seam goes on under the snow at both ends, or one would look through the step between the two.
            const float Under = DeckMeshBuilder.SeamUnder;
            List<float> seam = new List<float>(levels);
            if (before != null)
            {
                seam.Insert(0, slab.Near - Under);
            }

            if (behind != null)
            {
                seam.Add(slab.Far + Under);
            }

            for (int lane = 1; lane < slab.Lanes; lane++)
            {
                StripOf(slab, lane - 1, out _, out float left);
                StripOf(slab, lane, out float right, out _);
                AddSheet(mesh, area, seam, left - Under, right + Under, DeckMeshBuilder.PlaneHeight - 0.02f, _faces.Indigo, null, null, false);
            }
        }

        // The slot before the belts of a block: a roller turns in it, so no snow lies there and its floor is dark.
        private static bool HasRoller(AreaData zone, in PartSlab slab)
        {
            float near = slab.Near - SamePlace;
            float far = slab.Far;
            return slab.Row.IsBlank && zone.belts?.blocks != null && Array.Exists(zone.belts.blocks, block => block.m >= near && block.m < far);
        }

        // World x of both sides of a lane, or of the whole slab where it has no lanes.
        private static void StripOf(in PartSlab slab, int lane, out float x0, out float x1)
        {
            int lanes = slab.Lanes;
            float width = (slab.Left - slab.Right) / lanes;
            float gap = slab.Row.Part.seam / 2f;
            x0 = -slab.Left + (lane * width) + (lane > 0 ? gap : 0f);
            x1 = -slab.Left + ((lane + 1) * width) - (lane < lanes - 1 ? gap : 0f);
        }

        // Places along a slab where a flat face ends: both ends, every fold of the road, and a line every so many metres.
        private static List<float> LevelsOf(AreaData zone, in PartSlab slab, float step)
        {
            var levels = new List<float> { slab.Near, slab.Far };
            for (float m = slab.Near + step; m < slab.Far; m += step)
            {
                levels.Add(m);
            }

            foreach (float fold in AreaSpace.Folds(zone))
            {
                if (fold > slab.Near && fold < slab.Far && !levels.Contains(fold))
                {
                    levels.Add(fold);
                }
            }

            levels.Sort();
            return levels;
        }

        // A level face, seen from above or from below. On its first and last line it takes over the corners of its neighbours: a corner that
        // lies on the edge of another triangle leaves a hair of sky between them.
        private void AddSheet(MeshLists<SurfaceVertex> mesh, AreaId area, List<float> levels, float x0, float x1, float height, Color32 colour, PartSlab? before,
            PartSlab? behind, bool below)
        {
            int last = 0;
            int lastCount = 0;
            for (int r = 0; r < levels.Count; r++)
            {
                PartSlab? beside = r == 0 ? before : r == levels.Count - 1 ? behind : null;
                List<float> line = LineOf(x0, x1, beside);
                int first = mesh.Vertices.Count;
                foreach (float x in line)
                {
                    // Lit as level road, like the keys: see SR/KeyCap.
                    mesh.Vertices.Add(DeckMeshBuilder.Vertex(_faces.World(area, x, levels[r], height), below ? Vector3.down : Vector3.up, colour));
                }

                if (r > 0)
                {
                    Join(mesh, last, lastCount, first, line.Count, below);
                }

                last = first;
                lastCount = line.Count;
            }
        }

        private static List<float> LineOf(float x0, float x1, PartSlab? beside)
        {
            var line = new List<float> { x0, x1 };
            for (int lane = 0; beside != null && lane < beside.Value.Lanes; lane++)
            {
                StripOf(beside.Value, lane, out float left, out float right);
                foreach (float x in new[] { left, right })
                {
                    if (x > x0 + SamePlace && x < x1 - SamePlace)
                    {
                        line.Add(x);
                    }
                }
            }

            line.Sort();
            return line;
        }

        // Fills the ground between two lines of points, from the left to the right.
        private static void Join(MeshLists<SurfaceVertex> mesh, int near, int nearCount, int far, int farCount, bool below)
        {
            int n = 0;
            int f = 0;
            while (n < nearCount - 1 || f < farCount - 1)
            {
                bool alongFar = f < farCount - 1 && (n == nearCount - 1 || f * (nearCount - 1) <= n * (farCount - 1));
                int corner = alongFar ? far + f + 1 : near + n + 1;
                if (below)
                {
                    mesh.Triangle(near + n, corner, far + f);
                }
                else
                {
                    mesh.Triangle(near + n, far + f, corner);
                }

                f += alongFar ? 1 : 0;
                n += alongFar ? 0 : 1;
            }
        }

        // ---------------------------------------------------------------- walls and lips

        private void AddLongSides(MeshLists<SurfaceVertex> mesh, AreaId area, in PartSlab slab, Color32 shade)
        {
            List<float> levels = LevelsOf(_space.Data(area), slab, Whole);
            for (int r = 0; r < levels.Count - 1; r++)
            {
                AddEdge(mesh, area, new Vector2(-slab.Left, levels[r]), new Vector2(-slab.Left, levels[r + 1]), Vector3.left, slab.Hangs, shade);
                AddEdge(mesh, area, new Vector2(-slab.Right, levels[r + 1]), new Vector2(-slab.Right, levels[r]), Vector3.right, slab.Hangs, shade);
            }
        }

        // The near or the far end of a slab, as far as the next slab does not go on from it.
        private void AddFreeEnd(MeshLists<SurfaceVertex> mesh, AreaId area, in PartSlab slab, PartSlab? beside, bool far, Color32 shade)
        {
            float x0 = -slab.Left;
            float x1 = -slab.Right;
            float covered0 = beside == null ? x1 : Mathf.Clamp(-beside.Value.Left, x0, x1);
            float covered1 = beside == null ? x1 : Mathf.Clamp(-beside.Value.Right, x0, x1);
            bool hangs = slab.Hangs || (beside != null && beside.Value.Hangs);
            AddEnd(mesh, area, x0, covered0, far ? slab.Far : slab.Near, far, hangs, shade);
            AddEnd(mesh, area, covered1, x1, far ? slab.Far : slab.Near, far, hangs, shade);
        }

        private void AddEnd(MeshLists<SurfaceVertex> mesh, AreaId area, float x0, float x1, float m, bool far, bool hangs, Color32 shade)
        {
            if (x1 - x0 > SamePlace)
            {
                AddEdge(mesh, area, new Vector2(far ? x0 : x1, m), new Vector2(far ? x1 : x0, m), far ? Vector3.forward : Vector3.back, hangs, shade);
            }
        }

        // From a to b clockwise round the slab from above.
        private void AddEdge(MeshLists<SurfaceVertex> mesh, AreaId area, Vector2 a, Vector2 b, Vector3 outward, bool hangs, Color32 shade)
        {
            Vector3 from = _faces.World(area, a.x, a.y, 0f);
            Vector3 to = _faces.World(area, b.x, b.y, 0f);
            _faces.AddSide(mesh, from, to, hangs ? DeckFaces.SlabLow : DeckFaces.LowSide, outward);
            _faces.AddBack(mesh, from, to, outward);
            if (!hangs)
            {
                _faces.AddLip(mesh, from, to, outward, DeckFaces.LowHang, 1, shade);
                return;
            }

            // A runner has to see where the road stops in front of him, so the snow is short there.
            Vector2 hang = outward.x == 0f ? DeckFaces.ShortHang : DeckFaces.LongHang;
            _faces.AddLip(mesh, from, to, outward, hang, (int)Math.Ceiling((b - a).magnitude / DeckFaces.DripStep), shade);
        }

        // ---------------------------------------------------------------- snow

        // One more row on both sides, because the snow meets the seams of the keys there.
        private void AddPile(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData zone, in PartSlab slab, Color32 shade)
        {
            var around = new Deck
            {
                Left = slab.Left,
                Right = slab.Right,
                Near = Math.Max(0f, slab.Near - AreaParts.RowDepth),
                Far = Math.Min(zone.length, slab.Far + AreaParts.RowDepth)
            };
            _piles.Add(mesh, area, around, slab.Near, slab.Far, shade);
        }

        // The bank beside the slabs in the snow. It follows the outermost of two neighbouring rows and runs out where the road gets wider or
        // narrower.
        private void AddBank(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData zone, float fromM, float toM, bool left)
        {
            List<PartRow> rows = AreaParts.RowsOf(zone);
            int end;
            for (int start = 0; start < rows.Count; start = end)
            {
                bool hangs = Footing.Hangs(zone, rows[start].Near);
                end = start + 1;
                while (end < rows.Count && rows[end].Part.width == rows[start].Part.width && Footing.Hangs(zone, rows[end].Near) == hangs)
                {
                    end++;
                }

                if (hangs)
                {
                    continue;
                }

                int before = -1;
                for (int i = 0; i <= end - start; i++)
                {
                    // Clockwise from above: along the left side with the road, along the right side against it.
                    int at = left ? start + i : end - i;
                    PartRow row = rows[Math.Min(at, end - 1)];
                    PartRow other = rows[Math.Max(at - 1, start)];
                    float m = at < end ? row.Near : row.Far;
                    if (m < fromM || m > toM)
                    {
                        before = -1;
                        continue;
                    }

                    float x = left ? Math.Min(-row.Left, -other.Left) : Math.Max(-row.Right, -other.Right);
                    float rise = SnowShape.Step(0f, DeckMeshBuilder.PlaneStep, Math.Min(m - rows[start].Near, rows[end - 1].Far - m));
                    Color32 shade = _faces.ShadeOf(AreaParts.PaletteOf(zone, row.Part));
                    before = _faces.AddBankCut(mesh, area, new Vector2(x, m), left ? Vector2.left : Vector2.right, rise, shade, before);
                }
            }
        }
    }
}
