using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Draws everything of the game once behind the title screen. A phone makes ready what it draws at the moment it draws it for the first
    /// time; done in the middle of a run, that holds the picture for a tenth of a second and more. Behind the title nobody sees it.
    /// </summary>
    /// <remarks>
    /// It goes along the road, one place a picture, and shows floor, light, scenery and dangers there. What is still switched off then, such
    /// as snow, rings and ribbons, is drawn by itself, much smaller than a pixel; where its mesh is still empty, one triangle with the same
    /// kind of vertices stands in. Nothing of the game moves: the next picture of the session puts everything back to where Tavi stands.
    /// </remarks>
    public sealed class PictureWarmUp
    {
        // Metres behind and above the place, and the degrees that the camera looks down: about as behind a runner.
        private const float Behind = 6.5f, Above = 3.4f, Down = 14f;

        // Shares of the length at which an area is looked at, a zone twice; and single things in one picture.
        private const float AtStart = 0.05f, AtMiddle = 0.55f;
        private const int ThingsAtOnce = 6;

        // Size and distance of a single thing.
        private const float Speck = 0.0005f, Ahead = 3f;

        private readonly SessionParts _parts;
        private readonly List<V3> _places = new List<V3>();
        private readonly List<Thing> _things;
        private readonly List<Mesh> _standIns = new List<Mesh>();
        private int _place;
        private int _thing;

        /// <summary>Notes what there is to draw. Call it when everything is prepared.</summary>
        /// <param name="parts">The parts of the session.</param>
        /// <param name="renderers">Everything that the scene can show, whether it is switched on or not.</param>
        public PictureWarmUp(SessionParts parts, IEnumerable<Renderer> renderers)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            for (AreaId area = AreaId.Hall; area <= AreaId.Crown; area++)
            {
                if (parts.Course.Data(area) == null)
                {
                    continue;
                }

                _places.Add(parts.Course.ToWorld(area, AtStart * parts.Course.LengthOf(area), 0f));
                if (Road.IsZone(area))
                {
                    _places.Add(parts.Course.ToWorld(area, AtMiddle * parts.Course.LengthOf(area), 0f));
                }
            }

            _things = Sort(renderers);
        }

        /// <summary>Gets whether everything has been drawn, and tidied up in one more picture.</summary>
        public bool IsDone { get; private set; }

        /// <summary>Gets the number of pictures in which it draws.</summary>
        public int Pictures => Mathf.Max(_places.Count, (_things.Count + ThingsAtOnce - 1) / ThingsAtOnce);

        /// <summary>Asks whether a material is among the things that are drawn by themselves.</summary>
        /// <param name="material">The material.</param>
        /// <returns>True when it is.</returns>
        public bool Draws(Material material)
        {
            return _things.Exists(thing => thing.Material == material);
        }

        /// <summary>Puts the next things into this picture. Call it last, and only while a screen hides the world.</summary>
        public void Present()
        {
            if (_place >= _places.Count && _thing >= _things.Count)
            {
                // The last ones are drawn after the scripts of their picture, so they cannot go before this one.
                _standIns.ForEach(UnityEngine.Object.Destroy);
                _standIns.Clear();
                IsDone = true;
                return;
            }

            V3 feet = _places[Mathf.Min(_place, _places.Count - 1)];
            _place++;
            var eye = new Vector3(feet.X, feet.Y + Above, feet.Z - Behind);
            Quaternion turned = Quaternion.Euler(Down, 0f, 0f);
            var from = new V3(eye.x, eye.y, eye.z);
            _parts.Areas.Present(feet.Z, eye.z, 0f);
            _parts.Floor.Present(feet, 0f);
            foreach (ZoneView zone in _parts.ZoneViews)
            {
                zone.Present(1f, from);
            }

            _parts.View.Glance(eye, turned);
            _parts.View.SeeUntil(_parts.Areas.FogEnd);
            Matrix4x4 place = Matrix4x4.TRS(eye + turned * (Ahead * Vector3.forward), Quaternion.identity, Speck * Vector3.one);
            for (int i = 0; i < ThingsAtOnce && _thing < _things.Count; i++)
            {
                Draw(_things[_thing++], place);
            }
        }

        private void Draw(in Thing thing, in Matrix4x4 place)
        {
            if (thing.Mesh == null || thing.Material == null)
            {
                return;
            }

            Mesh mesh = thing.Mesh;
            int part = thing.Part;
            if (thing.Corners == 0)
            {
                mesh = StandIn(mesh);
                part = 0;
                _standIns.Add(mesh);
            }

            var how = new RenderParams(thing.Material)
            {
                camera = _parts.View.View,
                layer = thing.Layer,
                receiveShadows = true,
                shadowCastingMode = thing.Shadows
            };
            Graphics.RenderMesh(how, mesh, part, place);
        }

        // One triangle without a size, with the same kind of vertices.
        private static Mesh StandIn(Mesh empty)
        {
            const int Corners = 3;
            const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
            var mesh = new Mesh { name = empty.name + ", one triangle" };
            mesh.SetVertexBufferParams(Corners, empty.GetVertexAttributes());
            mesh.SetIndexBufferParams(Corners, empty.indexFormat);
            for (int stream = 0; stream < mesh.vertexBufferCount; stream++)
            {
                mesh.SetVertexBufferData(new byte[Corners * mesh.GetVertexBufferStride(stream)], 0, 0, Corners * mesh.GetVertexBufferStride(stream), stream, Quiet);
            }

            mesh.SetIndexBufferData(new byte[Corners * (empty.indexFormat == IndexFormat.UInt16 ? sizeof(ushort) : sizeof(uint))], 0, 0, Corners, Quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, Corners), Quiet);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            mesh.UploadMeshData(false);
            return mesh;
        }

        // One mesh for each material and each kind of vertices, the smallest one. That is what a phone has to make ready.
        private static List<Thing> Sort(IEnumerable<Renderer> renderers)
        {
            var found = new Dictionary<(Material, int), Thing>();
            foreach (Renderer shown in renderers)
            {
                Mesh mesh = shown is SkinnedMeshRenderer skin ? skin.sharedMesh : shown.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || mesh.vertexCount == 0)
                {
                    continue;
                }

                Material[] materials = shown.sharedMaterials;
                int kind = KindOf(mesh);
                for (int part = 0; part < materials.Length && part < mesh.subMeshCount; part++)
                {
                    if (materials[part] == null)
                    {
                        continue;
                    }

                    var thing = new Thing
                    {
                        Mesh = mesh, Material = materials[part], Part = part, Corners = mesh.GetIndexCount(part), Layer = shown.gameObject.layer, Shadows = shown.shadowCastingMode
                    };
                    if (!found.TryGetValue((thing.Material, kind), out Thing other) || (thing.Corners > 0 && (other.Corners == 0 || thing.Corners < other.Corners)))
                    {
                        found[(thing.Material, kind)] = thing;
                    }
                }
            }

            return new List<Thing>(found.Values);
        }

        private static int KindOf(Mesh mesh)
        {
            var kind = new HashCode();
            for (int i = 0; i < mesh.vertexAttributeCount; i++)
            {
                VertexAttributeDescriptor value = mesh.GetVertexAttribute(i);
                kind.Add(((int)value.attribute, (int)value.format, value.dimension, value.stream));
            }

            return kind.ToHashCode();
        }

        private struct Thing
        {
            public Mesh Mesh;
            public Material Material;
            public int Part;
            public uint Corners;
            public int Layer;
            public ShadowCastingMode Shadows;
        }
    }
}
