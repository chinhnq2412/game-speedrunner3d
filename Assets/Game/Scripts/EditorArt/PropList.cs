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
        public const string Gate = "gate", SignHall = "sign-gate-1", SignGo = "sign-gate-2", SignHill = "sign-gate-3", SignClear = "sign-gate-clear", BankColumn = "mark-bank-column",
            Medal = "medal", RoadRailA = "road-rail-a", RoadRailB = "road-rail-b", RoadRailEnd = "road-rail-end", FencePanel = "fence-panel",
            GoalPost = "goal-post", ClosedGate = "closed-gate";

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
            new PropPart(SignGo, 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(SignHill, 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(SignClear, 40, new Vector3(2f, 0.8f, 0.1f), new Vector3(0f, 5.85f, 0.75f)),
            new PropPart(BankColumn, 48, new Vector3(0.4f, 4.6f, 0.4f)),
            new PropPart(Medal, 220, new Vector3(0.7f, 0.7f, 0.1f), Vector3.zero),
            new PropPart(RoadRailA, 120, new Vector3(3f, 1.1f, 0.3f)),
            new PropPart(RoadRailB, 120, new Vector3(3f, 1.1f, 0.3f)),
            new PropPart(RoadRailEnd, 120, new Vector3(0.3f, 1.2f, 0.3f)),
            new PropPart(FencePanel, 124, new Vector3(4f, 2.6f, 0.6f)),
            new PropPart(GoalPost, 52, new Vector3(0.5f, 3.2f, 0.5f)),
            new PropPart(ClosedGate, 300, new Vector3(10f, 2.6f, 0.6f))
        };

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
        /// <summary>hall, zone1, plaza1, zone2, plaza2, or far for the horizon; the batch; and the model.</summary>
        public string area, batch, model;

        /// <summary>World metres of the pivot, degrees round Y, and size.</summary>
        public float x, y, z, turn, scale;

        /// <summary>1: z counts from the camera. 1: stands on the snow. 1: throws a real-time shadow.</summary>
        public int follow, ground, shadow;

        /// <summary>Metres that it stands below the snow.</summary>
        public float sink;
    }
}
