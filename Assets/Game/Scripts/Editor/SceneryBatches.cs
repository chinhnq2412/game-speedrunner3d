using System;
using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Gameplay;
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

        // The same for the plain pine that is shown from far, and the share of a skirt below its snow.
        private static readonly (int Sides, float Low, float Top, float Wide)[] FarSkirts = { (6, 0.13f, 0.62f, 0.315f), (5, 0.37f, 0.82f, 0.25f), (5, 0.61f, 1f, 0.18f) };
        private static readonly (int Sides, float Low, float Top, float Wide)[] FarSmallSkirts = { (6, 0.15f, 0.72f, 0.4f), (5, 0.45f, 1f, 0.29f) };
        private const float Hem = 0.11f;

        // A road rail, sr_course_props.py: the lower side of its top tube, and between which heights its line lies and only its post stands.
        private const float BarLow = 0.73f, LineLow = 0.36f, LineHigh = 0.48f, PostOnly = 0.2f;

        // Metres from the camera from which the plain copy is shown, the first for the pieces of Gust Alley, too. There the snow on a rail is
        // three pixels high on the phone, and the fog has taken a third of a pine.
        private const float RailsAway = 40f, PinesAway = 80f;

        // Metres from the camera within which something throws its shadow. The shadow map ends at 40 m, and the longest shadow, that of a
        // pine of 13 m in the sun over Tumble Hill, reaches 23 m.
        private const float ShadesAway = 70f;

        private readonly Material _material;
        private readonly List<FarPair> _pairs = new List<FarPair>();
        private readonly Dictionary<Mesh, Source> _sources = new Dictionary<Mesh, Source>();
        private readonly HashSet<GameObject> _made = new HashSet<GameObject>();
        private readonly BatchNames _names = new BatchNames();

        /// <summary>Creates the maker of one build.</summary>
        /// <param name="material">Material with vertex colours; only what wears it can be put together.</param>
        public SceneryBatches(Material material)
        {
            _material = material;
            PrefabBuilder.EnsureFolder(Folder);
        }

        /// <summary>Number of meshes made so far.</summary>
        public int Count => _made.Count;

        /// <summary>Batches that have a plain copy for far away, and things that are switched off there.</summary>
        public FarPair[] Pairs => _pairs.ToArray();

        /// <summary>Switches a thing off that nobody sees from far. It must stand where it stays.</summary>
        /// <param name="thing">The thing.</param>
        /// <param name="away">Metres along the road from the camera to its near end from which it is not drawn.</param>
        public void ShowWithin(Renderer thing, float away)
        {
            Bounds all = thing.bounds;
            _pairs.Add(new FarPair { Near = thing, FromZ = all.min.z, ToZ = all.max.z, Away = away });
        }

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
        /// <param name="pines">Tells which models consist of pines and nothing else. A batch with some of them gets a copy with plain pines for
        /// far away. Null makes none.</param>
        public void Make(string name, Transform parent, IEnumerable<(GameObject Model, Matrix4x4 Place, Func<Vector3, Color32, Color32> Paint)> things, bool shadow,
            Predicate<GameObject> pines = null)
        {
            var points = new Points();
            var plain = new Points();
            bool grows = false;
            foreach ((GameObject model, Matrix4x4 place, Func<Vector3, Color32, Color32> paint) in things)
            {
                bool pine = pines != null && pines(model);
                grows |= pine;
                foreach (MeshRenderer part in model.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (part.sharedMaterial != _material)
                    {
                        throw new InvalidOperationException("batch " + name + ": " + model.name + " does not wear " + _material.name);
                    }

                    // The root of a prefab stands at its origin, so this is the place of the part in the prefab.
                    Mesh mesh = PrefabBuilder.MeshOf(part);
                    Matrix4x4 inModel = model.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                    Add(points, mesh, place * inModel, paint);
                    if (pine)
                    {
                        AddFarPines(plain, place, SourceOf(mesh), inModel, model.name);
                    }
                    else if (pines != null)
                    {
                        Add(plain, mesh, place * inModel, paint);
                    }
                }
            }

            MeshRenderer near = Place(name, parent, points, shadow);
            if (grows)
            {
                Pair(name, parent, near, plain, PinesAway);
            }
        }

        /// <summary>Makes one object without a shadow out of models of which it takes one part or all of them.</summary>
        /// <param name="name">Name of the batch, its own in the whole game.</param>
        /// <param name="parent">Parent at the origin of the world.</param>
        /// <param name="things">Prefabs with the name of the part, null for all, their places in the world and Paint as above.</param>
        public void Make(string name, Transform parent, IEnumerable<(GameObject Model, string Part, Matrix4x4 Place, Func<Vector3, Color32, Color32> Paint)> things)
        {
            var points = new Points();
            foreach ((GameObject model, string only, Matrix4x4 place, Func<Vector3, Color32, Color32> paint) in things)
            {
                MeshRenderer[] parts = model.GetComponentsInChildren<MeshRenderer>(true).Where(part => only == null || part.name == only).ToArray();
                if (parts.Length == 0 || parts.Any(part => part.sharedMaterial != _material))
                {
                    throw new InvalidOperationException("batch " + name + ": " + model.name + " has no part " + only + " that wears " + _material.name);
                }

                foreach (MeshRenderer part in parts)
                {
                    Add(points, PrefabBuilder.MeshOf(part), place * model.transform.worldToLocalMatrix * part.transform.localToWorldMatrix, paint);
                }
            }

            Place(name, parent, points, false);
        }

        /// <summary>
        /// Makes one object that is not seen and only throws a shadow. KeyFloor builds its decks at load without one, because a whole deck
        /// with its snow would cost thousands of triangles in the shadow map.
        /// </summary>
        /// <param name="name">Name of the batch, its own in the whole game.</param>
        /// <param name="parent">Parent at the origin of the world.</param>
        /// <param name="boxes">What throws the shadow: boxes, each with the place and turn of the thing it belongs to.</param>
        /// <param name="hoops">Rings round the Z axis of their places, with the radius of the middle line and of the tube; null for none.</param>
        public void Shade(string name, Transform parent, IEnumerable<(Matrix4x4 Place, Bounds Box)> boxes, IEnumerable<(Matrix4x4 Place, float Radius, float Tube)> hoops = null)
        {
            var points = new Points();
            foreach ((Matrix4x4 place, Bounds box) in boxes)
            {
                AddBox(points, place, box);
            }

            foreach ((Matrix4x4 place, float radius, float tube) in hoops ?? Array.Empty<(Matrix4x4, float, float)>())
            {
                AddHoop(points, place, radius, tube);
            }

            PlaceShade(name, parent, points);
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

            PlaceShade(name, parent, points);
        }

        // Without a limit it would be drawn into the shadow map from any distance: what stands between the sun and the picture is not left out.
        private void PlaceShade(string name, Transform parent, Points points)
        {
            MeshRenderer shade = Place(name, parent, points, true);
            shade.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            ShowWithin(shade, ShadesAway);
        }

        /// <summary>Puts the models below an object together, square by square, and takes them out of the scene.</summary>
        /// <param name="name">Start of the names of the batches.</param>
        /// <param name="folder">Object at the origin of the world.</param>
        /// <param name="square">Side of a square in metres: what lies outside the picture is left out by squares.</param>
        /// <param name="lean">Gives for the world Z of a model the matrix that brings it from a level road to the real one; without it the
        /// models stay where they are.</param>
        /// <param name="rails">Tells which models are pieces of road rail or their end posts. A batch with some of them gets a copy with plain
        /// rails for far away. Null makes none.</param>
        /// <param name="fromX">World X at which a square begins. On a narrow road half a square to the left keeps both of its sides together.</param>
        /// <param name="plainOf">Gives for a model the prefab of its plain copy, or null when it has none and stays as it is. A batch with some
        /// copies gets one with them for far away. Null makes none.</param>
        /// <param name="upright">Tells which models only go up with the road and do not lean with it. Null leans all.</param>
        /// <returns>The batches, without the plain copies.</returns>
        public MeshRenderer[] Merge(string name, Transform folder, float square, Func<float, Matrix4x4> lean = null, Predicate<GameObject> rails = null, float fromX = 0f,
            Func<GameObject, GameObject> plainOf = null, Predicate<GameObject> upright = null)
        {
            var groups = folder.GetComponentsInChildren<MeshRenderer>(false).Where(part => part.sharedMaterial == _material && !_made.Contains(part.gameObject))
                .GroupBy(part => (Mathf.FloorToInt((part.transform.position.x - fromX) / square), Mathf.FloorToInt(part.transform.position.z / square), part.shadowCastingMode))
                .OrderBy(group => group.Key.Item2).ThenBy(group => group.Key.Item1).ToArray();
            var gone = new HashSet<GameObject>();
            var made = new MeshRenderer[groups.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                var points = new Points();
                var plain = new Points();
                bool runs = false;
                foreach (MeshRenderer part in groups[i])
                {
                    GameObject model = PrefabUtility.GetOutermostPrefabInstanceRoot(part.gameObject);
                    Mesh mesh = PrefabBuilder.MeshOf(part);
                    Matrix4x4 up = lean == null ? Matrix4x4.identity : lean(part.transform.position.z);
                    if (lean != null && upright != null && upright(model))
                    {
                        // It goes up as far as the road does at its foot, and keeps its shape.
                        Vector3 foot = model.transform.position;
                        up = Matrix4x4.Translate(lean(foot.z).MultiplyPoint3x4(new Vector3(0f, 0f, foot.z)).y * Vector3.up);
                    }

                    Matrix4x4 place = up * part.transform.localToWorldMatrix;
                    Add(points, mesh, place, null);
                    GameObject copy = plainOf?.Invoke(model);
                    if (rails != null && rails(model))
                    {
                        runs = true;
                        AddFarRail(plain, up * model.transform.localToWorldMatrix, SourceOf(mesh), model.transform.worldToLocalMatrix * part.transform.localToWorldMatrix);
                    }
                    else if (copy != null)
                    {
                        // One copy for the whole model, however many parts it has.
                        runs = true;
                        foreach (MeshRenderer simple in gone.Contains(model) ? Array.Empty<MeshRenderer>() : copy.GetComponentsInChildren<MeshRenderer>(false))
                        {
                            Add(plain, PrefabBuilder.MeshOf(simple), up * model.transform.localToWorldMatrix * copy.transform.worldToLocalMatrix * simple.transform.localToWorldMatrix, null);
                        }
                    }
                    else if (rails != null || plainOf != null)
                    {
                        Add(plain, mesh, place, null);
                    }

                    gone.Add(model);
                }

                string title = name + "-" + (i + 1);
                made[i] = Place(title, folder, points, groups[i].Key.shadowCastingMode != ShadowCastingMode.Off);
                if (runs)
                {
                    Pair(title, folder, made[i], plain, RailsAway);
                }
            }

            foreach (GameObject model in gone)
            {
                if (model.GetComponentsInChildren<MeshRenderer>(false).Any(part => part.sharedMaterial != _material))
                {
                    throw new InvalidOperationException(model.name + " wears another material as well and cannot be put into " + name);
                }

                UnityEngine.Object.DestroyImmediate(model);
            }

            return made;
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

        // A ring of as many pieces as that of wind-fan.fbx, with three sides: one edge outwards.
        private static void AddHoop(Points points, Matrix4x4 place, float radius, float tube)
        {
            const int Pieces = 16, Sides = 3;
            int first = points.At.Count;
            for (int i = 0; i < Pieces; i++)
            {
                float turn = 2f * Mathf.PI * i / Pieces;
                var outward = new Vector3(Mathf.Sin(turn), Mathf.Cos(turn), 0f);
                for (int k = 0; k < Sides; k++)
                {
                    float side = 2f * Mathf.PI * k / Sides;
                    Vector3 normal = (Mathf.Cos(side) * outward) + (Mathf.Sin(side) * Vector3.forward);
                    points.At.Add(place.MultiplyPoint3x4((radius * outward) + (tube * normal)));
                    points.Normals.Add(place.MultiplyVector(normal));
                    points.Colours.Add(new Color32(255, 255, 255, 255));
                    int here = first + (i * Sides) + k;
                    int beside = first + (i * Sides) + ((k + 1) % Sides);
                    int next = first + (((i + 1) % Pieces) * Sides) + k;
                    int across = first + (((i + 1) % Pieces) * Sides) + ((k + 1) % Sides);
                    points.Corners.AddRange(new[] { here, beside, next, next, beside, across });
                }
            }
        }

        // The copy throws no shadow: it stands beyond the shadow map.
        private void Pair(string name, Transform parent, Renderer near, Points plain, float away)
        {
            MeshRenderer far = Place(name + "-far", parent, plain, false);
            far.enabled = false;
            Bounds all = near.bounds;
            _pairs.Add(new FarPair { Near = near, Far = far, FromZ = all.min.z, ToZ = all.max.z, Away = away });
        }

        // A piece of rail as its runner sees it from far: the front and the top of the snowy bar, the front of the line and three sides of the
        // post. Its front looks along its own +Z, and all colours are those of the model.
        private static void AddFarRail(Points points, Matrix4x4 place, Source model, Matrix4x4 inModel)
        {
            Vector3[] at = model.At.Select(point => inModel.MultiplyPoint3x4(point)).ToArray();
            Bounds post = Around(at.Where(point => point.y < PostOnly));
            Bounds all = Around(at);
            Color32 PaintAt(Func<Vector3, bool> where) => model.Colours[Array.FindIndex(at, point => where(point))];

            Color32 dark = PaintAt(point => point.y < PostOnly);
            Color32 snow = PaintAt(point => point.y >= all.max.y - 1e-4f);
            bool isPost = all.size.x < 2f * post.size.x;
            float high = isPost ? all.max.y : BarLow;
            AddFace(points, place, new Vector3(post.min.x, post.min.y, post.max.z), post.size.x * Vector3.right, (high - post.min.y) * Vector3.up, Vector3.forward, dark);
            AddFace(points, place, new Vector3(post.min.x, post.min.y, post.min.z), post.size.z * Vector3.forward, (high - post.min.y) * Vector3.up, Vector3.left, dark);
            AddFace(points, place, new Vector3(post.max.x, post.min.y, post.min.z), post.size.z * Vector3.forward, (high - post.min.y) * Vector3.up, Vector3.right, dark);
            if (isPost)
            {
                return;
            }

            Color32 line = PaintAt(point => point.y > LineLow && point.y < LineHigh && Mathf.Abs(point.x - post.center.x) > post.size.x);
            float middle = post.center.z;
            AddFace(points, place, new Vector3(all.min.x, BarLow, all.max.z), all.size.x * Vector3.right, (all.max.y - BarLow) * Vector3.up, Vector3.forward, snow);
            AddFace(points, place, new Vector3(all.min.x, all.max.y, all.min.z), all.size.x * Vector3.right, all.size.z * Vector3.forward, Vector3.up, snow);
            AddFace(points, place, new Vector3(all.min.x, LineLow, middle), all.size.x * Vector3.right, (LineHigh - LineLow) * Vector3.up, Vector3.forward, line);
        }

        private static Bounds Around(IEnumerable<Vector3> points)
        {
            Vector3[] all = points.ToArray();
            var bounds = new Bounds(all[0], Vector3.zero);
            foreach (Vector3 point in all)
            {
                bounds.Encapsulate(point);
            }

            return bounds;
        }

        // A flat piece from a corner along two sides, seen from where its normal points to.
        private static void AddFace(Points points, Matrix4x4 place, Vector3 corner, Vector3 right, Vector3 up, Vector3 normal, Color32 colour)
        {
            int first = points.At.Count;
            foreach (Vector3 at in new[] { corner, corner + up, corner + up + right, corner + right })
            {
                points.At.Add(place.MultiplyPoint3x4(at));
                points.Normals.Add(place.inverse.transpose.MultiplyVector(normal).normalized);
                points.Colours.Add(colour);
            }

            points.Corners.AddRange(Vector3.Dot(Vector3.Cross(up, right), normal) > 0f
                ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 }
                : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
        }

        // The green hem and the snow of each skirt, without the wave of the hem and without its lower side.
        private static void AddFarPines(Points points, Matrix4x4 place, Source model, Matrix4x4 inModel, string name)
        {
            Vector3[] at = model.At.Select(point => inModel.MultiplyPoint3x4(point)).ToArray();
            foreach ((Vector3 foot, float high) in Trunks(at, name))
            {
                // The tip is the highest point of the tree. Its lowest skirt reaches out farthest, and the shaded side below it is darker.
                int[] own = Enumerable.Range(0, at.Length).Where(i => new Vector2(at[i].x - foot.x, at[i].z - foot.z).magnitude < 0.5f * high && at[i].y > 0f).ToArray();
                Color32 snow = model.Colours[own.OrderBy(i => Mathf.Abs(at[i].y - high) + new Vector2(at[i].x - foot.x, at[i].z - foot.z).magnitude).First()];
                Color32 green = own.Where(i => at[i].y < 0.25f * high && new Vector2(at[i].x - foot.x, at[i].z - foot.z).magnitude > 0.2f * high)
                    .Select(i => model.Colours[i]).Where(colour => colour.g > colour.r + 40).OrderByDescending(colour => colour.g).First();
                foreach ((int sides, float low, float top, float wide) in high > SmallPine ? FarSkirts : FarSmallSkirts)
                {
                    float tall = high * (top - low);
                    float brim = 0.95f * high * wide;
                    AddRing(points, place, foot + (high * low * Vector3.up), brim, 0.955f * brim, Hem * tall, sides, green);
                    AddRing(points, place, foot + (((high * low) + (Hem * tall)) * Vector3.up), 0.955f * brim, 0f, (1f - Hem) * tall, sides, snow);
                }
            }
        }

        // The side of a cone, or of what is left of it below a cut.
        private static void AddRing(Points points, Matrix4x4 place, Vector3 foot, float low, float high, float height, int sides, Color32 colour)
        {
            int first = points.At.Count;
            for (int i = 0; i < sides; i++)
            {
                float turn = 2f * Mathf.PI * i / sides;
                var outward = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                Vector3 normal = place.MultiplyVector(((height * outward) + ((low - high) * Vector3.up)).normalized).normalized;
                points.At.Add(place.MultiplyPoint3x4(foot + (low * outward)));
                points.At.Add(place.MultiplyPoint3x4(foot + (high * outward) + (height * Vector3.up)));
                points.Normals.AddRange(new[] { normal, normal });
                points.Colours.AddRange(new[] { colour, colour });
                int here = first + (2 * i);
                int next = first + (2 * ((i + 1) % sides));
                points.Corners.AddRange(new[] { here, here + 1, next });
                if (high > 0f)
                {
                    points.Corners.AddRange(new[] { next, here + 1, next + 1 });
                }
            }
        }

        // Finds the trees of a model by their trunks, the only thing that reaches into the snow: the foot and the height of each. pine() in
        // sr_backdrop.py has the same numbers as shares of the height.
        private static IEnumerable<(Vector3 Foot, float High)> Trunks(IEnumerable<Vector3> model, string name)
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
                throw new InvalidOperationException(name + " has no trunk below its foot, so neither its shadow nor its plain copy can be made");
            }

            return trunks.Select(trunk => (new Vector3(trunk.Average(at => at.x), 0f, trunk.Average(at => at.z)), -trunk.Min(at => at.y) / TrunkDepth));
        }

        private static void AddPines(Points points, Matrix4x4 place, IEnumerable<Vector3> model, string name)
        {
            foreach ((Vector3 foot, float high) in Trunks(model, name))
            {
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

            _names.Take(name);
            var thing = new GameObject(name);
            thing.transform.SetParent(parent, false);
            thing.AddComponent<MeshFilter>().sharedMesh = Refill(name, mesh => Fill(mesh, points));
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

        /// <summary>Writes the mesh of a batch. The asset of an earlier build is refilled, so its GUID stays.</summary>
        /// <param name="name">Name of the batch, its own in the whole game.</param>
        /// <param name="fill">Fills the mesh, which is empty.</param>
        /// <returns>The asset.</returns>
        internal static Mesh Refill(string name, Action<Mesh> fill)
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
            fill(mesh);
            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void Fill(Mesh mesh, Points points)
        {
            mesh.indexFormat = points.At.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(points.At);
            mesh.SetNormals(points.Normals);
            mesh.SetColors(points.Colours);
            mesh.SetTriangles(points.Corners, 0, true);
        }

        private void Add(Points points, Mesh mesh, Matrix4x4 place, Func<Vector3, Color32, Color32> paint)
        {
            Source source = SourceOf(mesh);
            int first = points.At.Count;
            foreach (Vector3 at in source.At)
            {
                points.At.Add(place.MultiplyPoint3x4(at));
            }

            // Our places turn and scale evenly, or stretch along one side of a flat piece, so a normal turns like a direction. Only on the
            // ramp are pieces pushed askew: there the inverse keeps it square to its side.
            Matrix4x4 turn = IsAskew(place) ? place.inverse.transpose : place;
            foreach (Vector3 normal in source.Normals)
            {
                points.Normals.Add(turn.MultiplyVector(normal).normalized);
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

        // Whether the three sides of a box are no longer square to each other.
        private static bool IsAskew(Matrix4x4 place)
        {
            const float Most = 1e-3f;
            Vector3 x = ((Vector3)place.GetColumn(0)).normalized;
            Vector3 y = ((Vector3)place.GetColumn(1)).normalized;
            Vector3 z = ((Vector3)place.GetColumn(2)).normalized;
            return Mathf.Abs(Vector3.Dot(x, y)) + Mathf.Abs(Vector3.Dot(y, z)) + Mathf.Abs(Vector3.Dot(z, x)) > Most;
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

        /// <summary>Reads a model. It is imported without a copy for the processor; the Editor can read it all the same.</summary>
        /// <param name="mesh">Mesh with colours and normals.</param>
        /// <returns>Its points and corners.</returns>
        internal static Source Read(Mesh mesh)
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

        /// <summary>The points of a model and the corners of its triangles.</summary>
        internal sealed class Source
        {
            /// <summary>Places and normals of the points.</summary>
            public Vector3[] At, Normals;

            /// <summary>Their colours.</summary>
            public Color32[] Colours;

            /// <summary>Three numbers of points for each triangle.</summary>
            public int[] Corners;
        }
    }
}
