using System;
using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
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

        // The same on the ramp, which lies in the picture from its foot to its crest: there small squares would only cost more draws.
        private const float HillSquare = 72f;

        // The alley lies straight ahead of the camera, too: three stretches are enough for it.
        private const float AlleySquare = 90f;

        // Radius of the tube of the hidden rings that throw the shadows of the fans: thin enough to draw no patches on the white
        // rings round them, whose sides lie 0.16 m from the middle.
        private const float AlleyHoop = 0.1f;

        // Press Hall lies straight ahead of the camera, too: two pairs with their rests in one piece.
        private const float HallSquare = 72f;

        // Both sides of the street in Belt Town in one piece. They are shorter, so that the houses far ahead become plain early.
        private const float StreetSquare = 45f;

        // Swing Yard and the road of zone 9: about a group with its rest, so that the portals far ahead become plain early.
        private const float YardSquare = 45f;

        // Longer than the whole road, so that both arches of a plaza always lie in the same one.
        private const float PlazaSquare = 10000f;

        // Metres from the camera within which turning blades, lamps, the shadow on the slope and the Medal of a plaza are drawn: they are a
        // few pixels in the fog beyond the crest of the ramp.
        private const float SmallWithin = 100f;

        // Behind a Go gate that is wider than the deck beyond it, in metres from the line of the gate and from the edge of the deck. The
        // slanted piece leads the runner onto the deck; both stand a little inside the round corner of PartWalls.AddEntrance.
        private const float GuideTurn = 225f, GuideBehind = 0.75f, GuideOut = 0.75f, GuideEndBehind = 0.1f, GuideEndOut = 2.4f;

        // The colours of the shoe in the file, by which its upper, its toe and heel, and its sole are found.
        private const string FileUpper = "white", FileCaps = "aqua", FileSole = "amber";
        private const string ShoeBatch = "hall-shoes";

        // The light at the foot of a stand: he wears its pair, it is the next one, or it is shut.
        private static readonly string[] StandRings = { "shoe-stand-worn", "shoe-stand-ready", "shoe-stand-locked" };

        // Models of backdrop.json that consist of pines and nothing else.
        private static readonly string[] PineModels = { "prop-pine-", "prop-grove-" };

        // What keeps its shape on a climbing road: blades, streamers and lit faces, which others make, belong to it, or its model is made for the
        // ramp. Everything else leans with the road.
        private static readonly string[] Uprights =
        {
            PropList.WindFan, PropList.WindStreamer, PropList.BeatLamp, PropList.Beacon, PropList.GrandLamp, PropList.Launcher
        };
        private static readonly string[] RoadRails = { PrefabBuilder.PropPath(PropList.RoadRailA), PrefabBuilder.PropPath(PropList.RoadRailB), PrefabBuilder.PropPath(PropList.RoadRailEnd) };

        // The area of the horizon in backdrop.json, the one whose clouds lie in the low sun, and the two whose clouds lie in the blue hour.
        private const string FarArea = "far", GoldenArea = "zone4", DuskArea = "zone7", DuskPlaza = "plaza7", CloudModels = "prop-cloud-", GoldenCloud = "cloudGolden", DuskCloud = "cloudDusk";

        // From zone 8 on all of the town lies in the night: the models by the start of their names, with the colour that dyes them. It falls from
        // the arch of zone 7 on, over so many metres; on the houses before it, for those beside plaza 7 are seen in the light of zone 8 too.
        private const float NightFall = 80f;
        private static readonly (string Models, string Dye)[] NightDyes =
        {
            (CloudModels, "cloudNight"), ("prop-city-", "townNight"), ("prop-pine-", "woodNight"), ("prop-grove-", "woodNight"), ("prop-snow-", "snowNight")
        };

        // What shines by itself keeps its colour in the night: the lit windows. Half of the light of a cloud is its own, and it is dyed.
        private const byte HalfLit = 127;

        // The blocks of the town, and the two colours of their windows in the file: with light and without.
        private const string BlockModels = "prop-city-block-";

        // The stretches of the town beside zone 9 that its beacons light, by the start of their batches: districts 2, 3 and 4. The last one waits
        // for the finish.
        private static readonly string[] GrandStretches = { "zone9-harbour-steps", "zone9-market-loop", "zone9-theatre-hill" };
        private static readonly Color32 LitWindow = new Color32(0xFF, 0xE0, 0x9A, 0), DarkWindow = new Color32(0xCB, 0xEB, 0xFF, 255);

        // The snow hut on the island of zone 7 as long as its file names none: on the left, for the road behind the island turns right.
        private static readonly HutData[] IslandHuts = { new HutData { m = 145f, u = 7.3f } };

        // The dynamo of the hall without its padlock; and the lit share below which a surface of the model is its lamp.
        private const string DynamoReady = "hall-dynamo-ready", DynamoLock = PropList.Dynamo + "-lock";
        private const byte LampBelow = 200;

        private readonly CourseMap _course;
        private readonly RoadSlope _road;
        private readonly GroundMeshBuilder _ground;
        private readonly BackdropFile _town;
        private readonly PaletteData _palette;
        private readonly SceneryBatches _batches;
        private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
        private readonly Dictionary<BackdropObject, int> _lightStep = new Dictionary<BackdropObject, int>();

        /// <summary>Creates the builder.</summary>
        /// <param name="course">The course of this build.</param>
        /// <param name="areas">The files it was made from.</param>
        /// <param name="palette">All colours.</param>
        /// <param name="solid">Material with vertex colours, which the town and the rails wear.</param>
        public WorldScenery(CourseMap course, IReadOnlyList<AreaData> areas, PaletteData palette, Material solid)
        {
            _course = course;
            _road = new RoadSlope(course);
            _palette = palette;
            _ground = new GroundMeshBuilder(new AreaSpace(areas), palette);
            _town = PropList.ReadBackdrop();
            _batches = new SceneryBatches(solid);
            ShareLights(course.Data(AreaId.Hall));
        }

        /// <summary>Names of the props that stand in the scene as grey boxes.</summary>
        public SortedSet<string> GreyBoxes { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The ring in Tavi's bay and its snow. Both make room while he trains there.</summary>
        public List<GameObject> WaitingRing { get; } = new List<GameObject>();

        /// <summary>The shoes on the stands of the hall, one object for each pair that Tavi can wear. <see cref="ShoeRack"/> shows one of them.</summary>
        public List<GameObject> ShoeRows { get; } = new List<GameObject>();

        /// <summary>The parts of the dynamo in the hall while no Overdrive is ready. <see cref="OverdriveSigns"/> shows them or the next one.</summary>
        public List<GameObject> DynamoLocked { get; } = new List<GameObject>();

        /// <summary>The dynamo without its padlock and with an amber lamp, or null when the model has not arrived.</summary>
        public GameObject DynamoUnlocked { get; private set; }

        /// <summary>The Medal over the Bank key of each plaza. It goes with Tavi when he banks.</summary>
        public List<GameObject> Prize { get; } = new List<GameObject>();

        /// <summary>Names of the objects that hold the Crown with its lights and the beam over it, which is switched off until FinishView lights both.</summary>
        public const string CrownName = "The Crown", BeamName = "Beam of the Crown";

        /// <summary>Name of the object in the root of an area that holds everything but the town, the ground and the walls.</summary>
        public const string PropsName = "Props";

        /// <summary>The shelters of the ramp in the order of the data. Each is a renderer of its own, for its roof gives way to the camera.</summary>
        public List<Renderer> Shelters { get; } = new List<Renderer>();

        /// <summary>Number of props placed so far.</summary>
        public int Count { get; private set; }

        /// <summary>Number of meshes that hold the town, the rails and the shoes.</summary>
        public int Batches => _batches.Count;

        /// <summary>Rails and pines that have a plain copy for far away, and small things that are switched off there.</summary>
        public FarPair[] FarPairs => _batches.Pairs;

        /// <summary>Switches off what moves in a zone while it is too far away to see it move.</summary>
        /// <param name="things">What moves. Its bounds must not change.</param>
        public void HideFar(IEnumerable<Renderer> things)
        {
            foreach (Renderer thing in things)
            {
                _batches.ShowWithin(thing, SmallWithin);
            }
        }

        /// <summary>Places the scenery of one area.</summary>
        /// <param name="area">The area.</param>
        /// <param name="parent">Root of the area, at the origin of the world.</param>
        public void Build(AreaId area, Transform parent)
        {
            Transform props = Folder(PropsName, parent);
            switch (area)
            {
                case AreaId.Hall:
                    Hall(_course.Data(area), props);
                    break;
                case AreaId.Zone1:
                    _batches.Shade("island-shade", props, _course.Data(area).islands.Select(island => (Matrix4x4.identity, IslandShade(area, island))));
                    break;
                case AreaId plaza when Road.IsPlaza(plaza):
                    Plaza(area, _course.Data(area), props);
                    break;
                case AreaId.Zone2:
                    Yard(area, _course.Data(area), props);
                    break;
                case AreaId.Zone3:
                    Hill(area, _course.Data(area), props);
                    break;
                case AreaId.Zone4:
                    Alley(new AlleyPlan(_course, area), props);
                    break;
                case AreaId.Zone5:
                    Presses(new PressPlan(_course, area), props);
                    break;
                case AreaId.Zone6:
                    Belts(new BeltPlan(_course, area), props);
                    break;
                case AreaId.Zone7:
                    Island(area, _course.Data(area), props);
                    break;
                case AreaId.Zone8:
                    Swings(new SwingPlan(_course, area), props);
                    break;
                case AreaId.Zone9:
                    Grand(new GrandPlan(_course), props);
                    break;
                case AreaId.Crown:
                    Crown(new GrandPlan(_course), props);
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
            Town(FarArea, root);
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

            foreach (SpotData stand in hall.stands)
            {
                Put(PropList.ShoeStand, parent, At(stand), StandTurn, 1f, StandRings);
            }

            // One object for each pair that he can wear, with all that changes on the stands: the shoes, their signs and the lights at the foot.
            for (int worn = 1; worn <= ShoePair.Count; worn++)
            {
                string name = worn == 1 ? ShoeBatch : ShoeBatch + "-" + worn;
                _batches.Make(name, parent, hall.stands.SelectMany((stand, i) => OnStand(stand, i, worn + i)).ToArray());
                GameObject row = parent.Find(name).gameObject;
                for (int i = 0; i < hall.stands.Length && worn + i <= ShoePair.Count; i++)
                {
                    Label(hall.stands[i], worn + i, row.transform);
                }

                row.SetActive(worn == 1);
                ShoeRows.Add(row);
            }

            // A shoe and a sign on each stand.
            Count += 2 * hall.stands.Length;

            foreach (SpotData prop in hall.props)
            {
                Vector3 at = At(prop);
                float turn = FacesRunner + Bearing(at - middle);
                Transform placed = Put(prop.id, parent, at, turn);
                if (prop.id == PropList.Dynamo && !IsGrey(prop.id))
                {
                    Unlock(placed, parent);
                }

                if (prop.id == PropList.HeadStartGate)
                {
                    Put(PropList.HeadStartCurtain, parent, at, turn);
                }
            }

            HallRail(hall, middle, Folder("Rail", parent));
            Gate("Gate 1", PropList.SignHall, parent, new Vector3(hall.gate.at[0], 0f, hall.gate.at[1]), 1f);
        }

        // The second look of the dynamo is the same model without its padlock, and what glows a little lilac glows amber with all its light.
        // One object takes the place of two, so it costs no draw.
        private void Unlock(Transform dynamo, Transform parent)
        {
            Color32 amber = _palette.Colour("amber");
            amber.a = 0;
            foreach (string name in new[] { PropList.Dynamo, DynamoLock })
            {
                MeshRenderer part = dynamo.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(found => found.name == name);
                DynamoLocked.Add(part != null ? part.gameObject : throw new InvalidOperationException(PropList.Dynamo + " has no part " + name));
            }

            Matrix4x4 place = Matrix4x4.TRS(dynamo.position, dynamo.rotation, dynamo.localScale);
            Func<Vector3, Color32, Color32> lamp = (_, colour) => colour.a < LampBelow ? amber : colour;
            _batches.Make(DynamoReady, parent, new[] { (Prefab(PropList.Dynamo), PropList.Dynamo, place, lamp) });
            DynamoUnlocked = parent.Find(DynamoReady).gameObject;
            DynamoUnlocked.SetActive(false);
        }

        // Stand 1 holds the pair that Tavi wears, stand 2 the next one (GearPanel) and the others those after it, which are not for sale yet.
        // Behind the last pair of the shop a stand is empty and dark.
        private IEnumerable<(GameObject Model, string Part, Matrix4x4 Place, Func<Vector3, Color32, Color32> Paint)> OnStand(SpotData stand, int index, int pair)
        {
            bool empty = pair > ShoePair.Count;
            Matrix4x4 place = Matrix4x4.TRS(At(stand), Quaternion.Euler(0f, StandTurn, 0f), Vector3.one);
            yield return (Prefab(PropList.ShoeStand), StandRings[empty ? 2 : Mathf.Min(index, 2)], place, null);
            if (!empty)
            {
                yield return (Prefab(PropList.Shoe), null, ShoeOver(stand), Dress(pair));
            }
        }

        // The sign on the front of a stand tells the sparks of its pair. Its letters are a picture, so it is no part of the mesh of its row.
        private void Label(SpotData stand, int pair, Transform row)
        {
            GameObject sign = UnityEngine.Object.Instantiate(Prefab(PropList.SignStand), At(stand), Quaternion.Euler(0f, StandTurn, 0f), row);
            sign.name = PropList.SignStand;
            string label = PropList.SignStand + "-" + pair;
            MeshRenderer[] labels = sign.GetComponentsInChildren<MeshRenderer>(true);
            if (!Array.Exists(labels, part => part.name == label))
            {
                throw new InvalidOperationException(PropList.SignStand + " has no part " + label);
            }

            foreach (MeshRenderer other in labels.Where(part => part.name != label))
            {
                UnityEngine.Object.DestroyImmediate(other.gameObject);
            }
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
            ShoePair dress = ShoePair.Of(pair, _palette);
            Color32 white = _palette.Colour(FileUpper);
            Color32 aqua = _palette.Colour(FileCaps);
            Color32 amber = _palette.Colour(FileSole);
            return (at, colour) =>
                Near(colour, aqua) ? (at.z > ShoeMiddle ? dress.Toe : dress.Heel) : Near(colour, amber) ? dress.Sole : Near(colour, white) && at.y > UpperFrom ? dress.Upper : colour;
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
            string name = area.ToString().ToLowerInvariant();
            Gate("Cleared arch", PropList.SignClear, parent, start + ArchBefore * Vector3.back, ArchWidth);

            // The header names the zone behind the gate, also while that zone is not built yet.
            Gate("Go gate", PropList.SignOf(Road.NumberOf(area) + 1), parent, World(area, plaza.go.lineM, plaza.go.u), 1f);

            // Both arches are one draw; their signs shine and stay what they are.
            _batches.Merge(name + "-arch", parent, PlazaSquare, null, null, -0.5f * PlazaSquare);
            Put(PropList.BankColumn, parent, World(area, plaza.bank.m, plaza.bank.u), FacesRunner);

            // In an object of its own: when the area becomes a prefab, the scene loses the root of a prop, but not an ordinary object.
            Transform prize = Folder("Prize", parent);
            Put(PropList.Medal, prize, World(area, plaza.bank.m, plaza.bank.u) + MedalHeight * Vector3.up, MedalTurn, MedalScale);
            Prize.Add(prize.gameObject);
            HideFar(_batches.Merge(name + "-medal", prize, RailSquare));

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
            else if (_course.Data((AreaId)((int)area + 1)).parts?.Length > 0)
            {
                // They get their real height at once: nothing has to lift them.
                float deck = 0.5f * _course.Data((AreaId)((int)area + 1)).parts[0].width;
                if (deck < gate.x + (0.5f * plaza.go.opening))
                {
                    Transform guide = Folder("Guide", parent);
                    Put(PropList.AlleyWallA, guide, gate + new Vector3(deck + GuideOut - gate.x, 0f, GuideBehind), GuideTurn);
                    Put(PropList.AlleyWallB, guide, gate + new Vector3(deck + GuideEndOut - gate.x, 0f, GuideEndBehind), FacesRunner);
                    _batches.Merge(name + "-guide", guide, RailSquare);
                }
            }

            _batches.Merge(name + "-rail", rails, RailSquare, _road.Lean, IsRoadRail);
        }

        private void Yard(AreaId area, AreaData yard, Transform parent)
        {
            float half = 0.5f * yard.width;
            Vector3 start = World(area, 0f, 0f);
            float length = yard.closedAt > 0f ? yard.closedAt : _course.LengthOf(area);
            Transform rails = Folder("Rails", parent);
            Sides(rails, start.z, start.z + length, half);
            Ends(rails, start.z - RailOut, half);
            if (yard.closedAt <= 0f)
            {
                Ends(rails, start.z + length + RailOut, half);
            }

            _batches.Merge("zone2-rail", rails, RailSquare, null, IsRoadRail);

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

        // The ramp: rails along both sides, a shelter in one lane at a time, and the two gantries over the road. The decks of the ramp are
        // KeyFloor's, the tyres TyreView's.
        private void Hill(AreaId area, AreaData hill, Transform parent)
        {
            float half = 0.5f * hill.width;
            Vector3 start = World(area, 0f, 0f);
            Vector3 end = World(area, _course.LengthOf(area), 0f);
            Transform rails = Folder("Rails", parent);
            Sides(rails, start.z, end.z, half);
            Ends(rails, start.z - RailOut, half);
            Ends(rails, end.z + RailOut, half);
            _batches.Merge("zone3-rail", rails, HillSquare, _road.Lean, IsRoadRail);

            // Their models are made for the angle of the ramp: they stand on it as they are.
            Transform props = Folder("Gantries", parent);
            var shades = new List<(Matrix4x4 Place, Bounds Box)>();
            for (int i = 0; i < hill.shelters.Length; i++)
            {
                ShelterData shelter = hill.shelters[i];
                Vector3 mouth = World(area, shelter.m, HillShelter.LaneU(hill, shelter.lane));
                Transform own = Folder("Shelter " + (i + 1), parent);
                Put(PropList.Shelter, own, mouth, FacesRunner);
                Shelters.AddRange(_batches.Merge("zone3-shelter-" + (i + 1), own, HillSquare));
                shades.AddRange(ShelterShade(mouth, World(area, shelter.m + shelter.length, HillShelter.LaneU(hill, shelter.lane)), hill.lanes.width));
            }

            foreach (float m in hill.gantriesM)
            {
                Vector3 middle = World(area, m, 0f);
                Put(PropList.Launcher, props, middle, FacesRunner);
                shades.AddRange(GantryShade(half).Select(box => (Matrix4x4.Translate(middle), box)));
            }

            _batches.Merge("zone3-prop", props, HillSquare);
            _batches.Shade("zone3-shade", parent, shades);
        }

        // The roof from its high open end to its low one, and the two posts below the open end; a little inside the model.
        private static IEnumerable<(Matrix4x4 Place, Bounds Box)> ShelterShade(Vector3 mouth, Vector3 end, float width)
        {
            const float Skin = 0.1f, Post = 0.3f;
            Vector3 way = end - mouth;
            Matrix4x4 ramp = Matrix4x4.TRS(mouth, Quaternion.LookRotation(way), Vector3.one);
            var front = new Vector3(0f, HillShelter.RoofFront - 0.5f * HillShelter.RoofThickness, 0f);
            var back = new Vector3(0f, HillShelter.RoofBack - 0.5f * HillShelter.RoofThickness, way.magnitude);
            Matrix4x4 roof = Matrix4x4.TRS(0.5f * (front + back), Quaternion.LookRotation(back - front), Vector3.one);
            yield return (ramp * roof, new Bounds(Vector3.zero, new Vector3(width - 2f * Skin, HillShelter.RoofThickness - Skin, (back - front).magnitude - 2f * Skin)));
            for (int side = -1; side <= 1; side += 2)
            {
                var foot = new Vector3(side * 0.5f * (width - Post - Skin), 0.5f * front.y, 0.5f * Post);
                yield return (ramp, new Bounds(foot, new Vector3(Post, front.y, Post)));
            }
        }

        // The beam and its two masts, sr_hill_props.py launcher.
        private static IEnumerable<Bounds> GantryShade(float half)
        {
            const float Beam = 9.17f, Down = 1.9f, MastOut = 1.55f, MastFrom = -2.6f;
            yield return new Bounds(new Vector3(0f, Beam, -Down), new Vector3(2f * (half + MastOut) + 1.6f, 1.1f, 1.3f));
            for (int side = -1; side <= 1; side += 2)
            {
                yield return new Bounds(new Vector3(side * (half + MastOut), 0.5f * (Beam + MastFrom), -Down), new Vector3(0.8f, Beam - MastFrom, 0.8f));
            }
        }

        // Low walls beside the calm pockets, bars on the open edges, masts below the deck, the fans with their poles and lamps, and the snow
        // huts. What the wind moves is made by WindMeshes, the deck by KeyFloor.
        private void Alley(AlleyPlan plan, Transform parent)
        {
            Transform pieces = Folder("Alley", parent);
            foreach (Stand piece in new[] { plan.Walls, plan.Edges, plan.Pylons, plan.Fans, plan.Lamps, plan.Streamers, plan.Huts }.SelectMany(list => list))
            {
                Put(piece.Prop, pieces, piece.At, piece.Turn);
            }

            foreach (Stand hut in plan.Huts)
            {
                Put(PropList.HutBalcony, pieces, hut.At, hut.Turn);
            }

            // The deck is narrow: both of its sides are always seen together. From Tumble Hill the whole alley lies in the picture.
            _batches.Merge("zone4-alley", pieces, AlleySquare, null, null, -0.5f * AlleySquare, PlainOf);
            int number = 0;
            foreach (IGrouping<int, (Matrix4x4 Place, Bounds Box)> stretch in AlleyShade(plan).GroupBy(shade => Mathf.FloorToInt(shade.Place.GetPosition().z / AlleySquare)))
            {
                number++;
                _batches.Shade("zone4-shade-" + number, parent, stretch, plan.Fans.Where(fan => Mathf.FloorToInt(fan.At.z / AlleySquare) == stretch.Key)
                    .Select(fan => (fan.Place * Matrix4x4.Translate(AlleyPlan.Hub), AlleyPlan.Ring, AlleyHoop)));
            }

            MeshRenderer painted = new SlopeShade(plan, _ground).Build(parent);
            _batches.ShowWithin(painted, SmallWithin);
            Debug.Log("[SpeedRunner] shadow of zone 4 on the slope: " + (painted.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3) + " triangles");
        }

        // Fade Bridge: the rows carry their own trays and lamps (KeyTray), for they fall with them. What stays is the island between the two
        // sections, with low walls, a snow hut for whoever steps in on the way, and a mast below it.
        private void Island(AreaId area, AreaData bridge, Transform parent)
        {
            Transform pieces = Folder("Island", parent);
            HutData[] huts = bridge.huts == null || bridge.huts.Length == 0 ? IslandHuts : bridge.huts;
            foreach (HutData hut in huts)
            {
                Stand stand = AlleyPlan.HutAt(hut, (m, u) => World(area, m, u));
                Put(stand.Prop, pieces, stand.At, stand.Turn);
                Put(PropList.HutBalcony, pieces, stand.At, stand.Turn);
            }

            for (int i = 1; i < bridge.parts.Length - 1; i++)
            {
                PartData part = bridge.parts[i];
                if (part.open)
                {
                    continue;
                }

                foreach (Stand wall in AlleyPlan.WallsRound(part, bridge.parts[i - 1].width, bridge.parts[i + 1].width, huts, (m, u) => World(area, m, u)))
                {
                    Put(wall.Prop, pieces, wall.At, wall.Turn);
                }

                Put(PropList.AlleyPylon, pieces, World(area, 0.5f * (part.m[0] + part.m[1]), 0f), 0f);
            }

            _batches.Merge("zone7-island", pieces, AlleySquare, null, null, -0.5f * AlleySquare, PlainOf);
        }

        // Gives the prefab of the plain copy of a model that stands in the scene, or null when it has none.
        private GameObject PlainOf(GameObject placed)
        {
            string plain = PropList.FarOf(PrefabUtility.GetCorrespondingObjectFromSource(placed).name);
            return plain == null || IsGrey(plain) ? null : Prefab(plain);
        }

        // The hall with its skylights, the gantries and the posts of the lamps. It throws no shadow: PressView tells the shaders where it is
        // dark. What moves is made by PressMeshes, the floor by KeyFloor.
        private void Presses(PressPlan plan, Transform parent)
        {
            Transform pieces = Folder("Hall", parent);
            foreach (Stand piece in new[] { plan.Bays, plan.Rests, plan.Gears, plan.Gantries, plan.Lamps.Select(lamp => lamp.Post), plan.Fronts }.SelectMany(list => list))
            {
                Put(piece.Prop, pieces, piece.At, piece.Turn);
            }

            _batches.Merge("zone5-hall", pieces, HallSquare, null, null, -0.5f * HallSquare);
        }

        // The frames of the lamps, the lips of the slots, the comb plates, the hatches and the houses. Rollers, lids and light are made by BeltMeshes, the
        // keys by KeyFloor.
        private void Belts(BeltPlan plan, Transform parent)
        {
            Vector3 start = World(AreaId.Zone6, 0f, 0f);
            Vector3 end = World(AreaId.Zone6, _course.LengthOf(AreaId.Zone6), 0f);
            Transform rails = Folder("Rails", parent);
            Sides(rails, start.z, end.z, 0.5f * _course.Data(AreaId.Zone6).width);
            _batches.Merge("zone6-rail", rails, RailSquare, _road.Lean, IsRoadRail);
            Transform pieces = Folder("Belts", parent);
            foreach (Stand piece in plan.Frames.Concat(plan.Lips).Concat(plan.Combs).Concat(plan.Hatches))
            {
                Put(piece.Prop, pieces, piece.At, piece.Turn);
            }

            _batches.Merge("zone6-belts", pieces, HallSquare, null, null, -0.5f * HallSquare);
            Transform houses = Folder("Houses", parent);
            foreach (Stand house in plan.Shops)
            {
                Put(house.Prop, houses, house.At, house.Turn);
            }

            _batches.Merge("zone6-houses", houses, StreetSquare, null, null, -0.5f * StreetSquare, PlainOf);
        }

        // The portals, the low walls, the bars on the edges, the masts, the cases of the floor lamps and the snow huts. The arms, their light
        // and the shades are made by SwingMeshes, the keys by KeyFloor.
        private void Swings(SwingPlan plan, Transform parent)
        {
            Transform pieces = Folder("Yard", parent);
            foreach (Stand piece in new[] { plan.Frames, plan.Walls, plan.Edges, plan.Pylons, plan.Lamps.Select(lamp => lamp.Case), plan.Huts }.SelectMany(list => list))
            {
                Put(piece.Prop, pieces, piece.At, piece.Turn);
            }

            foreach (Stand hut in plan.Huts)
            {
                Put(PropList.HutBalcony, pieces, hut.At, hut.Turn);
            }

            _batches.Merge("zone8-yard", pieces, YardSquare, null, null, -0.5f * YardSquare, PlainOf);
        }

        // The road of zone 9 with everything that stands on it: its own pieces and those of the four beats. It climbs, so all of them stand on a
        // level road until they are put together. What moves and shines is made by the meshes of the dangers and by GrandMeshes, the keys and
        // the trays that fall by KeyFloor.
        private void Grand(GrandPlan plan, Transform parent)
        {
            Transform pieces = Folder("Road", parent);
            foreach (Stand piece in new[]
            {
                plan.Posts, plan.Walls, plan.RoadLamps, plan.Pylons, new[] { plan.Launcher },
                plan.Wind.Fans, plan.Wind.Lamps, plan.Wind.Streamers,
                plan.Presses.Gantries, plan.Presses.Lamps.Select(lamp => lamp.Post),
                plan.Belts.Frames, plan.Belts.Lips, plan.Belts.Combs, plan.Belts.Hatches,
                plan.Swings.Frames, plan.Swings.Edges, plan.Swings.Lamps.Select(lamp => lamp.Case)
            }.SelectMany(list => list))
            {
                Put(piece.Prop, pieces, piece.At - (_road.At(piece.At.z) * Vector3.up), piece.Turn);
            }

            _batches.Merge("zone9-road", pieces, YardSquare, _road.Lean, null, -0.5f * YardSquare, PlainOf, IsUpright);
        }

        // The end of the road: the gate of two great beacons with its banner, low walls, and the Crown with its Medal. The lights of the Crown
        // wear a material of their own, dark until somebody lights them.
        private void Crown(GrandPlan plan, Transform parent)
        {
            Transform pieces = Folder("Finish", parent);
            foreach (Stand wall in plan.CrownWalls)
            {
                Put(wall.Prop, pieces, wall.At, wall.Turn);
            }

            foreach (Stand post in plan.FinishPosts)
            {
                Put(post.Prop, pieces, post.At, post.Turn, GrandPlan.FinishSize);
            }

            Put(plan.Banner.Prop, pieces, plan.Banner.At, plan.Banner.Turn);
            Put(plan.Medal.Prop, pieces, plan.Medal.At, plan.Medal.Turn, GrandPlan.MedalSize);
            _batches.Merge("crown-finish", pieces, PlazaSquare, null, null, -0.5f * PlazaSquare, PlainOf);

            Transform crown = Put(plan.Crown.Prop, Folder(CrownName, parent), plan.Crown.At, plan.Crown.Turn);
            MeshRenderer lights = crown.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(part => part.name == PropList.CrownLights);
            if (lights != null)
            {
                lights.sharedMaterial = PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.CrownLights));
            }
            else if (!IsGrey(plan.Crown.Prop))
            {
                throw new InvalidOperationException(plan.Crown.Prop + " has no part " + PropList.CrownLights);
            }

            Put(plan.Beam.Prop, Folder(BeamName, parent), plan.Beam.At, plan.Beam.Turn).GetComponentInChildren<MeshRenderer>(true).enabled = false;
        }

        // The low walls, the masts of the fans and the huts as boxes inside the models: one that sticks out would draw grey spots on its own
        // model. The rings of the fans on the sunny side draw the round shadows on the deck; SceneryBatches makes them.
        private static IEnumerable<(Matrix4x4 Place, Bounds Box)> AlleyShade(AlleyPlan plan)
        {
            const float Mast = 0.31f, MastHigh = 3f, Down = 3f, Wall = 0.8f, Hut = 1.3f, HutHigh = 1.25f, Dome = 0.9f, DomeHigh = 2f;
            foreach (Stand wall in plan.Walls)
            {
                yield return (wall.Place, new Bounds(new Vector3(0f, 0.5f * Wall, -0.3f), new Vector3(AlleyPlan.Piece, Wall, 0.4f)));
            }

            foreach (Stand hut in plan.Huts)
            {
                yield return (hut.Place, new Bounds(new Vector3(0f, 0.5f * HutHigh, 0f), new Vector3(Hut, HutHigh, Hut)));
                yield return (hut.Place, new Bounds(new Vector3(0f, 0.5f * (HutHigh + DomeHigh), 0f), new Vector3(Dome, DomeHigh - HutHigh, Dome)));
            }

            foreach (Stand fan in plan.Fans)
            {
                yield return (fan.Place, new Bounds(new Vector3(0f, 0.5f * (MastHigh - Down), 0f), new Vector3(Mast, MastHigh + Down, Mast)));
            }
        }

        // The gate of planks and the sentence on its board, which stays an object of its own: the interface writes it. The planks are put
        // together with the rails, and so they stand on a level road until then.
        private void Shut(Transform parent, Transform planks, Vector3 at, float width)
        {
            Put(PropList.ClosedGate, planks, new Vector3(at.x, 0f, at.z), FacesRunner).localScale = new Vector3(width, 1f, 1f);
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
        // the post that closes the other end. No piece lies across the foot or the crest of the ramp. All rails stand at the height of a
        // level road until they are put together: then RoadSlope.Lean lifts them.
        private void Sides(Transform parent, float fromZ, float toZ, float half)
        {
            List<float> places = _road.Straight(fromZ, toZ).SelectMany(piece => Spread(piece.From, piece.To, RoadRailLength)).ToList();
            for (int i = 0; i < places.Count; i++)
            {
                Put(PieceOf(i), parent, new Vector3(half + RailOut, 0f, places[i]), 270f);
                Put(PieceOf(i), parent, new Vector3(-half - RailOut, 0f, places[i]), 90f);
            }

            Put(PropList.RoadRailEnd, parent, new Vector3(half + RailOut, 0f, fromZ), 270f);
            Put(PropList.RoadRailEnd, parent, new Vector3(-half - RailOut, 0f, toZ), 90f);
        }

        // A zone is wider than the plazas at its two ends.
        private void Ends(Transform parent, float z, float half)
        {
            float narrow = 0.5f * _course.Data(AreaId.Plaza1).width;
            RailAcross(parent, -half, -narrow, z);
            RailAcross(parent, narrow, half, z);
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

                // The horizon goes with the camera, so nothing of it ever comes nearer.
                _batches.Make(batch.Key, parent, batch.Select(thing => (Prefab(thing.model), StandOf(thing), PaintOf(thing))), false, area == FarArea ? null : IsPine);
                if (batch.First().shadow != 0)
                {
                    _batches.Shade(batch.Key + "-shade", parent, batch.Select(thing => (Prefab(thing.model), StandOf(thing), IsPine(Prefab(thing.model)))));
                }

                Count += batch.Count();
            }
        }

        // The town of a zone or plaza has the district of the zone. Beside zone 9 the layout names each stretch after a district, for its beacons
        // light them one by one (OverdriveSigns).
        private static int DistrictOf(BackdropObject thing)
        {
            int stretch = Array.FindIndex(GrandStretches, start => thing.batch.StartsWith(start, StringComparison.Ordinal));
            return stretch >= 0 ? stretch + 2 : DistrictLight.DistrictOf(Road.NumberOf((AreaId)Enum.Parse(typeof(AreaId), thing.area, true)));
        }

        // Each plaza belongs to the district of the zone before it. The blocks of the first district light up from the hall outwards: its fog
        // hides what lies behind it. Each other district lights up as a whole.
        private void ShareLights(AreaData hall)
        {
            if (_town == null)
            {
                return;
            }

            ILookup<int, BackdropObject> districts = _town.objects.Where(thing => thing.area != FarArea && thing.model.StartsWith(BlockModels, StringComparison.Ordinal))
                .ToLookup(DistrictOf);
            foreach (IGrouping<int, BackdropObject> district in districts.Where(group => group.Key > 1))
            {
                foreach (BackdropObject block in district)
                {
                    _lightStep.Add(block, DistrictLight.StepOf(district.Key));
                }
            }

            BackdropObject[] blocks = districts[1].ToArray();
            var middle = new Vector2(hall.deck.centre[0], hall.deck.centre[1]);
            float sight = LightMood.Of(_palette, hall).FogTo;
            int[] steps = DistrictLight.StepsOf(blocks.Select(block => Vector2.Distance(middle, new Vector2(block.x, block.z))).ToArray(), sight);
            for (int i = 0; i < blocks.Length; i++)
            {
                _lightStep.Add(blocks[i], steps[i]);
            }
        }

        // Writes the step of a block into the colour of its windows, see DistrictLight, gives the clouds beside zone 4 the colour of its sun and
        // those under zone 7 the blue of its hour, and dyes what stands in the night. Null for everything else, which keeps its colours.
        private Func<Vector3, Color32, Color32> PaintOf(BackdropObject thing)
        {
            bool cloud = thing.model.StartsWith(CloudModels, StringComparison.Ordinal);
            Color32 white = _palette.Colour("white"), dye = white;
            if (cloud && (thing.area == GoldenArea || thing.area == DuskArea || thing.area == DuskPlaza))
            {
                dye = _palette.Colour(thing.area == GoldenArea ? GoldenCloud : DuskCloud);
            }

            float night = NightAt(thing, cloud);
            string dark = NightDyes.FirstOrDefault(entry => thing.model.StartsWith(entry.Models, StringComparison.Ordinal)).Dye;
            if (night > 0f && dark != null)
            {
                dye = Hex.Mix(cloud ? _palette.Colour(DuskCloud) : dye, _palette.Colour(dark), night);
            }

            bool lights = _lightStep.TryGetValue(thing, out int step);
            bool dyed = !dye.Equals(white);
            if (!lights && !dyed)
            {
                return null;
            }

            return (_, colour) =>
            {
                // A dark window is dyed like its house. Its step stays readable: the shader asks for the alpha alone.
                bool glows = colour.a == LitWindow.a && Near(colour, LitWindow);
                if (lights && (glows || (colour.a == DarkWindow.a && Near(colour, DarkWindow))))
                {
                    colour.a = DistrictLight.AlphaOf(step, glows);
                }

                return dyed && colour.a >= HalfLit ? Hex.Times(colour, dye) : colour;
            };
        }

        // 0 by day, 1 where the night has fallen. The horizon belongs to the day; AreaStreamer takes it away before the bridge.
        private float NightAt(BackdropObject thing, bool cloud)
        {
            if (thing.area == FarArea || (AreaId)Enum.Parse(typeof(AreaId), thing.area, true) < AreaId.Zone7)
            {
                return 0f;
            }

            float into = (thing.z - _course.ToWorld(AreaId.Plaza7, 0f, 0f).Z) / NightFall;
            return Mathf.SmoothStep(0f, 1f, cloud ? into : into + 1f);
        }

        // A prefab is named like its model.
        private static bool IsPine(GameObject prefab)
        {
            return PineModels.Any(start => prefab.name.StartsWith(start, StringComparison.Ordinal));
        }

        private static bool IsUpright(GameObject placed)
        {
            return Uprights.Contains(PrefabUtility.GetCorrespondingObjectFromSource(placed).name);
        }

        private static bool IsRoadRail(GameObject placed)
        {
            return RoadRails.Contains(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(placed));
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
