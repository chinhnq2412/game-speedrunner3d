using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Floor
{
    /// <summary>Hands finished vertex lists to the engine. Meshes are not saved and are not readable afterwards.</summary>
    internal static class MeshUpload
    {
        /// <summary>The builders write correct indices and set the bounds themselves, so the engine need not check.</summary>
        public const MeshUpdateFlags Trusted = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds;

        /// <summary>Metres that a key goes down before it is gone, with a little for its tipping. SRKeyCap.shader moves it.</summary>
        public const float Fall = 8f;

        private const int ShortLimit = 65535;

        private static readonly VertexAttributeDescriptor[] KeyLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4)
        };

        private static readonly VertexAttributeDescriptor[] SurfaceLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4)
        };

        private static readonly VertexAttributeDescriptor[] CardLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4)
        };

        /// <summary>Layout of the cards of flying snow and of the shades below the feet.</summary>
        /// <returns>The layout of <see cref="CardVertex"/>.</returns>
        public static VertexAttributeDescriptor[] CardVertices()
        {
            return CardLayout;
        }

        /// <summary>Makes an object that shows a mesh of world points without shadows. It starts switched off.</summary>
        /// <param name="parent">Parent, whose own place does not matter.</param>
        /// <param name="label">Name.</param>
        /// <param name="mesh">Mesh with world points.</param>
        /// <param name="material">Material.</param>
        /// <returns>Its renderer.</returns>
        public static MeshRenderer Child(Transform parent, string label, Mesh mesh, Material material)
        {
            var child = new GameObject(label) { hideFlags = HideFlags.DontSave, layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            child.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = child.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.lightProbeUsage = LightProbeUsage.Off;
            shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown.enabled = false;
            return shown;
        }

        /// <summary>Makes a mesh of keys.</summary>
        /// <param name="name">Name for the profiler.</param>
        /// <param name="lists">Vertices and triangles.</param>
        /// <param name="fixedRange">False for the strip, whose first triangle moves with the runner.</param>
        /// <param name="travels">Metres by which the shader moves its keys along the road.</param>
        /// <param name="falls">Metres by which it lets them down.</param>
        /// <returns>The mesh.</returns>
        public static Mesh Keys(string name, MeshLists<KeyVertex> lists, bool fixedRange, float travels, float falls)
        {
            Bounds bounds = BoundsOf(lists.Vertices.Count, i => lists.Vertices[i].Position);
            bounds.Expand(new Vector3(0f, 0f, 2f * travels));
            bounds.min -= new Vector3(0f, falls, 0f);
            Mesh mesh = Create(name, lists, KeyLayout, bounds);
            mesh.UploadMeshData(fixedRange);
            return mesh;
        }

        /// <summary>Makes a mesh of snow and decks.</summary>
        /// <param name="name">Name for the profiler.</param>
        /// <param name="lists">Vertices and triangles.</param>
        /// <returns>The mesh.</returns>
        public static Mesh Surface(string name, MeshLists<SurfaceVertex> lists)
        {
            Mesh mesh = Create(name, lists, SurfaceLayout, BoundsOf(lists.Vertices.Count, i => lists.Vertices[i].Position));
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Makes a mesh whose vertices change every frame.</summary>
        /// <param name="name">Name for the profiler.</param>
        /// <param name="vertexCount">Number of vertices.</param>
        /// <param name="layout">Vertex layout.</param>
        /// <param name="indices">Triangle corners, which never change.</param>
        /// <param name="bounds">Box in which it may ever be, because nobody computes it again.</param>
        /// <returns>The mesh.</returns>
        public static Mesh Moving(string name, int vertexCount, VertexAttributeDescriptor[] layout, ushort[] indices, Bounds bounds)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertexCount, layout);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Trusted);
            mesh.subMeshCount = 1;
            Show(mesh, 0, indices.Length, vertexCount, bounds);
            return mesh;
        }

        /// <summary>Sets the triangles that a mesh draws. Everything is given, because <see cref="Trusted"/> computes nothing.</summary>
        /// <param name="mesh">A mesh with one part.</param>
        /// <param name="first">First triangle corner.</param>
        /// <param name="corners">Number of triangle corners.</param>
        /// <param name="vertexCount">Vertices they may use, from the first one on.</param>
        /// <param name="bounds">Box around them.</param>
        public static void Show(Mesh mesh, int first, int corners, int vertexCount, Bounds bounds)
        {
            mesh.SetSubMesh(0, new SubMeshDescriptor(first, corners) { firstVertex = 0, vertexCount = vertexCount, bounds = bounds }, Trusted);
            mesh.bounds = bounds;
        }

        /// <summary>Vertex layout of snow and decks, for a moving mesh.</summary>
        /// <returns>The layout.</returns>
        public static VertexAttributeDescriptor[] SurfaceVertices()
        {
            return SurfaceLayout;
        }

        private static Mesh Create<T>(string name, MeshLists<T> lists, VertexAttributeDescriptor[] layout, Bounds bounds)
            where T : struct
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            int vertices = lists.Vertices.Count;
            int corners = lists.Triangles.Count;
            mesh.SetVertexBufferParams(vertices, layout);
            mesh.SetVertexBufferData(lists.Vertices, 0, 0, vertices, 0, Trusted);
            if (vertices <= ShortLimit)
            {
                var small = new ushort[corners];
                for (int i = 0; i < corners; i++)
                {
                    small[i] = (ushort)lists.Triangles[i];
                }

                mesh.SetIndexBufferParams(corners, IndexFormat.UInt16);
                mesh.SetIndexBufferData(small, 0, 0, corners, Trusted);
            }
            else
            {
                mesh.SetIndexBufferParams(corners, IndexFormat.UInt32);
                mesh.SetIndexBufferData(lists.Triangles, 0, 0, corners, Trusted);
            }

            mesh.subMeshCount = 1;
            Show(mesh, 0, corners, vertices, bounds);
            return mesh;
        }

        private static Bounds BoundsOf(int count, System.Func<int, Vector3> at)
        {
            if (count == 0)
            {
                return default;
            }

            var bounds = new Bounds(at(0), Vector3.zero);
            for (int i = 1; i < count; i++)
            {
                bounds.Encapsulate(at(i));
            }

            // Room for a pressed key and for snow that a step throws a little higher.
            bounds.Expand(0.4f);
            return bounds;
        }
    }
}
