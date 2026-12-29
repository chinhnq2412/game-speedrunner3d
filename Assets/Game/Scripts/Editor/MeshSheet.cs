using System;
using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// A mesh in the making for the things that a shader moves: <see cref="WindMeshes"/> and <see cref="PressMeshes"/>. It holds everything
    /// that these shaders read, and puts models, bars and the faces of lamps into it.
    /// </summary>
    internal sealed class MeshSheet
    {
        /// <summary>Middle of the lit face of a lamp from the foot of its post, and its radius.</summary>
        public static readonly Vector3 LampFace = new Vector3(0f, 3f, 0.17f);

        /// <summary>Radius of the lit face of a lamp.</summary>
        public const float LampRadius = 0.425f;

        private const int FaceSides = 24;

        private readonly List<Vector3> _at = new List<Vector3>();
        private readonly List<int> _corners = new List<int>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color32> _colours = new List<Color32>();
        private readonly List<Vector4> _kinds = new List<Vector4>();
        private readonly List<Vector4> _arms = new List<Vector4>();

        /// <summary>Gets the number of points.</summary>
        public int Count => _at.Count;

        /// <summary>Gets three numbers of points for each triangle.</summary>
        public List<int> Corners => _corners;

        /// <summary>Adds a point.</summary>
        /// <param name="at">Its place.</param>
        /// <param name="normal">Its normal.</param>
        /// <param name="colour">Its colour, as bytes of sRGB.</param>
        /// <param name="kind">The first texture coordinate.</param>
        /// <param name="arm">The second one.</param>
        public void Point(Vector3 at, Vector3 normal, Color32 colour, Vector4 kind, Vector4 arm)
        {
            _at.Add(at);
            _normals.Add(normal);
            _colours.Add(colour);
            _kinds.Add(kind);
            _arms.Add(arm);
        }

        /// <summary>Adds a model that stands somewhere.</summary>
        /// <param name="model">The model.</param>
        /// <param name="place">Its way into the world.</param>
        /// <param name="kindOf">Gives the first texture coordinate for a point of the model.</param>
        public void Add(SceneryBatches.Source model, Matrix4x4 place, Func<Vector3, Vector4> kindOf)
        {
            int first = _at.Count;
            for (int i = 0; i < model.At.Length; i++)
            {
                Point(place.MultiplyPoint3x4(model.At[i]), place.MultiplyVector(model.Normals[i]).normalized, model.Colours[i], kindOf(model.At[i]), Vector4.zero);
            }

            _corners.AddRange(model.Corners.Select(corner => first + corner));
        }

        /// <summary>Adds a model that turns round a root: the way from the root to each of its points goes into the mesh, too.</summary>
        /// <param name="model">The model.</param>
        /// <param name="armOf">Gives the way from the root to a point of the model.</param>
        /// <param name="turn">Turn of its normals.</param>
        /// <param name="rootOf">Gives the root of a point of the model.</param>
        /// <param name="kindOf">Gives the first texture coordinate for a point of the model.</param>
        /// <param name="axle">Heading of the axle in radians.</param>
        public void AddTurning(SceneryBatches.Source model, Func<Vector3, Vector3> armOf, Quaternion turn, Func<Vector3, Vector3> rootOf, Func<Vector3, Vector4> kindOf, float axle)
        {
            int first = _at.Count;
            for (int i = 0; i < model.At.Length; i++)
            {
                Vector3 arm = armOf(model.At[i]);
                Point(rootOf(model.At[i]) + arm, turn * model.Normals[i], model.Colours[i], kindOf(model.At[i]), new Vector4(arm.x, arm.y, arm.z, axle));
            }

            _corners.AddRange(model.Corners.Select(corner => first + corner));
        }

        /// <summary>
        /// Adds the round face of a timing lamp with the picture of a whole cell on it. It is looked at from its +Z, where X runs to the left.
        /// </summary>
        /// <param name="post">Where the post of the lamp stands.</param>
        /// <param name="lamp">Number of the lamp in <see cref="LampFaces"/>.</param>
        /// <param name="colour">Any colour: the shader does not ask for it.</param>
        public void AddLamp(Matrix4x4 post, int lamp, Color32 colour)
        {
            int middle = _at.Count;
            Vector3 looks = post.MultiplyVector(Vector3.forward);
            Point(post.MultiplyPoint3x4(LampFace), looks, colour, new Vector4(0.5f, 0.5f, lamp, 0f), Vector4.zero);
            for (int i = 0; i < FaceSides; i++)
            {
                float turn = 2f * Mathf.PI * i / FaceSides;
                float x = Mathf.Cos(turn);
                float y = Mathf.Sin(turn);
                Vector3 at = LampFace + (LampRadius * new Vector3(-x, y, 0f));
                Point(post.MultiplyPoint3x4(at), looks, colour, new Vector4(0.5f + (0.5f * x), 0.5f + (0.5f * y), lamp, 0f), Vector4.zero);
                _corners.AddRange(new[] { middle, middle + 1 + ((i + 1) % FaceSides), middle + 1 + i });
            }
        }

        /// <summary>Writes everything into a mesh.</summary>
        /// <param name="mesh">An empty mesh.</param>
        public void Fill(Mesh mesh)
        {
            mesh.indexFormat = _at.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_at);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colours);
            mesh.SetUVs(0, _kinds);
            mesh.SetUVs(1, _arms);
            mesh.SetTriangles(_corners, 0, true);
        }

        /// <summary>Reads all parts of a prefab as one shape in its own space. While the model is missing, a box of its size takes its place.</summary>
        /// <param name="prop">Name of the model.</param>
        /// <param name="missing">Gets the name when the model is missing.</param>
        /// <returns>The shape.</returns>
        public static SceneryBatches.Source ModelOf(string prop, ISet<string> missing)
        {
            var prefab = PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(prop));
            MeshRenderer[] parts = prefab.GetComponentsInChildren<MeshRenderer>(false);
            if (parts.Any(part => part.name.StartsWith(PrefabBuilder.GreyName, StringComparison.Ordinal)))
            {
                missing.Add(prop);
                PropPart size = PropList.Course.First(part => part.Name == prop);
                return Box(new Bounds(size.Middle, size.Size));
            }

            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color32>();
            var corners = new List<int>();
            foreach (MeshRenderer part in parts)
            {
                SceneryBatches.Source read = SceneryBatches.Read(PrefabBuilder.MeshOf(part));
                Matrix4x4 inModel = prefab.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                corners.AddRange(read.Corners.Select(corner => at.Count + corner));
                at.AddRange(read.At.Select(point => inModel.MultiplyPoint3x4(point)));
                normals.AddRange(read.Normals.Select(normal => inModel.MultiplyVector(normal).normalized));
                colours.AddRange(read.Colours);
            }

            return new SceneryBatches.Source { At = at.ToArray(), Normals = normals.ToArray(), Colours = colours.ToArray(), Corners = corners.ToArray() };
        }

        // Six sides with their own points, so that the light tells them apart.
        private static SceneryBatches.Source Box(Bounds size)
        {
            var grey = new Color32(150, 150, 150, 255);
            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var corners = new List<int>();
            foreach (Vector3 side in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                var one = new Vector3(side.y, side.z, side.x);
                Vector3 two = Vector3.Cross(side, one);
                int first = at.Count;
                foreach (Vector3 corner in new[] { -one - two, one - two, one + two, two - one })
                {
                    at.Add(size.center + Vector3.Scale(size.extents, side + corner));
                    normals.Add(side);
                }

                corners.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            return new SceneryBatches.Source { At = at.ToArray(), Normals = normals.ToArray(), Colours = Enumerable.Repeat(grey, at.Count).ToArray(), Corners = corners.ToArray() };
        }
    }
}
