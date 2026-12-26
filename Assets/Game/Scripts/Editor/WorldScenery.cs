using System;
using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Stands the fixed scenery on its places: gates, rails, stands, Spin Rings, fences, town and trees. The places come from the area
    /// files and from backdrop.json; what is written here is only how a model stands on its place (README-props.md of the art lane).
    /// </summary>
    /// <remarks>
    /// Decks, the sides of the islands, the snow and the marks are not here: KeyFloor builds them at load. Klonk and his ring belong to
    /// KlonkView.
    /// </remarks>
    internal sealed class WorldScenery
    {
        /// <summary>Metres that a rail stands outside the edge of its deck.</summary>
        public const float RailOut = 0.25f;

        /// <summary>Name of the text on the board where the road of this build ends: on a closed fence or in a shut Go gate.</summary>
        public const string BoardName = "Text of the closed way";

        private const float FacesRunner = 180f;
        private const float BayTurn = 95f, StandTurn = 208f;
        private const float AlcoveRailOut = 0.3f, RailStep = 7.45f, GateOpening = 13.6f;
        private const float RoadRailLength = 3f, FencePanelLength = 4f, ClosedGateLength = 10f, ClosedGateX = -4f;
        private const float ShutOverlap = 0.7f;
        private const float ShoeHeight = 1.95f, ShoeScale = 3.6f;

        // High enough that a runner with his arms up stands below it: it hung before Tavi's face at 2.2 m.
        private const float MedalHeight = 3.1f, MedalScale = 1.6f, MedalTurn = 166f;

        // The design moves its shoe by the ankle, the model stands on its sole; and how a colour of the model is told from another.
        private const float ShoeAnkle = 0.25f, ShoeMiddle = 0.05f, UpperFrom = 0.0915f;

        // The posts of a cleared arch stand beside the last island, because no rule of the course stops a runner there.
        private const float ArchWidth = 1.18f, ArchBefore = 0.7f;

        // Middle and size of the blank board on closed-gate.fbx, seen by the runner (README-props.md).
        private static readonly Vector3 BoardAt = new Vector3(0.62f, 1.62f, -0.31f);
        private static readonly Vector2 BoardSize = new Vector2(4.4f, 1.1f);

        // Side of the squares in which the rails and fences are put together.
        private const float RailSquare = 28f;

        // Upper, toe, heel and sole of the pairs on the stands, as PAIRS of s_hub.py has them; the model wears the colours of the first.
        private static readonly (string Upper, string Toe, string Heel, string Sole)[] Pairs =
        {
            ("white", "aqua", "aqua", "amber"), ("pink", "white", "white", "white"), ("sky", "white", "ink", "aqua"), ("grass", "cream", "ink", "mint"),
            ("lilac", "violet", "violet", "violet")
        };

        // Models of backdrop.json that consist of pines and nothing else.
        private static readonly string[] PineModels = { "prop-pine-", "prop-grove-" };

        private readonly CourseMap _course;
        private readonly GroundMeshBuilder _ground;
        private readonly BackdropFile _town;
        private readonly PaletteData _palette;
        private readonly SceneryBatches _batches;
        private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();

        /// <summary>Creates the builder.</summary>
        /// <param name="course">The course of this build.</param>
        /// <param name="areas">The files it was made from.</param>
        /// <param name="palette">All colours.</param>
        /// <param name="solid">Material with vertex colours, which the town and the rails wear.</param>
        public WorldScenery(CourseMap course, IReadOnlyList<AreaData> areas, PaletteData palette, Material solid)
        {
            _course = course;
            _palette = palette;
            _ground = new GroundMeshBuilder(new AreaSpace(areas), palette);
            _town = PropList.ReadBackdrop();
            _batches = new SceneryBatches(solid);
        }

        /// <summary>Names of the props that stand in the scene as grey boxes.</summary>
        public SortedSet<string> GreyBoxes { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The ring in Tavi's bay and its snow. Both make room while he trains there.</summary>
        public List<GameObject> WaitingRing { get; } = new List<GameObject>();

        /// <summary>The Medal over the Bank key of each plaza. It goes with Tavi when he banks.</summary>
        public List<GameObject> Prize { get; } = new List<GameObject>();

        /// <summary>Number of props placed so far.</summary>
        public int Count { get; private set; }

        /// <summary>Number of meshes that hold the town, the rails and the shoes.</summary>
        public int Batches => _batches.Count;

        /// <summary>Places the scenery of one area.</summary>
        /// <param name="area">The area.</param>
        /// <param name="parent">Root of the area, at the origin of the world.</param>
        public void Build(AreaId area, Transform parent)
        {
            Transform props = Folder("Props", parent);
            switch (area)
            {
                case AreaId.Hall:
                    Hall(_course.Data(area), props);
                    break;
                case AreaId.Zone1:
                    _batches.Shade("island-shade", props, _course.Data(area).islands.Select(island => (Matrix4x4.identity, IslandShade(area, island))));
                    break;
                case AreaId.Plaza1:
                case AreaId.Plaza2:
                    Plaza(area, _course.Data(area), props);
                    break;
                case AreaId.Zone2:
                    Yard(area, _course.Data(area), props);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(area), area, "this build has no scenery for it");
            }

            Town(area.ToString().ToLowerInvariant(), Folder("Town", parent));

            // Nothing here ever moves by itself. What is one mesh already would only be copied once more.
            foreach (Transform part in parent.GetComponentsInChildren<Transform>(true))
            {
                if (!_batches.Owns(part.gameObject))
                {
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, StaticEditorFlags.BatchingStatic);
                }
            }
        }

        /// <summary>Places the horizon. <see cref="AreaStreamer"/> moves it along the road with the camera.</summary>
        /// <param name="root">Parent of the horizon.</param>
        public void BuildFar(Transform root)
        {
            Town("far", root);
        }

        private void Hall(AreaData hall, Transform parent)
        {
            var middle = new Vector3(hall.deck.centre[0], 0f, hall.deck.centre[1]);
            foreach (SpotData bay in hall.bays)
            {
                // A co-player that trains brings its own turning hoop, so its bay shows only the base. Tavi's bay waits under snow.
                bool waits = bay.owner == "tavi";
                string[] ring = { "spin-ring-hoop", "spin-ring-snow" };
                Transform placed = Put(PropList.SpinRing, parent, At(bay), BayTurn, 1f, waits ? new[] { "spin-ring-on" } : new[] { "spin-ring-hoop", "spin-ring-snow", "spin-ring-on" });
                WaitingRing.AddRange(placed.GetComponentsInChildren<Transform>(true).Where(part => waits && ring.Contains(part.name)).Select(part => part.gameObject));
            }

            for (int i = 0; i < hall.stands.Length; i++)
            {
                Stand(hall.stands[i], i, parent);
            }

            _batches.Make("hall-shoes", parent, hall.stands.Select((stand, i) => (Prefab(PropList.Shoe), ShoeOver(stand), Dress(i))), false);
            Count += hall.stands.Length;

            foreach (SpotData prop in hall.props)
            {
                Vector3 at = At(prop);
                float turn = FacesRunner + Bearing(at - middle);
                Put(prop.id, parent, at, turn);
                if (prop.id == PropList.HeadStartGate)
                {
                    Put(PropList.HeadStartCurtain, parent, at, turn);
                }
            }

            HallRail(hall, middle, Folder("Rail", parent));
            Gate("Gate 1", PropList.SignHall, parent, new Vector3(hall.gate.at[0], 0f, hall.gate.at[1]), 1f);
        }

        // Stand 1 always holds the pair that Tavi wears and stand 2 the next one (GearPanel); the others are not for sale yet.
        private void Stand(SpotData stand, int index, Transform parent)
        {
            string shown = index == 0 ? "shoe-stand-worn" : index == 1 ? "shoe-stand-ready" : "shoe-stand-locked";
            Put(PropList.ShoeStand, parent, At(stand), StandTurn, 1f, new[] { "shoe-stand-worn", "shoe-stand-ready", "shoe-stand-locked" }.Where(state => state != shown).ToArray());
            string label = "sign-stand-" + (index + 1);
            Put(PropList.SignStand, parent, At(stand), StandTurn, 1f, Enumerable.Range(1, 5).Select(number => "sign-stand-" + number).Where(name => name != label).ToArray());
        }

        // As in hall_scene of sr_hall_props.py: Blender turns about X, Y, Z become turns about X, Z, Y the other way round.
        private static Matrix4x4 ShoeOver(SpotData stand)
        {
            Quaternion front = Quaternion.Euler(0f, StandTurn - FacesRunner, 0f);
            Quaternion turn = front * Quaternion.Euler(0f, -62f, 0f) * Quaternion.Euler(0f, 0f, 10f) * Quaternion.Euler(16f, 0f, 0f) * Quaternion.Euler(0f, FacesRunner, 0f);
            Vector3 ankle = At(stand) + front * new Vector3(0.1f, ShoeHeight, 0f);
            return Matrix4x4.TRS(ankle - turn * new Vector3(0f, ShoeAnkle * ShoeScale, 0f), turn, ShoeScale * Vector3.one);
        }

        // The model has a white upper, aqua toe and heel and an amber sole; laces and the white edge above the sole stay as they are.
        private Func<Vector3, Color32, Color32> Dress(int pair)
        {
            if (pair == 0)
            {
                return null;
            }

            (string upper, string toe, string heel, string sole) = Pairs[pair];
            Color32 white = _palette.Colour(Pairs[0].Upper);
            Color32 aqua = _palette.Colour(Pairs[0].Toe);
            Color32 amber = _palette.Colour(Pairs[0].Sole);
            return (at, colour) =>
            {
                string shown = Near(colour, aqua) ? (at.z > ShoeMiddle ? toe : heel) : Near(colour, amber) ? sole : Near(colour, white) && at.y > UpperFrom ? upper : null;
                if (shown == null)
                {
                    return colour;
                }

                Color32 dressed = _palette.Colour(shown);
                dressed.a = colour.a;
                return dressed;
            };
        }

        private static bool Near(Color32 a, Color32 b)
        {
            const int Most = 24;
            return Mathf.Abs(a.r - b.r) < Most && Mathf.Abs(a.g - b.g) < Most && Mathf.Abs(a.b - b.b) < Most;
        }

        // The same division of the circle as rail_plan in sr_hall_props.py; bearings run clockwise from Gate 1.
        private void HallRail(AreaData hall, Vector3 middle, Transform parent)
        {
            float radius = hall.deck.radius + RailOut;
            SpotData alcove = hall.alcoves[0];
            float small = alcove.radius + AlcoveRailOut;
            float far = (At(alcove) - middle).magnitude;
            float bearing = Mathf.Abs(Bearing(At(alcove) - middle));
            float half = Mathf.Acos((radius * radius + far * far - small * small) / (2f * radius * far)) * Mathf.Rad2Deg;
            float round = 360f - 2f * (bearing + half);
            int back = Mathf.RoundToInt(round / RailStep);
            float step = round / back;
            int front = Mathf.RoundToInt((bearing - half - GateOpening) / step);
            float start = bearing - half - front * step;
            var pieces = new List<float>();
            pieces.AddRange(Enumerable.Range(0, front).Select(i => start + (i + 0.5f) * step));
            pieces.AddRange(Enumerable.Range(0, back).Select(i => bearing + half + (i + 0.5f) * step));
            pieces.AddRange(Enumerable.Range(0, front).Select(i => 360f - bearing + half + (i + 0.5f) * step));
            var places = new List<Matrix4x4>();
            for (int i = 0; i < pieces.Count; i++)
            {
                Transform piece = Put(i % 2 == 0 ? PropList.RailA : PropList.RailB, parent, middle + radius * Towards(pieces[i]), FacesRunner + pieces[i]);
                foreach (MeshRenderer part in piece.GetComponentsInChildren<MeshRenderer>())
                {
                    part.shadowCastingMode = ShadowCastingMode.Off;
                }

                places.Add(Matrix4x4.TRS(piece.position, piece.rotation, Vector3.one));
            }

            Put(PropList.RailPost, parent, middle + radius * Towards(360f - start), 0f);
            foreach (SpotData place in hall.alcoves)
            {
                Put(PropList.RailAlcove, parent, At(place), FacesRunner + Bearing(At(place) - middle));
            }

            _batches.Merge("hall-rail", parent, RailSquare);
            float length = 2f * radius * Mathf.Tan(0.5f * step * Mathf.Deg2Rad);
            IGrouping<bool, Matrix4x4>[] ends = places.GroupBy(place => place.GetPosition().z < middle.z).ToArray();
            foreach (IGrouping<bool, Matrix4x4> end in ends)
            {
                _batches.Shade("hall-rail-shade-" + (end.Key ? "back" : "front"), parent, end.SelectMany(place => RailShade(length).Select(box => (place, box))));
            }
        }

        // The shadow of a piece of the round rail: its top tube with the snow on it, its line and its post, sr_hall_props.py hall_rail. The
        // whole hall is in the shadow map, and the rail with its lumps of snow would be drawn there once more.
        private static IEnumerable<Bounds> RailShade(float length)
        {
            const float Top = 1.02f;
            const float Line = 0.6f;
            yield return new Bounds(new Vector3(0f, Top + 0.03f, 0f), new Vector3(length, 0.28f, 0.24f));
            yield return new Bounds(new Vector3(0f, Line, 0f), new Vector3(length, 0.08f, 0.08f));
            yield return new Bounds(new Vector3(0.5f * length, 0.5f * Top, 0f), new Vector3(0.22f, Top, 0.22f));
        }

        private void Plaza(AreaId area, AreaData plaza, Transform parent)
        {
            float half = 0.5f * plaza.width;
            Vector3 start = World(area, 0f, 0f);
            Gate("Cleared arch", PropList.SignClear, parent, start + ArchBefore * Vector3.back, ArchWidth);

            // The header names the zone behind the gate, also while that zone is not built yet.
            Gate("Go gate", area == AreaId.Plaza1 ? PropList.SignGo : PropList.SignHill, parent, World(area, plaza.go.lineM, plaza.go.u), 1f);
            Put(PropList.BankColumn, parent, World(area, plaza.bank.m, plaza.bank.u), FacesRunner);

            // In an object of its own: when the area becomes a prefab, the scene loses the root of a prop, but not an ordinary object.
            Transform prize = Folder("Prize", parent);
            Put(PropList.Medal, prize, World(area, plaza.bank.m, plaza.bank.u) + MedalHeight * Vector3.up, MedalTurn, MedalScale);
            Prize.Add(prize.gameObject);

            Transform rails = Folder("Rails", parent);
            Sides(rails, start.z, start.z + _course.LengthOf(area), half);
            Vector3 gate = World(area, plaza.go.lineM, plaza.go.u);
            float outer = 0.5f * plaza.go.opening + _course.Data(AreaId.Hall).gate.post;
            RailAcross(rails, -half, gate.x - outer, gate.z);
            RailAcross(rails, gate.x + outer, half, gate.z);
            if (_course.IsShut(area))
            {
                // The gate of planks is as wide as the mouth of a fence; its outer posts end up in the posts of the Go gate.
                Shut(parent, rails, gate, (plaza.go.opening + ShutOverlap) / ClosedGateLength);
            }

            _batches.Merge(area.ToString().ToLowerInvariant() + "-rail", rails, RailSquare);
        }

        private void Yard(AreaId area, AreaData yard, Transform parent)
        {
            float half = 0.5f * yard.width;
            Vector3 start = World(area, 0f, 0f);
            float length = yard.closedAt > 0f ? yard.closedAt : _course.LengthOf(area);
            Transform rails = Folder("Rails", parent);
            Sides(rails, start.z, start.z + length, half);
            float narrow = 0.5f * _course.Data(AreaId.Plaza1).width;
            RailAcross(rails, -half, -narrow, start.z - RailOut);
            RailAcross(rails, narrow, half, start.z - RailOut);
            if (yard.closedAt <= 0f)
            {
                // The plaza behind the arch is narrower again.
                RailAcross(rails, -half, -narrow, start.z + length + RailOut);
                RailAcross(rails, narrow, half, start.z + length + RailOut);
            }

            _batches.Merge("zone2-rail", rails, RailSquare);

            Transform fences = Folder("Fences", parent);
            foreach (BoxData box in yard.boxes)
            {
                if (yard.closedAt > 0f && box.fence >= yard.closedAt)
                {
                    continue;
                }

                // The mouth is written in u, which runs to the left.
                Fence(fences, half, -box.mouth[1], -box.mouth[0], start.z + box.fence);
            }

            if (yard.closedAt > 0f)
            {
                // Behind the middle of the last mouth: there no goal post and no net of the fences before it stands in front of the board.
                var at = new Vector3(ClosedGateX, 0f, start.z + yard.closedAt);
                Fence(fences, half, at.x - 0.5f * ClosedGateLength, at.x + 0.5f * ClosedGateLength, at.z);
                Shut(parent, fences, at, 1f);
            }

            _batches.Merge("zone2-fence", fences, RailSquare);
        }

        // The gate of planks and the sentence on its board, which stays an object of its own: the interface writes it.
        private void Shut(Transform parent, Transform planks, Vector3 at, float width)
        {
            Put(PropList.ClosedGate, planks, at, FacesRunner).localScale = new Vector3(width, 1f, 1f);
            var board = new GameObject(BoardName).AddComponent<WorldSign>();
            board.transform.SetParent(parent, false);
            board.transform.position = at + new Vector3(width * BoardAt.x, BoardAt.y, BoardAt.z);
            board.Configure(TextIds.FenceClosed, new Vector2(width * BoardSize.x, BoardSize.y));
        }

        private void Gate(string title, string sign, Transform parent, Vector3 at, float width)
        {
            Transform gate = Folder(title, parent);
            Transform body = Put(PropList.Gate, gate, at, FacesRunner);
            body.localScale = new Vector3(width, 1f, 1f);
            Put(sign, gate, at, FacesRunner).localScale = body.localScale;
        }

        // A piece has a post at its own right end only: that is +Z on the right side of the road and -Z on the left one. The end piece is
        // the post that closes the other end.
        private void Sides(Transform parent, float fromZ, float toZ, float half)
        {
            List<float> places = Spread(fromZ, toZ, RoadRailLength);
            for (int i = 0; i < places.Count; i++)
            {
                Put(PieceOf(i), parent, new Vector3(half + RailOut, 0f, places[i]), 270f);
                Put(PieceOf(i), parent, new Vector3(-half - RailOut, 0f, places[i]), 90f);
            }

            Put(PropList.RoadRailEnd, parent, new Vector3(half + RailOut, 0f, fromZ), 270f);
            Put(PropList.RoadRailEnd, parent, new Vector3(-half - RailOut, 0f, toZ), 90f);
        }

        private void RailAcross(Transform parent, float fromX, float toX, float z)
        {
            // Beside the gate there may be no room for a piece, and no gap for a runner either.
            if (toX - fromX < RoadRailLength)
            {
                return;
            }

            List<float> places = Spread(fromX, toX, RoadRailLength);
            for (int i = 0; i < places.Count; i++)
            {
                Put(PieceOf(i), parent, new Vector3(places[i], 0f, z), FacesRunner);
            }

            Put(PropList.RoadRailEnd, parent, new Vector3(toX, 0f, z), FacesRunner);
        }

        // Both halves have their outer post at the end of the yard; the goal posts close the mouth.
        private void Fence(Transform parent, float half, float left, float right, float z)
        {
            foreach (float x in Spread(-half, left, FencePanelLength))
            {
                Put(PropList.FencePanel, parent, new Vector3(x, 0f, z), FacesRunner);
            }

            foreach (float x in Spread(right, half, FencePanelLength))
            {
                Put(PropList.FencePanel, parent, new Vector3(x, 0f, z), 0f);
            }

            Put(PropList.GoalPost, parent, new Vector3(left, 0f, z), FacesRunner);
            Put(PropList.GoalPost, parent, new Vector3(right, 0f, z), FacesRunner);
        }

        private static string PieceOf(int number)
        {
            return number % 2 == 0 ? PropList.RoadRailA : PropList.RoadRailB;
        }

        private void Town(string area, Transform parent)
        {
            if (_town == null)
            {
                return;
            }

            foreach (IGrouping<string, BackdropObject> batch in _town.objects.Where(thing => thing.area == area).GroupBy(thing => thing.batch))
            {
                if (batch.Any(thing => IsGrey(thing.model)))
                {
                    foreach (BackdropObject thing in batch)
                    {
                        Put(thing.model, parent, PlaceOf(thing), thing.turn, thing.scale);
                    }

                    continue;
                }

                _batches.Make(batch.Key, parent, batch.Select(thing => (Prefab(thing.model), StandOf(thing), (Func<Vector3, Color32, Color32>)null)), false);
                if (batch.First().shadow != 0)
                {
                    _batches.Shade(batch.Key + "-shade", parent, batch.Select(thing => (Prefab(thing.model), StandOf(thing), PineModels.Any(start => thing.model.StartsWith(start, StringComparison.Ordinal)))));
                }

                Count += batch.Count();
            }
        }

        private Matrix4x4 StandOf(BackdropObject thing)
        {
            return Matrix4x4.TRS(PlaceOf(thing), Quaternion.Euler(0f, thing.turn, 0f), thing.scale * Vector3.one);
        }

        // The snow of the game knows its height better than the file does.
        private Vector3 PlaceOf(BackdropObject thing)
        {
            return new Vector3(thing.x, thing.ground != 0 ? _ground.Height(thing.x, thing.z) - thing.sink : thing.y, thing.z);
        }

        private GameObject Prefab(string prop)
        {
            if (!_prefabs.TryGetValue(prop, out GameObject prefab))
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.PropPath(prop));
                if (prefab == null)
                {
                    throw new InvalidOperationException("no prefab for " + prop + ": PrefabBuilder.Build has to run first");
                }

                _prefabs.Add(prop, prefab);
            }

            return prefab;
        }

        private bool IsGrey(string prop)
        {
            return Array.Exists(Prefab(prop).GetComponentsInChildren<Transform>(true), part => part.name.StartsWith(PrefabBuilder.GreyName, StringComparison.Ordinal));
        }

        private Transform Put(string prop, Transform parent, Vector3 at, float turn, float scale = 1f, string[] hidden = null)
        {
            GameObject prefab = Prefab(prop);
            bool grey = IsGrey(prop);
            if (grey)
            {
                GreyBoxes.Add(prop);
            }

            Transform placed = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
            placed.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            placed.localScale = scale * Vector3.one;
            foreach (string name in hidden ?? Array.Empty<string>())
            {
                Transform part = placed.GetComponentsInChildren<Transform>(true).FirstOrDefault(found => found.name == name);
                if (part != null)
                {
                    part.gameObject.SetActive(false);
                }
                else if (!grey)
                {
                    throw new InvalidOperationException(prop + " has no part " + name);
                }
            }

            Count++;
            return placed;
        }

        // Pieces of one length from end to end. They overlap a little rather than leave a gap.
        private static List<float> Spread(float from, float to, float piece)
        {
            const float Slack = 0.05f;
            int count = Mathf.Max(1, Mathf.CeilToInt((to - from) / piece - Slack));
            var places = new List<float>();
            for (int i = 0; i < count; i++)
            {
                places.Add(count == 1 ? 0.5f * (from + to) : Mathf.Lerp(from + 0.5f * piece, to - 0.5f * piece, i / (count - 1f)));
            }

            return places;
        }

        private static Transform Folder(string name, Transform parent)
        {
            Transform folder = new GameObject(name).transform;
            folder.SetParent(parent, false);
            return folder;
        }

        private static Vector3 At(SpotData spot)
        {
            return new Vector3(spot.at[0], 0f, spot.at[1]);
        }

        // The slab of an island without its skin: a shadow cast from its very faces would flicker on them.
        private Bounds IslandShade(AreaId area, IslandData island)
        {
            const float Skin = 0.2f;
            const float Top = -0.35f;
            const float Low = -0.9f;
            Vector3 middle = World(area, (island.m[0] + island.m[1]) / 2f, island.u) + (Vector3.up * ((Top + Low) / 2f));
            return new Bounds(middle, new Vector3(island.width - (2f * Skin), Top - Low, island.m[1] - island.m[0] - (2f * Skin)));
        }

        private Vector3 World(AreaId area, float m, float u)
        {
            V3 at = _course.ToWorld(area, m, u);
            return new Vector3(at.X, at.Y, at.Z);
        }

        // Degrees clockwise from +Z.
        private static float Bearing(Vector3 way)
        {
            return Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        private static Vector3 Towards(float bearing)
        {
            return Quaternion.Euler(0f, bearing, 0f) * Vector3.forward;
        }
    }
}
