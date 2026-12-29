using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Every model that stands in the world, with its limit of triangles and its size for the grey box that stands in while it is
    /// missing. The props of the hall and the road are listed here as in README-props.md of the art lane; those of the town come
    /// from backdrop.json, which also says where they stand.
    /// </summary>
    public static class PropList
    {
        /// <summary>Town, trees, lamps, hills and clouds with their places.</summary>
        public const string BackdropPath = ArtFiles.DataFolder + "/backdrop.json";

        /// <summary>Names of the models of the hall.</summary>
        public const string SpinRing = "spin-ring", ShoeStand = "shoe-stand", SignStand = "sign-stand", ZoneBoard = "zone-board", RailA = "hall-rail-a",
            RailB = "hall-rail-b", RailPost = "hall-rail-post", RailAlcove = "hall-rail-alcove", TrailKiosk = "trail-kiosk", Dynamo = "dynamo",
            HeadStartGate = "head-start-gate", HeadStartCurtain = "mark-head-start-curtain", Shoe = "shoe";

        /// <summary>Names of the models of the road. The bodies of the islands and the plaza are not here: KeyFloor builds them.</summary>
        public const string Gate = "gate", SignHall = "sign-gate-1", SignClear = "sign-gate-clear", BankColumn = "mark-bank-column",
            Medal = "medal", RoadRailA = "road-rail-a", RoadRailB = "road-rail-b", RoadRailEnd = "road-rail-end", FencePanel = "fence-panel",
            GoalPost = "goal-post", ClosedGate = "closed-gate";

        /// <summary>Names of the models of zone 3. One gantry holds the tyres at the crest and pulls them up again further down.</summary>
        public const string Shelter = "hill-shelter", Launcher = "tyre-launcher", Tyre = "tumble-tyre";

        /// <summary>Names of the models of zone 4. The blades and the bands of the streamers turn and fly: WindMeshes puts them together.</summary>
        public const string AlleyWallA = "alley-wall-a", AlleyWallB = "alley-wall-b", AlleyEdge = "alley-edge", AlleyPylon = "alley-pylon", WindFan = "wind-fan",
            WindBlades = "wind-fan-blades", WindStreamer = "wind-streamer", WindBand = "wind-streamer-band";

        /// <summary>The post of a timing lamp, and the snow hut from which a co-player steps, with its balcony. More than one zone has them.</summary>
        public const string BeatLamp = "beat-lamp", SnowHut = "snow-hut", HutBalcony = "hut-balcony";

        /// <summary>Names of the models of zone 6 that belong to its belts: the frame with the lamps, the roller, the lips of its slot, the comb plate, the hatch in a rest and its lid.</summary>
        public const string BeltFrame = "belt-frame", BeltRoller = "belt-roller", BeltLip = "belt-lip", BeltComb = "belt-comb", BeltHatch = "belt-hatch", BeltLid = "belt-lid";

        /// <summary>Houses of Belt Town, in the order in which they stand; each has a plain copy.</summary>
        public static readonly string[] TownShops = { "town-shop-a", "town-shop-b", "town-shop-c", "town-shop-d", "town-shop-e" };

        /// <summary>Widths of the houses in metres.</summary>
        public static readonly float[] TownShopWide = { 7f, 6f, 8f, 6.4f, 7.4f };

        /// <summary>End of the name of a plain copy, which SceneryBatches shows instead of the model when it is far away.</summary>
        public const string FarEnd = "-far";

        /// <summary>Names of the models of zone 5. What moves is put together by PressMeshes: the heads with their pistons, the tabs beside them.</summary>
        public const string PressHead = "press-head", PressPiston = "press-piston", PressTab = "press-tab", PressShutter = "press-shutter", PressGantry = "press-gantry",
            HallBay = "hall-bay", HallRest = "hall-rest", HallGears = "hall-gears", HallFront = "hall-front", HallShaft = "mark-hall-shaft";

        /// <summary>Names of the models of zone 8: the portal, a bolster on its arms with the pivot in the axle, the case of a lamp in the floor. The arms
        /// turn: SwingMeshes puts them together.</summary>
        public const string SwingPortal = "swing-portal", SwingBolster = "swing-bolster", FloorLamp = "floor-lamp";

        /// <summary>
        /// Names of the models of zone 9 and the Crown: a beacon, whose lit face GrandPlan places, a lamp of the chase road, Klonk's snowball with
        /// the pivot in its middle, the banner over the finish, the Crown with its steps, and the beam over its great lamp. The parts of the Crown
        /// that light up are an object of their own, see <see cref="CrownLights"/>.
        /// </summary>
        public const string Beacon = "beacon", GrandLamp = "grand-lamp", Snowball = "snowball", FinishBanner = "finish-banner", CrownNear = "crown-near",
            CrownBeam = "mark-crown-beam";

        /// <summary>Name of the object in <see cref="CrownNear"/> that holds its rings, points, great lamp and edges of the steps: _Glow of its material switches them.</summary>
        public const string CrownLights = "crown-near-lights";

        /// <summary>Snow drift in which Tavi arrives, and the lump of snow on the helmet.</summary>
        public const string Drift = "snow-drift-m", Cap = "snow-drift-s";

        /// <summary>Models of the hall and the road.</summary>
        public static readonly IReadOnlyList<PropPart> Course = new[]
        {
            new PropPart(SpinRing, 800, new Vector3(1.2f, 3f, 2.9f)),
            new PropPart(ShoeStand, 300, new Vector3(1.6f, 1.2f, 1.6f)),
            new PropPart(SignStand, 300, new Vector3(0.6f, 0.3f, 0.1f), new Vector3(0f, 0.6f, 0.8f)),
            new PropPart(Shoe, 250, new Vector3(0.2f, 0.2f, 0.4f)),
            new PropPart(ZoneBoard, 250, new Vector3(3f, 2.6f, 0.4f)),
            new PropPart(RailA, 120, new Vector3(3.15f, 1.1f, 0.3f)),
            new PropPart(RailB, 120, new Vector3(3.15f, 1.1f, 0.3f)),
            new PropPart(RailPost, 40, new Vector3(0.3f, 1.2f, 0.3f)),
            new PropPart(RailAlcove, 480, new Vector3(6.8f, 1.1f, 0.3f)),
            new PropPart(TrailKiosk, 600, new Vector3(3f, 2.8f, 2f)),
            new PropPart(Dynamo, 700, new Vector3(2.6f, 2.8f, 2.6f)),
            new PropPart(HeadStartGate, 300, new Vector3(3f, 3.2f, 0.4f)),
            new PropPart(HeadStartCurtain, 300, new Vector3(2.2f, 2.4f, 0.1f)),
            new PropPart(Gate, 500, new Vector3(8.5f, 1.6f, 1.4f), new Vector3(0f, 5.85f, 0f)),
            new PropPart(SignHall, 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(SignOf(2), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(SignOf(3), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(SignClear, 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(BankColumn, 48, new Vector3(0.4f, 4.6f, 0.4f)),
            new PropPart(Medal, 220, new Vector3(0.7f, 0.7f, 0.1f), Vector3.zero),
            new PropPart(RoadRailA, 120, new Vector3(3f, 1.1f, 0.3f)),
            new PropPart(RoadRailB, 120, new Vector3(3f, 1.1f, 0.3f)),
            new PropPart(RoadRailEnd, 120, new Vector3(0.3f, 1.2f, 0.3f)),
            new PropPart(FencePanel, 124, new Vector3(4f, 2.6f, 0.6f)),
            new PropPart(GoalPost, 52, new Vector3(0.5f, 3.2f, 0.5f)),
            new PropPart(ClosedGate, 300, new Vector3(10f, 2.6f, 0.6f)),
            new PropPart(SignOf(4), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(Shelter, 250, new Vector3(5f, 3.2f, 6f)),
            new PropPart(Launcher, 500, new Vector3(30f, 1.4f, 1.6f), new Vector3(0f, 9.2f, 0f)),
            new PropPart(Tyre, 600, new Vector3(4.4f, 3.8f, 3.8f), Vector3.zero, true),
            new PropPart(SignOf(5), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(AlleyWallA, 70, new Vector3(2f, 1f, 0.5f), new Vector3(0f, 0.5f, -0.3f)),
            new PropPart(AlleyWallB, 70, new Vector3(2f, 1f, 0.5f), new Vector3(0f, 0.5f, -0.3f)),
            new PropPart(AlleyEdge, 40, new Vector3(2f, 0.16f, 0.26f), new Vector3(0f, -0.14f, -0.15f)),
            new PropPart(AlleyPylon, 60, new Vector3(5f, 13f, 0.5f), new Vector3(0f, -7.5f, 0f)),
            new PropPart(WindFan, 230, new Vector3(0.5f, 13.8f, 0.5f), new Vector3(0f, -2.1f, 0f)),
            new PropPart(WindBlades, 70, new Vector3(3f, 0.6f, 0.1f), Vector3.zero),
            new PropPart(BeatLamp, 60, new Vector3(0.2f, 3.4f, 0.2f)),
            new PropPart(WindStreamer, 40, new Vector3(0.14f, 3.2f, 0.14f)),
            new PropPart(WindBand, 60, new Vector3(2.4f, 0.3f, 0.02f), new Vector3(-1.2f, 2.95f, 0f)),
            new PropPart(SnowHut, 250, new Vector3(2f, 2.4f, 2f)),
            new PropPart(HutBalcony, 60, new Vector3(2.6f, 0.3f, 2.6f), new Vector3(0f, -0.15f, 0f)),
            new PropPart(AlleyWallA + FarEnd, 10, new Vector3(2f, 1f, 0.5f), new Vector3(0f, 0.5f, -0.3f)),
            new PropPart(AlleyEdge + FarEnd, 8, new Vector3(2f, 0.02f, 0.26f), new Vector3(0f, -0.07f, -0.15f)),
            new PropPart(AlleyPylon + FarEnd, 16, new Vector3(5f, 13f, 0.5f), new Vector3(0f, -7.5f, 0f)),
            new PropPart(WindFan + FarEnd, 84, new Vector3(0.5f, 13.8f, 0.5f), new Vector3(0f, -2.1f, 0f)),
            new PropPart(BeatLamp + FarEnd, 16, new Vector3(0.2f, 3.4f, 0.2f)),
            new PropPart(WindStreamer + FarEnd, 14, new Vector3(0.14f, 3.2f, 0.14f)),
            new PropPart(SnowHut + FarEnd, 56, new Vector3(2f, 2.4f, 2f)),
            new PropPart(SignOf(6), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(PressHead, 300, new Vector3(11.2f, 2.95f, 9.75f)),
            new PropPart(PressPiston, 80, new Vector3(1.84f, 7.5f, 1.84f), new Vector3(0f, 6.54f, 0f)),
            new PropPart(PressTab, 24, new Vector3(0.76f, 0.88f, 0.05f)),
            new PropPart(PressShutter, 100, new Vector3(12f, 1.2f, 0.36f)),
            new PropPart(PressGantry, 200, new Vector3(14f, 1f, 9.6f), new Vector3(0f, 10.3f, 0f)),
            new PropPart(HallBay, 300, new Vector3(14.4f, 0.4f, 20f), new Vector3(0f, 11.4f, 0f)),
            new PropPart(HallRest, 300, new Vector3(2f, 11.2f, 16f), new Vector3(-7.4f, 5.6f, 0f)),
            new PropPart(HallGears, 360, new Vector3(8.9f, 5.8f, 0.6f), new Vector3(0f, 5f, 0.3f)),
            new PropPart(HallFront, 260, new Vector3(17f, 4.4f, 0.8f), new Vector3(0f, 9.8f, -0.4f)),
            new PropPart(HallShaft, 12, new Vector3(9.4f, 11.3f, 9.2f), new Vector3(0f, 5.7f, 0f), false),
            new PropPart(SignOf(7), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(BeltFrame, 270, new Vector3(14.6f, 0.9f, 0.7f), new Vector3(0f, 5.95f, 0f)),
            new PropPart(BeltRoller, 300, new Vector3(11.6f, 1.24f, 1.24f), Vector3.zero),
            new PropPart(BeltLip, 60, new Vector3(12f, 0.1f, 0.4f), new Vector3(0f, -0.03f, 0f)),
            new PropPart(BeltComb, 60, new Vector3(12f, 0.1f, 1f), new Vector3(0f, -0.03f, 0f)),
            new PropPart(BeltHatch, 40, new Vector3(1.7f, 0.06f, 1.7f), Vector3.zero), new PropPart(BeltLid, 40, new Vector3(1.28f, 0.03f, 1.28f), new Vector3(0f, 0.045f, 0.64f)),
            new PropPart(TownShops[0], 170, new Vector3(7f, 7.2f, 3.2f), new Vector3(0f, 3.6f, -1.6f)),
            new PropPart(TownShops[0] + FarEnd, 40, new Vector3(7f, 7.2f, 3.2f), new Vector3(0f, 3.6f, -1.6f)),
            new PropPart(TownShops[1], 170, new Vector3(6f, 10.4f, 3.2f), new Vector3(0f, 5.2f, -1.6f)),
            new PropPart(TownShops[1] + FarEnd, 40, new Vector3(6f, 10.4f, 3.2f), new Vector3(0f, 5.2f, -1.6f)),
            new PropPart(TownShops[2], 170, new Vector3(8f, 8.4f, 3.2f), new Vector3(0f, 4.2f, -1.6f)),
            new PropPart(TownShops[2] + FarEnd, 40, new Vector3(8f, 8.4f, 3.2f), new Vector3(0f, 4.2f, -1.6f)),
            new PropPart(TownShops[3], 170, new Vector3(6.4f, 12.2f, 3.2f), new Vector3(0f, 6.1f, -1.6f)),
            new PropPart(TownShops[3] + FarEnd, 40, new Vector3(6.4f, 12.2f, 3.2f), new Vector3(0f, 6.1f, -1.6f)),
            new PropPart(TownShops[4], 170, new Vector3(7.4f, 9.4f, 3.2f), new Vector3(0f, 4.7f, -1.6f)),
            new PropPart(TownShops[4] + FarEnd, 40, new Vector3(7.4f, 9.4f, 3.2f), new Vector3(0f, 4.7f, -1.6f)),
            new PropPart(SignOf(8), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(SwingPortal, 400, new Vector3(22.8f, 31f, 1.9f), new Vector3(0f, -0.9f, 0f)),
            new PropPart(SwingPortal + FarEnd, 40, new Vector3(22.8f, 31f, 1.9f), new Vector3(0f, -0.9f, 0f)),
            new PropPart(SwingBolster, 300, new Vector3(1.9f, 13.4f, 6f), new Vector3(0f, -6.25f, 0f)),
            new PropPart(FloorLamp, 70, new Vector3(1.19f, 0.3f, 1.06f), new Vector3(-0.065f, -0.05f, 0f)),
            new PropPart(FloorLamp + FarEnd, 8, new Vector3(1.18f, 0.15f, 1.04f), new Vector3(-0.07f, 0.028f, 0f)),
            new PropPart(SignOf(9), 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(Beacon, 350, new Vector3(1.9f, 14.55f, 1.9f), new Vector3(0f, -2.73f, 0f)),
            new PropPart(Beacon + FarEnd, 40, new Vector3(1.56f, 14.52f, 1.34f), new Vector3(0f, -2.74f, 0f)),
            new PropPart(GrandLamp, 60, new Vector3(0.75f, 3.75f, 0.75f), new Vector3(0f, 0.98f, 0f)),
            new PropPart(GrandLamp + FarEnd, 14, new Vector3(0.84f, 3.75f, 0.19f), new Vector3(0f, 0.98f, 0f)),
            new PropPart(Snowball, 80, new Vector3(2.5f, 2.6f, 2.48f), Vector3.zero),
            new PropPart(FinishBanner, 160, new Vector3(15.42f, 2.56f, 0.24f), new Vector3(0f, 5.98f, 0f)),
            new PropPart(CrownNear, 1500, new Vector3(23.22f, 37.56f, 19.57f), new Vector3(0f, 11.78f, -9.8f)),
            new PropPart(CrownBeam, 64, new Vector3(19.2f, 64.64f, 19.2f), new Vector3(0f, 60.48f, -11.7f))
        };

        /// <summary>Gives the name of the plain copy of a model of the road.</summary>
        /// <param name="prop">Name of the model.</param>
        /// <returns>The name, or null when it has none. Both pieces of low wall share one: from far their snow looks the same.</returns>
        public static string FarOf(string prop)
        {
            string far = (prop == AlleyWallB ? AlleyWallA : prop) + FarEnd;
            foreach (PropPart part in Course)
            {
                if (part.Name == far)
                {
                    return far;
                }
            }

            return null;
        }

        /// <summary>Gives the name of the model with the number and the name of a zone, for the gate before it.</summary>
        /// <param name="zone">1 to 9.</param>
        /// <returns>The name.</returns>
        public static string SignOf(int zone)
        {
            return "sign-gate-" + zone;
        }

        /// <summary>Reads the places of the town.</summary>
        /// <returns>The file, or null while the art lane has not delivered it.</returns>
        /// <exception cref="InvalidDataException">The file names a model that it does not list.</exception>
        public static BackdropFile ReadBackdrop()
        {
            if (!File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName, BackdropPath)))
            {
                return null;
            }

            BackdropFile file = ArtFiles.Read<BackdropFile>(BackdropPath);
            if (file.models == null || file.objects == null || file.models.Length == 0)
            {
                throw new InvalidDataException(BackdropPath + " lists nothing");
            }

            foreach (BackdropObject thing in file.objects)
            {
                if (!Array.Exists(file.models, model => model.id == thing.model) || thing.scale <= 0f || string.IsNullOrEmpty(thing.batch))
                {
                    throw new InvalidDataException(BackdropPath + ": " + thing.model + " in " + thing.area + " is not listed, or has no size or no batch");
                }

                BackdropObject first = Array.Find(file.objects, other => other.batch == thing.batch);
                if (first.area != thing.area || first.shadow != thing.shadow || first.follow != thing.follow)
                {
                    throw new InvalidDataException(BackdropPath + ": the batch " + thing.batch + " mixes areas, shadows or the horizon");
                }
            }

            return file;
        }

        /// <summary>Gives every prop of the build, those of the town too.</summary>
        /// <returns>The entries.</returns>
        public static List<PropPart> All()
        {
            var all = new List<PropPart>(Course);
            BackdropFile town = ReadBackdrop();
            if (town != null)
            {
                foreach (BackdropModel model in town.models)
                {
                    all.Add(new PropPart(model.id, model.triangles, new Vector3(2f, 4f, 2f), null, model.shadow != 0));
                }
            }

            return all;
        }
    }

    /// <summary>What the builder has to know of a prop before its model is there.</summary>
    public sealed class PropPart
    {
        /// <summary>Creates an entry.</summary>
        /// <param name="name">Name of the model file without its ending.</param>
        /// <param name="budget">Most triangles.</param>
        /// <param name="size">Size in metres: right, up, along.</param>
        /// <param name="middle">Middle of the box from the pivot; without it the pivot is in the middle of the lower face.</param>
        /// <param name="shadow">Whether it throws a real-time shadow.</param>
        public PropPart(string name, int budget, Vector3 size, Vector3? middle = null, bool shadow = false)
        {
            Name = name;
            Budget = budget;
            Size = size;
            Middle = middle ?? new Vector3(0f, 0.5f * size.y, 0f);
            Shadow = shadow;
        }

        /// <summary>Name of the model file and of the prefab.</summary>
        public string Name { get; }

        /// <summary>Most triangles.</summary>
        public int Budget { get; }

        /// <summary>Size in metres.</summary>
        public Vector3 Size { get; }

        /// <summary>Middle of the box from the pivot.</summary>
        public Vector3 Middle { get; }

        /// <summary>Whether it throws a real-time shadow.</summary>
        public bool Shadow { get; }

        /// <summary>Material by the start of the name, or null for the one of the import rules.</summary>
        public string Material => Name.StartsWith("sign-", StringComparison.Ordinal) ? MaterialBuilder.Sign
            : Name == PropList.BankColumn ? MaterialBuilder.MarkLight
            : Name == PropList.CrownBeam ? MaterialBuilder.CrownBeam
            : Name.StartsWith("mark-", StringComparison.Ordinal) ? MaterialBuilder.MarkFlat : null;
    }

    /// <summary>backdrop.json: what stands around the road.</summary>
    [Serializable]
    public sealed class BackdropFile
    {
        /// <summary>Name and version of the format.</summary>
        public string schema;

        /// <summary>The models.</summary>
        public BackdropModel[] models;

        /// <summary>The objects.</summary>
        public BackdropObject[] objects;
    }

    /// <summary>A model of the town.</summary>
    [Serializable]
    public sealed class BackdropModel
    {
        /// <summary>Name of the model file without its ending.</summary>
        public string id;

        /// <summary>Its triangles, and 1 when it casts a shadow.</summary>
        public int triangles, shadow;
    }

    /// <summary>One object of the town.</summary>
    [Serializable]
    public sealed class BackdropObject
    {
        /// <summary>Id of the area (hall, zone1, plaza1 and so on up to the last one that is built) or far for the horizon; the batch; and the model.</summary>
        public string area, batch, model;

        /// <summary>World metres of the pivot, degrees round Y, and size.</summary>
        public float x, y, z, turn, scale;

        /// <summary>1: z counts from the camera. 1: stands on the snow. 1: throws a real-time shadow.</summary>
        public int follow, ground, shadow;

        /// <summary>Metres that it stands below the snow.</summary>
        public float sink;
    }
}
