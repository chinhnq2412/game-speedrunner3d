using System;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Draws the trails behind Tavi and the co-players as one mesh with the material of the runners. <see cref="TrailPieces"/> decides what
    /// flies, <see cref="TrailMesh"/> gives it its shape. Nothing is created while the game runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunnerTrails : MonoBehaviour
    {
        // The mesh is never culled; it is switched off while it is empty.
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 6000f);

        [Tooltip("Material with vertex colours, as the runners wear it.")]
        [SerializeField] private Material _solid;

        private TrailMesh _shapes;
        private Mesh _mesh;
        private MeshRenderer _shown;

        /// <summary>The pieces that fly. Null before <see cref="Connect"/>.</summary>
        public TrailPieces Pieces { get; private set; }

        /// <summary>Triangles of the last picture.</summary>
        public int Triangles => _shapes == null ? 0 : _shapes.Count / 3;

        /// <summary>Prepares the mesh. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="runners">Number of runners, Tavi included.</param>
        /// <param name="course">The ground over which the pieces fly.</param>
        /// <exception cref="MissingReferenceException">The material is missing.</exception>
        public void Prepare(PaletteData palette, int runners, ICourse course)
        {
            if (_solid == null)
            {
                throw new MissingReferenceException("RunnerTrails needs the material of the runners.");
            }

            Release();
            Pieces = new TrailPieces(runners, course);
            _shapes = new TrailMesh(new TrailShapes(palette));
            _mesh = MeshUpload.Moving("Trails", _shapes.Vertices.Length, MeshUpload.SurfaceVertices(), _shapes.Indices(), Everywhere);
            _shown = MeshUpload.Child(transform, "Trails", _mesh, _solid);
        }

        /// <summary>Shows the pieces as they are now.</summary>
        /// <param name="camera">World point of the camera.</param>
        public void Present(V3 camera)
        {
            _shapes.Write(Pieces, new Vector3(camera.X, camera.Y, camera.Z));
            _shown.enabled = _shapes.Count > 0;
            if (_shapes.Count > 0)
            {
                _mesh.SetVertexBufferData(_shapes.Vertices, 0, 0, _shapes.Count, 0, MeshUpload.Trusted);
                MeshUpload.Show(_mesh, 0, _shapes.Count, _shapes.Count, Everywhere);
            }
        }

        /// <summary>Removes the mesh.</summary>
        public void Release()
        {
            KeyFloor.Discard(_shown == null ? null : _shown.gameObject);
            KeyFloor.Discard(_mesh);
            _shown = null;
            _mesh = null;
            _shapes = null;
            Pieces = null;
        }

        private void OnDestroy()
        {
            Release();
        }
    }
}
