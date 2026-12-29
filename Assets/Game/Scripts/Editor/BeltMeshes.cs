using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Makes what moves and shines on the belts of a zone, and the view that shows it: the rollers, the lids of the hatches, and one mesh with the faces of the
    /// lamps and the lines of light along the belts. The shader SR/Lamp says what the numbers in this mesh mean. The keys belong to the floor.
    /// </summary>
    internal sealed class BeltMeshes
    {
        // A zone with several dangers has other lamps, too.
        private const string LampBatch = "-lamp-faces", BeltLampBatch = "-belt-lamp-faces";

        // Radius of a lamp over a belt, width and height of a line of light, and metres after which it gets new points: the fog is counted there.
        private const float FaceRadius = 0.5f, LineWide = 0.12f, LineHigh = 0.02f, LineStep = 8f;

        private readonly BeltPlan _plan;
        private readonly string _lampName;
        private readonly Color32 _white;

        /// <summary>Creates the maker.</summary>
        /// <param name="plan">Where everything lies.</param>
        /// <param name="palette">All colours.</param>
        public BeltMeshes(BeltPlan plan, PaletteData palette)
        {
            _plan = plan;
            _lampName = plan.Area.ToString().ToLowerInvariant() + (plan.Shops.Count > 0 ? LampBatch : BeltLampBatch);
            _white = palette.Colour("white");
        }

        /// <summary>Names of the models that are not there yet. A box turns in their place.</summary>
        public SortedSet<string> Missing { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The lamps and the lines, which nobody sees from far away.</summary>
        public List<Renderer> Small { get; } = new List<Renderer>();

        /// <summary>Makes the meshes and the view.</summary>
        /// <param name="parent">Root of the zone, at the origin of the world.</param>
        /// <returns>The view. The game gives it the clock.</returns>
        public BeltView Build(Transform parent)
        {
            Transform root = new GameObject("Belts").transform;
            root.SetParent(parent, false);
            MeshRenderer faces = WindMeshes.Show("Lamps and lines", root, Faces(), MaterialBuilder.Lamp);
            Small.Add(faces);
            LampFaces lamps = faces.gameObject.AddComponent<LampFaces>();
            lamps.Configure(faces);

            var rollers = new List<Transform>();
            foreach (Vector3 axle in _plan.Rollers)
            {
                rollers.Add(Put(new Stand(PropList.BeltRoller, axle, 0f), root));
            }

            var lids = new List<Transform>();
            foreach (Stand lid in _plan.Lids)
            {
                Transform put = Put(lid, root);
                put.rotation = _plan.LeanAt(lid.At) * put.rotation;
                lids.Add(put);
                Small.AddRange(put.GetComponentsInChildren<MeshRenderer>());
            }

            BeltView view = root.gameObject.AddComponent<BeltView>();
            view.Configure(Road.NumberOf(_plan.Area), lamps, rollers.ToArray(), lids.ToArray());
            return view;
        }

        private Transform Put(Stand piece, Transform parent)
        {
            var put = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(piece.Prop)), parent);
            put.transform.SetPositionAndRotation(piece.At, Quaternion.Euler(0f, piece.Turn, 0f));
            foreach (MeshRenderer part in put.GetComponentsInChildren<MeshRenderer>())
            {
                if (part.name.StartsWith(PrefabBuilder.GreyName, StringComparison.Ordinal))
                {
                    Missing.Add(piece.Prop);
                }
            }

            return put.transform;
        }

        private Mesh Faces()
        {
            var sheet = new MeshSheet();
            Quaternion facesRunner = Quaternion.Euler(0f, 180f, 0f);
            float size = FaceRadius / MeshSheet.LampRadius;
            foreach ((Vector3 face, int belt) in _plan.Lamps)
            {
                // The sheet knows a lamp by the foot of its post.
                Vector3 foot = face - (facesRunner * (size * MeshSheet.LampFace));
                sheet.AddLamp(Matrix4x4.TRS(foot, facesRunner, size * Vector3.one), belt, _white);
            }

            foreach ((float u, float from, float to, int belt) in _plan.Lines)
            {
                int steps = Mathf.CeilToInt((to - from) / LineStep);
                for (int i = 0; i <= steps; i++)
                {
                    Vector3 at = _plan.World(Mathf.Lerp(from, to, (float)i / steps), u) + (LineHigh * Vector3.up);
                    int point = sheet.Count;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        sheet.Point(at + (0.5f * side * LineWide * Vector3.right), Vector3.up, _white, new Vector4(0.5f, 0.5f, belt, 1f), Vector4.zero);
                    }

                    if (i > 0)
                    {
                        sheet.Corners.AddRange(new[] { point - 2, point, point + 1, point - 2, point + 1, point - 1 });
                    }
                }
            }

            return SceneryBatches.Refill(_lampName, sheet.Fill);
        }
    }
}
