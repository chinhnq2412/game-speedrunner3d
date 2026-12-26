using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Puts many still models with the same material into one mesh, so that they cost one draw together. The SRP batcher makes a draw
    /// cheap and static batching does not save one, so a town of 225 models would otherwise cost up to 150 draws in a picture
    /// (README-town.md of the art lane). Each mesh is an asset that is refilled in place, so its GUID stays.
    /// </summary>
    internal sealed class SceneryBatches
    {
        /// <summary>Folder of the meshes.</summary>
        public const string Folder = WorldBuilder.AreaFolder + "/Batches";

        private const string Start = "SR_Batch_";

        // A pine in shares of its height: how deep its trunk stands in the snow, and the sides, lower end, tip and radius of its skirts.
        private const float TrunkDepth = 0.16f, TrunkWidth = 1f, SmallPine = 3.5f;

        private static readonly (int Sides, float Low, float Top, float Wide)[] Skirts = { (8, 0.13f, 0.62f, 0.315f), (7, 0.37f, 0.82f, 0.25f), (6, 0.61f, 1f, 0.18f) };
        private static readonly (int Sides, float Low, float Top, float Wide)[] SmallSkirts = { (8, 0.15f, 0.72f, 0.4f), (6, 0.45f, 1f, 0.29f) };

        private readonly Material _material;
        private readonly Dictionary<Mesh, Source> _sources = new Dictionary<Mesh, Source>();
        private readonly HashSet<GameObject> _made = new HashSet<GameObject>();

        /// <summary>Creates the maker.</summary>
        /// <param name="material">Material with vertex colours; only what wears it can be put together.</param>
        public SceneryBatches(Material material)
        {
            _material = material;
            PrefabBuilder.EnsureFolder(Folder);
        }

        /// <summary>Number of meshes made so far.</summary>
        public int Count => _made.Count;

        /// <summary>Path of the mesh of a batch.</summary>
        /// <param name="name">Name of the batch.</param>
        /// <returns>Path from "Assets".</returns>
        public static string PathOf(string name)
        {
            return Folder + "/" + Start + name + ".asset";
        }

        /// <summary>Tells whether an object was made here.</summary>
        /// <param name="thing">Object of the scene.</param>
        /// <returns>True for a batch.</returns>
        public bool Owns(GameObject thing)
        {
            return _made.Contains(thing);
        }

        /// <summary>Makes one object out of models that are not in the scene.</summary>
        /// <param name="name">Name of the batch, its own in the whole game.</param>
        /// <param name="parent">Parent at the origin of the world.</param>
        /// <param name="things">Prefabs with their places in the world. Paint gives a vertex another colour: its point in the model file and its
        /// colour go in; null keeps the colours.</param>
        /// <param name="shadow">Whether it throws a real-time shadow.</param>
        public void Make(string name, Transform parent, IEnumerable<(GameObject Model, Matrix4x4 Place, Func<Vector3, Color32, Color32> Paint)> things, bool shadow)
        {
            var points = new Points();
            foreach ((GameObject model, Matrix4x4 place, Func<Vector3, Color32, Color32> paint) in things)
            {
                foreach (MeshRenderer part in model.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (part.sharedMaterial != _material)
                    {
                        throw new InvalidOperationException("batch " + name + ": " + model.name + " does not wear " + _material.name);
                    }

                    // The root of a prefab stands at its origin, so this is the place of the part in the prefab.
                    Add(points, PrefabBuilder.MeshOf(part), place * model.transform.worldToLocalMatrix * part.transform.localToWorldMatrix, paint);
                }
            }

            Place(name, parent, points, shadow);
        }

        /// <summary>
        /// Makes one object that is not seen and only throws a shadow. KeyFloor builds its decks at load without one, because a whole deck
        /// with its snow would cost thousands of triangles in the shadow map.
        /// </summary>
        /// <param name="name">Name of the batch, its own in the whole game.</param>
        /// <param name="parent">Parent at the origin of the world.</param>
        /// <param name="boxes">What throws the shadow: boxes, each with the place and turn of the thing it belongs to.</param>
        public void Shade(string name, Transform parent, IEnumerable<(Matrix4x4 Place, Bounds Box)> boxes)
        {
            var points = new Points();
            foreach ((Matrix4x4 place, Bounds box) in boxes)
            {
                AddBox(points, place, box);
            }

            Place(name, parent, points, true).shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        /// <summary>
        /// Makes the shadow of things that throw none themselves: a pine throws the shadow of plain cones inside its skirts, which costs a
        /// quarter of its triangles, everything else its own shape.
        /// </summary>
        /// <param name="name">Name of the batch, its own in the whole game.</param>
        /// <param name="parent">Parent at the origin of the world.</param>
        /// <param name="things">Prefabs with their places in the world, and whether they consist of pines.</param>
        public void Shade(string name, Transform parent, IEnumerable<(GameObject Model, Matrix4x4 Place, bool Pines)> things)
        {
            var points = new Points();
            foreach ((GameObject model, Matrix4x4 place, bool pines) in things)
            {
                foreach (MeshRenderer part in model.GetComponentsInChildren<MeshRenderer>(false))
                {
                    Mesh mesh = PrefabBuilder.MeshOf(part);
                    Matrix4x4 inModel = model.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                    if (pines)
                    {
                        AddPines(points, place, SourceOf(mesh).At.Select(at => inModel.MultiplyPoint3x4(at)), model.name);
                    }
                    else
                    {
                        Add(points, mesh, place * inModel, null);
                    }
                }
            }

            Place(name, parent, points, true).shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        /// <summary>Puts the models below an object together, square by square, and takes them out of the scene.</summary>
        /// <param name="name">Start of the names of the batches.</param>
        /// <param name="folder">Object at the origin of the world.</param>
        /// <param name="square">Side of a square in metres: what lies outside the picture is left out by squares.</param>
        public void Merge(string name, Transform folder, float square)
        {
            var groups = folder.GetComponentsInChildren<MeshRenderer>(false).Where(part => part.sharedMaterial == _material && !_made.Contains(part.gameObject))
                .GroupBy(part => (Mathf.FloorToInt(part.transform.position.x / square), Mathf.FloorToInt(part.transform.position.z / square), part.shadowCastingMode))
                .OrderBy(group => group.Key.Item2).ThenBy(group => group.Key.Item1).ToArray();
            var gone = new HashSet<GameObject>();
            for (int i = 0; i < groups.Length; i++)
            {
                var points = new Points();
                foreach (MeshRenderer part in groups[i])
                {
                    Add(points, PrefabBuilder.MeshOf(part), part.transform.localToWorldMatrix, null);
                    gone.Add(PrefabUtility.GetOutermostPrefabInstanceRoot(part.gameObject));
                }

                Place(name + "-" + (i + 1), folder, points, groups[i].Key.shadowCastingMode != ShadowCastingMode.Off);
            }

            foreach (GameObject model in gone)
            {
                if (model.GetComponentsInChildren<MeshRenderer>(false).Any(part => part.sharedMaterial != _material))
                {
                    throw new InvalidOperationException(model.name + " wears another material as well and cannot be put into " + name);
                }

                UnityEngine.Object.DestroyImmediate(model);
            }
        }

        private static void AddBox(Points points, Matrix4x4 place, Bounds box)
        {
            for (int side = 0; side < 6; side++)
            {
                var normal = new Vector3(side / 2 == 0 ? 1f : 0f, side / 2 == 1 ? 1f : 0f, side / 2 == 2 ? 1f : 0f);
                var right = new Vector3(normal.y, normal.z, normal.x);
                Vector3 up = Vector3.Cross(normal, right);
                normal *= side % 2 == 0 ? 1f : -1f;
                int first = points.At.Count;
                foreach ((float x, float y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    points.At.Add(place.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents, normal + (right * x) + (up * y))));
                    points.Normals.Add(place.MultiplyVector(normal));
                    points.Colours.Add(new Color32(255, 255, 255, 255));
                }

                points.Corners.AddRange(side % 2 == 0
                    ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 }
                    : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }

        // Finds the trees of a model by their trunks, the only thing that reaches into the snow, and gives each its skirts: pine() in
        // sr_backdrop.py has the same numbers as shares of the height.
        private static void AddPines(Points points, Matrix4x4 place, IEnumerable<Vector3> model, string name)
        {
            var trunks = new List<List<Vector3>>();
            foreach (Vector3 at in model.Where(at => at.y < -0.1f))
            {
                List<Vector3> trunk = trunks.Find(known => new Vector2(known[0].x - at.x, known[0].z - at.z).magnitude < TrunkWidth);
                if (trunk == null)
                {
                    trunk = new List<Vector3>();
                    trunks.Add(trunk);
                }

                trunk.Add(at);
            }

            if (trunks.Count == 0)
            {
                throw new InvalidOperationException(name + " has no trunk below its foot, so its shadow cannot be made");
            }

            foreach (List<Vector3> trunk in trunks)
            {
                float high = -trunk.Min(at => at.y) / TrunkDepth;
                var foot = new Vector3(trunk.Average(at => at.x), 0f, trunk.Average(at => at.z));
                foreach ((int sides, float low, float top, float wide) in high > SmallPine ? Skirts : SmallSkirts)
                {
                    // A little inside the skirt, so that the tree does not shade its own snow.
                    AddCone(points, place, foot + (high * Mathf.Lerp(low, top, 0.06f) * Vector3.up), 0.92f * high * wide, 0.9f * high * (top - low), sides);
                }
            }
        }

        // Open below: the sun comes from above.
        private static void AddCone(Points points, Matrix4x4 place, Vector3 foot, float radius, float height, int sides)
        {
            int first = points.At.Count;
            for (int i = 0; i <= sides; i++)
            {
                // The last point is the tip.
                bool tip = i == sides;
                float turn = 2f * Mathf.PI * i / sides;
                Vector3 outward = tip ? Vector3.up : new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                points.At.Add(place.MultiplyPoint3x4(foot + ((tip ? height : radius) * outward)));
                points.Normals.Add(place.MultiplyVector(outward).normalized);
                points.Colours.Add(new Color32(255, 255, 255, 255));
                if (!tip)
                {
                    points.Corners.AddRange(new[] { first + i, first + sides, first + ((i + 1) % sides) });
                }
            }
        }

        private MeshRenderer Place(string name, Transform parent, Points points, bool shadow)
        {
            if (points.At.Count == 0)
            {
                throw new InvalidOperationException("batch " + name + " is empty");
            }

            var thing = new GameObject(name);
            thing.transform.SetParent(parent, false);
            thing.AddComponent<MeshFilter>().sharedMesh = Save(name, points);
            MeshRenderer shown = thing.AddComponent<MeshRenderer>();
            shown.sharedMaterial = _material;
            shown.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            shown.receiveShadows = true;
            shown.lightProbeUsage = LightProbeUsage.Off;
            shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _made.Add(thing);
            return shown;
        }

        private static Mesh Save(string name, Points points)
        {
            string path = PathOf(name);
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh();
            }

            mesh.Clear();
            mesh.name = Start + name;
            mesh.indexFormat = points.At.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(points.At);
            mesh.SetNormals(points.Normals);
            mesh.SetColors(points.Colours);
            mesh.SetTriangles(points.Corners, 0, true);
            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private void Add(Points points, Mesh mesh, Matrix4x4 place, Func<Vector3, Color32, Color32> paint)
        {
            Source source = SourceOf(mesh);
            int first = points.At.Count;
            foreach (Vector3 at in source.At)
            {
                points.At.Add(place.MultiplyPoint3x4(at));
            }

            // Our places turn and scale evenly, or stretch along one side of a flat piece, so a normal turns like a direction.
            foreach (Vector3 normal in source.Normals)
            {
                points.Normals.Add(place.MultiplyVector(normal).normalized);
            }

            for (int i = 0; i < source.Colours.Length; i++)
            {
                points.Colours.Add(paint == null ? source.Colours[i] : paint(source.At[i], source.Colours[i]));
            }

            bool mirrored = place.determinant < 0f;
            for (int i = 0; i < source.Corners.Length; i += 3)
            {
                points.Corners.Add(first + source.Corners[i]);
                points.Corners.Add(first + source.Corners[mirrored ? i + 2 : i + 1]);
                points.Corners.Add(first + source.Corners[mirrored ? i + 1 : i + 2]);
            }
        }

        private Source SourceOf(Mesh mesh)
        {
            if (!_sources.TryGetValue(mesh, out Source source))
            {
                source = Read(mesh);
                _sources.Add(mesh, source);
            }

            return source;
        }

        // The models are imported without a copy for the processor; the Editor can read them all the same.
        private static Source Read(Mesh mesh)
        {
            if (!mesh.HasVertexAttribute(VertexAttribute.Color) || !mesh.HasVertexAttribute(VertexAttribute.Normal))
            {
                throw new InvalidOperationException(mesh.name + " has no colours or no normals");
            }

            using (Mesh.MeshDataArray all = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                Mesh.MeshData data = all[0];
                using (var at = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp))
                using (var normals = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp))
                using (var colours = new NativeArray<Color32>(data.vertexCount, Allocator.Temp))
                {
                    data.GetVertices(at);
                    data.GetNormals(normals);
                    data.GetColors(colours);
                    var corners = new List<int>();
                    for (int i = 0; i < data.subMeshCount; i++)
                    {
                        using (var part = new NativeArray<int>(data.GetSubMesh(i).indexCount, Allocator.Temp))
                        {
                            data.GetIndices(part, i);
                            corners.AddRange(part);
                        }
                    }

                    return new Source { At = at.ToArray(), Normals = normals.ToArray(), Colours = colours.ToArray(), Corners = corners.ToArray() };
                }
            }
        }

        private sealed class Points
        {
            public readonly List<Vector3> At = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color32> Colours = new List<Color32>();
            public readonly List<int> Corners = new List<int>();
        }

        private sealed class Source
        {
            public Vector3[] At;
            public Vector3[] Normals;
            public Color32[] Colours;
            public int[] Corners;
        }
    }
}
