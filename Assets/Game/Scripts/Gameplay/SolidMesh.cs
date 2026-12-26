using System.Collections.Generic;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Collects boxes, rods, broad lines and hoops in one mesh with normals and vertex colours, for the material SR_VertexLit: the Spin Ring and the
    /// warn tabs. Alpha 255 of a colour is a lit surface, 0 one that glows by itself.
    /// </summary>
    public sealed class SolidMesh
    {
        private const int StrokeSides = 10;
        private const int TubeSides = 6, RodSides = 8;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color32> _colours = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

        /// <summary>Adds a turned box.</summary>
        /// <param name="middle">Its middle.</param>
        /// <param name="size">Its size.</param>
        /// <param name="turn">Its turn.</param>
        /// <param name="colour">Its colour.</param>
        /// <returns>This mesh.</returns>
        public SolidMesh Box(Vector3 middle, Vector3 size, Quaternion turn, Color32 colour)
        {
            Vector3 x = turn * new Vector3(0.5f * size.x, 0f, 0f);
            Vector3 y = turn * new Vector3(0f, 0.5f * size.y, 0f);
            Vector3 z = turn * new Vector3(0f, 0f, 0.5f * size.z);
            Side(middle, x, y, z, colour);
            Side(middle, -x, y, z, colour);
            Side(middle, y, z, x, colour);
            Side(middle, -y, z, x, colour);
            Side(middle, z, x, y, colour);
            Side(middle, -z, x, y, colour);
            return this;
        }

        /// <summary>Adds a round tube bent to a hoop around the X axis.</summary>
        /// <param name="middle">Its middle.</param>
        /// <param name="radius">Radius to the middle of the tube.</param>
        /// <param name="thick">Width of the tube.</param>
        /// <param name="sides">Number of pieces around the hoop.</param>
        /// <param name="colour">Its colour.</param>
        /// <returns>This mesh.</returns>
        public SolidMesh Hoop(Vector3 middle, float radius, float thick, int sides, Color32 colour)
        {
            float half = 0.5f * thick;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Around(Vector3.up, Vector3.forward, i, sides);
                Vector3 b = Around(Vector3.up, Vector3.forward, i + 1, sides);
                for (int k = 0; k < TubeSides; k++)
                {
                    Vector3 fromA = Around(a, Vector3.right, k, TubeSides), toA = Around(a, Vector3.right, k + 1, TubeSides);
                    Vector3 fromB = Around(b, Vector3.right, k, TubeSides), toB = Around(b, Vector3.right, k + 1, TubeSides);
                    Quad(middle + radius * a + half * fromA, middle + radius * b + half * fromB, middle + radius * b + half * toB, middle + radius * a + half * toA,
                        fromA, fromB, toB, toA, colour);
                }
            }

            return this;
        }

        /// <summary>Adds a round rod with flat ends.</summary>
        /// <param name="from">Middle of one end.</param>
        /// <param name="to">Middle of the other end.</param>
        /// <param name="radius">Radius in metres.</param>
        /// <param name="colour">Its colour.</param>
        /// <returns>This mesh.</returns>
        public SolidMesh Rod(Vector3 from, Vector3 to, float radius, Color32 colour)
        {
            Vector3 along = (to - from).normalized;
            Vector3 up = Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, along).normalized;
            up = Vector3.Cross(along, right);
            for (int i = 0; i < RodSides; i++)
            {
                Vector3 a = Around(right, up, i, RodSides);
                Vector3 b = Around(right, up, i + 1, RodSides);
                Quad(from + radius * a, from + radius * b, to + radius * b, to + radius * a, a, b, b, a, colour);
                Triangle(from, from + radius * a, from + radius * b, -along, colour);
                Triangle(to, to + radius * a, to + radius * b, along, colour);
            }

            return this;
        }

        /// <summary>Adds a small round lamp: a flat button with a round edge, as seen from a few metres a ball.</summary>
        /// <param name="middle">Its middle.</param>
        /// <param name="outwards">Direction in which it stands out, one metre long.</param>
        /// <param name="radius">Radius in metres.</param>
        /// <param name="colour">Its colour.</param>
        /// <returns>This mesh.</returns>
        public SolidMesh Lamp(Vector3 middle, Vector3 outwards, float radius, Color32 colour)
        {
            Vector3 up = Mathf.Abs(outwards.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, outwards).normalized;
            up = Vector3.Cross(outwards, right);
            Vector3 top = middle + 0.8f * radius * outwards;
            for (int i = 0; i < RodSides; i++)
            {
                Vector3 a = Around(right, up, i, RodSides);
                Vector3 b = Around(right, up, i + 1, RodSides);
                Triangle(top, middle + radius * a, middle + radius * b, outwards, colour);
            }

            return this;
        }

        /// <summary>
        /// Adds a broad line with round corners and ends, upright in the plane of X and Y, that is seen from both sides. A thinner line
        /// with a larger gap between its sides stands out of a broader one.
        /// </summary>
        /// <param name="line">Corners of its middle line in metres.</param>
        /// <param name="halfWidth">Half of its width in metres.</param>
        /// <param name="halfGap">Half of the distance between its two sides in metres.</param>
        /// <param name="colour">Its colour.</param>
        /// <returns>This mesh.</returns>
        public SolidMesh Stroke(IReadOnlyList<Vector2> line, float halfWidth, float halfGap, Color32 colour)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 normal = side * Vector3.forward;
                Vector3 depth = halfGap * normal;
                for (int i = 0; i < line.Count; i++)
                {
                    Vector3 at = (Vector3)line[i] + depth;
                    for (int k = 1; k < StrokeSides - 1; k++)
                    {
                        Triangle(at + Round(0, halfWidth), at + Round(k, halfWidth), at + Round(k + 1, halfWidth), normal, colour);
                    }

                    if (i > 0)
                    {
                        Vector3 before = (Vector3)line[i - 1] + depth;
                        Vector3 across = halfWidth * Vector3.Cross((at - before).normalized, Vector3.forward);
                        Quad(before - across, at - across, at + across, before + across, normal, normal, normal, normal, colour);
                    }
                }
            }

            return this;
        }

        /// <summary>Makes the mesh. Its vertex data stays on the graphics chip only.</summary>
        /// <param name="name">Name of the mesh.</param>
        /// <returns>A new mesh that belongs to the caller.</returns>
        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colours);
            mesh.SetTriangles(_triangles, 0, true);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Puts a mesh into the scene as a child.</summary>
        /// <param name="parent">Parent.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="mesh">The mesh.</param>
        /// <param name="material">Its material.</param>
        /// <param name="castsShadow">Whether the sun throws its shadow.</param>
        /// <returns>The renderer.</returns>
        public static MeshRenderer Place(Transform parent, string name, Mesh mesh, Material material, bool castsShadow)
        {
            var item = new GameObject(name) { hideFlags = HideFlags.DontSave, layer = parent.gameObject.layer };
            item.transform.SetParent(parent, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer shown = item.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = castsShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            shown.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            shown.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return shown;
        }

        private static Vector3 Round(int index, float radius)
        {
            return radius * Around(Vector3.right, Vector3.up, index, StrokeSides);
        }

        private static Vector3 Around(Vector3 right, Vector3 up, int index, int sides)
        {
            float angle = 2f * Mathf.PI * index / sides;
            return Mathf.Cos(angle) * right + Mathf.Sin(angle) * up;
        }

        // One side of a box: "outwards" leads from the middle of the box to the side, the two half sides span it.
        private void Side(Vector3 box, Vector3 outwards, Vector3 a, Vector3 b, Color32 colour)
        {
            Vector3 middle = box + outwards;
            Vector3 normal = outwards.normalized;
            Quad(middle - a - b, middle + a - b, middle + a + b, middle - a + b, normal, normal, normal, normal, colour);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color32 colour)
        {
            int first = _points.Count;
            Point(a, na, colour);
            Point(b, nb, colour);
            Point(c, nc, colour);
            Point(d, nd, colour);
            bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc + nd) > 0f;
            Corner(first, front ? 1 : 2, front ? 2 : 1);
            Corner(first, front ? 2 : 3, front ? 3 : 2);
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color32 colour)
        {
            int first = _points.Count;
            Point(a, normal, colour);
            Point(b, normal, colour);
            Point(c, normal, colour);
            bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
            Corner(first, front ? 1 : 2, front ? 2 : 1);
        }

        private void Corner(int first, int second, int third)
        {
            _triangles.Add(first);
            _triangles.Add(first + second);
            _triangles.Add(first + third);
        }

        private void Point(Vector3 at, Vector3 normal, Color32 colour)
        {
            _points.Add(at);
            _normals.Add(normal);
            _colours.Add(colour);
        }
    }
}
