using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Makes what the presses of a zone move, and the view that moves it: one mesh with all heads, their pistons and the tabs beside them, one with
    /// the faces of the lamps, one with the light that falls through the skylights, and the shutter. The shaders SR/Press and SR/Lamp say what the numbers in these meshes mean.
    /// </summary>
    internal sealed class PressMeshes
    {
        private const string Batch = "-presses", LampBatch = "-lamp-faces", LightBatch = "-light";

        // The faces of the lamps of the wind have the shorter name in a zone that has both.
        private const string PressLampBatch = "-press-lamp-faces";
        private const float Moves = 1f, Stays = 0f, StandsUp = 2f;

        private readonly PressPlan _plan;
        private readonly string _name;
        private readonly Color32 _white;

        /// <summary>Creates the maker.</summary>
        /// <param name="plan">Where everything stands.</param>
        /// <param name="palette">All colours.</param>
        public PressMeshes(PressPlan plan, PaletteData palette)
        {
            _plan = plan;
            _name = plan.Area.ToString().ToLowerInvariant();
            _white = palette.Colour("white");
        }

        /// <summary>Names of the models that are not there yet. A box moves in their place.</summary>
        public SortedSet<string> Missing { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The faces of the lamps, which nobody sees from far away. The heads are seen from the plaza before the hall.</summary>
        public List<Renderer> Small { get; } = new List<Renderer>();

        /// <summary>Makes the meshes and the view.</summary>
        /// <param name="parent">Root of the zone, at the origin of the world.</param>
        /// <returns>The view. The game gives it the clock.</returns>
        public PressView Build(Transform parent)
        {
            Transform root = new GameObject("Presses").transform;
            root.SetParent(parent, false);
            MeshRenderer heads = WindMeshes.Show("Heads and tabs", root, Moving(), MaterialBuilder.Press);
            heads.shadowCastingMode = ShadowCastingMode.On;
            MeshRenderer faces = WindMeshes.Show("Faces of the lamps", root, Faces(), MaterialBuilder.Lamp);
            Small.Add(faces);
            LampFaces lamps = faces.gameObject.AddComponent<LampFaces>();
            lamps.Configure(faces);

            if (_plan.Shafts.Count > 0)
            {
                Small.Add(WindMeshes.Show("Light through the skylights", root, Light(), MaterialBuilder.MarkFlat));
            }

            PressView view = root.gameObject.AddComponent<PressView>();
            view.Configure(Road.NumberOf(_plan.Area), _plan.FirstHead, heads, lamps, _plan.Shutter.HasValue ? Bar(_plan.Shutter.Value, root) : null);
            return view;
        }

        private Transform Bar(Stand shutter, Transform parent)
        {
            var bar = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(shutter.Prop)), parent);
            bar.transform.SetPositionAndRotation(shutter.At, Quaternion.Euler(0f, shutter.Turn, 0f));
            foreach (MeshRenderer part in bar.GetComponentsInChildren<MeshRenderer>())
            {
                if (part.name.StartsWith(PrefabBuilder.GreyName, StringComparison.Ordinal))
                {
                    Missing.Add(shutter.Prop);
                }
            }

            return bar.transform;
        }

        private Mesh Moving()
        {
            var sheet = new MeshSheet();
            SceneryBatches.Source head = MeshSheet.ModelOf(PropList.PressHead, Missing);
            SceneryBatches.Source piston = MeshSheet.ModelOf(PropList.PressPiston, Missing);
            SceneryBatches.Source tab = MeshSheet.ModelOf(PropList.PressTab, Missing);
            for (int i = 0; i < _plan.Heads.Count; i++)
            {
                int number = _plan.FirstHead + i;
                Matrix4x4 place = _plan.Heads[i].Place;
                sheet.Add(head, place, at => new Vector4(number, Moves, at.x, 0f));
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * PressPlan.PistonOut;
                    sheet.Add(piston, place * Matrix4x4.Translate(new Vector3(x, 0f, 0f)), at => new Vector4(number, at.y > PressPlan.RodStays ? Stays : Moves, x + at.x, 0f));
                }
            }

            foreach ((Stand stand, int number) in _plan.Tabs)
            {
                sheet.Add(tab, stand.Place, _ => new Vector4(number, StandsUp, 0f, 0f));
            }

            return SceneryBatches.Refill(_name + Batch, mesh =>
            {
                sheet.Fill(mesh);

                // Unity finds the box round the heads as they lie on the floor.
                Bounds box = mesh.bounds;
                box.Encapsulate(new Vector3(box.center.x, box.max.y + PressClock.HeadUp, box.center.z));
                mesh.bounds = box;
            });
        }

        // All sheets of light in one mesh. They are drawn after everything solid, and their order does not show: they are thin and of one colour.
        private Mesh Light()
        {
            var sheet = new MeshSheet();
            SceneryBatches.Source shaft = MeshSheet.ModelOf(PropList.HallShaft, Missing);
            foreach (Stand stand in _plan.Shafts)
            {
                sheet.Add(shaft, stand.Place, _ => Vector4.zero);
            }

            return SceneryBatches.Refill(_name + LightBatch, sheet.Fill);
        }

        private Mesh Faces()
        {
            var sheet = new MeshSheet();
            foreach ((Stand post, int pair) in _plan.Lamps)
            {
                sheet.AddLamp(post.Place, pair, _white);
            }

            return SceneryBatches.Refill(_name + (_plan.InHall ? LampBatch : PressLampBatch), sheet.Fill);
        }
    }
}
