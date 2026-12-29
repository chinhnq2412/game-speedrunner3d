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
    /// Makes what the bolsters of a zone move and light, and the view that shows it: one mesh for all bolsters of a group, which turn together, one
    /// for their trails of light, and one with the faces of all floor lamps. Groups of the same size share their meshes.
    /// </summary>
    internal sealed class SwingMeshes
    {
        // A zone with several dangers has other lamps, too.
        private const string LampBatch = "-lamp-faces", SwingLampBatch = "-swing-lamp-faces", ArmBatch = "-arms-", TrailBatch = "-trails-";

        // Radius of the face of a floor lamp.
        private const float FaceRadius = 0.40f;

        // A trail: thin lines on the arc of the pad at its two rings. Half of the width and the opacity right behind the pad, both 0 at the
        // end; where it begins and ends in degrees behind the middle of the pad.
        private const float RingOut = 1.5f, TrailHalf = 0.10f, TrailStrong = 0.75f, TrailFrom = 4f, TrailTo = 26f;
        private const int TrailSteps = 8;

        private static readonly Color32 TrailColour = new Color32(0xFF, 0xD9, 0xDC, 255);

        private readonly SwingPlan _plan;
        private readonly string _name;
        private readonly Color32 _white;

        /// <summary>Creates the maker.</summary>
        /// <param name="plan">Where everything lies.</param>
        /// <param name="palette">All colours.</param>
        public SwingMeshes(SwingPlan plan, PaletteData palette)
        {
            _plan = plan;
            _name = plan.Area.ToString().ToLowerInvariant();
            _white = palette.Colour("white");
        }

        /// <summary>Names of the models that are not there yet. A box swings in their place.</summary>
        public SortedSet<string> Missing { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The faces of the lamps, which nobody sees from far away.</summary>
        public List<Renderer> Small { get; } = new List<Renderer>();

        /// <summary>Makes the meshes and the view.</summary>
        /// <param name="parent">Root of the zone, at the origin of the world.</param>
        /// <param name="art">Materials of the shades.</param>
        /// <returns>The view. The game gives it the clock.</returns>
        public SwingView Build(Transform parent, FloorArt art)
        {
            Transform root = new GameObject("Swings").transform;
            root.SetParent(parent, false);

            // All bolsters of a group turn together. On a climb each axle lies higher than the one before it: a piece for all would carry the
            // others aside, so each bolster is one of its own there.
            (string Name, Vector3[] Axles, float Steep)[] pieces = _plan.Axles.SelectMany((axles, group) => _plan.Steeps[group] == 0f
                ? new[] { ("Group " + (group + 1), axles, 0f) }
                : axles.Select((axle, i) => ("Group " + (group + 1) + ", bolster " + (i + 1), new[] { axle }, _plan.Steeps[group])).ToArray()).ToArray();
            var arms = new Transform[pieces.Length];
            var trails = new Renderer[pieces.Length];
            var made = new Dictionary<int, (Mesh Arms, Mesh Trails)>();
            for (int i = 0; i < arms.Length; i++)
            {
                Vector3[] axles = pieces[i].Axles;
                if (!made.TryGetValue(axles.Length, out (Mesh Arms, Mesh Trails) meshes))
                {
                    // A bolster leans with the road, so that both of its ends pass equally close to it. All groups of a zone have one slope.
                    Matrix4x4 lean = RoadSlope.LeanBy(pieces[i].Steep);
                    meshes = (Arms(axles, lean), Trails(axles, lean));
                    made.Add(axles.Length, meshes);
                }

                MeshRenderer group = WindMeshes.Show(pieces[i].Name, root, meshes.Arms, MaterialBuilder.VertexLit);
                group.transform.position = axles[0];
                group.shadowCastingMode = ShadowCastingMode.On;
                MeshRenderer trail = WindMeshes.Show("Trails", group.transform, meshes.Trails, MaterialBuilder.MarkFlat);
                trail.receiveShadows = false;
                trail.enabled = false;
                arms[i] = group.transform;
                trails[i] = trail;
            }

            MeshRenderer faces = WindMeshes.Show("Faces of the lamps", root, Faces(), MaterialBuilder.Lamp);
            Small.Add(faces);
            LampFaces lamps = faces.gameObject.AddComponent<LampFaces>();
            lamps.Configure(faces);

            var shades = new GameObject("Shades").AddComponent<SwingShades>();
            shades.transform.SetParent(root, false);
            shades.Connect(art);

            SwingView view = root.gameObject.AddComponent<SwingView>();
            var fades = PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.VertexLitFade));
            view.Configure(Road.NumberOf(_plan.Area), arms, trails, lamps, shades, fades);
            return view;
        }

        // The model has its pivot in the axle, and so has the mesh, above the first bolster of the group.
        private Mesh Arms(Vector3[] axles, Matrix4x4 lean)
        {
            var sheet = new MeshSheet();
            SceneryBatches.Source bolster = MeshSheet.ModelOf(PropList.SwingBolster, Missing);
            foreach (Vector3 axle in axles)
            {
                sheet.Add(bolster, Matrix4x4.Translate(axle - axles[0]) * lean, _ => Vector4.zero);
            }

            return SceneryBatches.Refill(_name + ArmBatch + axles.Length, sheet.Fill);
        }

        // Behind pads that go towards +X, both sides of each line: the view mirrors them for the way back.
        private Mesh Trails(Vector3[] axles, Matrix4x4 lean)
        {
            var sheet = new MeshSheet();
            float arm = _plan.Data.swing.arm;
            foreach (Vector3 axle in axles)
            {
                for (int ring = -1; ring <= 1; ring += 2)
                {
                    Vector3 middle = axle - axles[0] + lean.MultiplyPoint3x4(ring * RingOut * Vector3.forward);
                    for (int i = 0; i <= TrailSteps; i++)
                    {
                        float share = (float)i / TrailSteps;
                        float behind = Mathf.Deg2Rad * Mathf.Lerp(TrailFrom, TrailTo, share);
                        var outwards = new Vector3(-Mathf.Sin(behind), -Mathf.Cos(behind), 0f);
                        Color32 colour = TrailColour;
                        colour.a = (byte)(255f * TrailStrong * (1f - share));
                        int point = sheet.Count;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            sheet.Point(middle + ((arm + (side * TrailHalf * (1f - share))) * outwards), Vector3.back, colour, Vector4.zero, Vector4.zero);
                        }

                        if (i > 0)
                        {
                            sheet.Corners.AddRange(new[] { point - 2, point, point + 1, point - 2, point + 1, point - 1, point - 2, point + 1, point, point - 2, point - 1, point + 1 });
                        }
                    }
                }
            }

            return SceneryBatches.Refill(_name + TrailBatch + axles.Length, sheet.Fill);
        }

        private Mesh Faces()
        {
            var sheet = new MeshSheet();

            // The face looks up, and the top of its picture points along the road.
            Quaternion looksUp = Quaternion.Euler(-90f, 180f, 0f);
            float size = FaceRadius / MeshSheet.LampRadius;
            foreach ((Stand stand, int group) in _plan.Lamps)
            {
                // The sheet knows a lamp by the foot of its post.
                Vector3 foot = stand.At + (SwingPlan.LampHigh * Vector3.up) - (looksUp * (size * MeshSheet.LampFace));
                Matrix4x4 lean = Matrix4x4.Translate(stand.At) * RoadSlope.LeanBy(_plan.Steeps[Mathf.Min(group, _plan.Steeps.Count - 1)]) * Matrix4x4.Translate(-stand.At);
                sheet.AddLamp(lean * Matrix4x4.TRS(foot, looksUp, size * Vector3.one), group, _white);
            }

            return SceneryBatches.Refill(_name + (_plan.Walls.Count > 0 ? LampBatch : SwingLampBatch), sheet.Fill);
        }
    }
}
