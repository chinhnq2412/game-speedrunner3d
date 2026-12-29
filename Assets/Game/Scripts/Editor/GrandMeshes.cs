using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Makes the lit faces of all beacons of Grand Sparkway and of the two at the finish: one mesh, one draw. Pair by pair they have the numbers of
    /// <see cref="GrandPlan.Faces"/>. They are dark until a view lights them.
    /// </summary>
    internal static class GrandMeshes
    {
        private const string FaceBatch = "zone9-beacon-faces";

        /// <summary>Makes the faces and the view that lights them.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="plan">Where the beacons stand.</param>
        /// <param name="palette">All colours.</param>
        /// <param name="parent">Root of the zone, at the origin of the world.</param>
        /// <returns>The view.</returns>
        public static BeaconView Build(int zone, GrandPlan plan, PaletteData palette, Transform parent)
        {
            LampFaces faces = BuildFaces(plan, palette, parent);
            var view = faces.gameObject.AddComponent<BeaconView>();
            view.Configure(zone, faces, plan.Faces.ConvertAll(face => face.MultiplyPoint3x4(MeshSheet.LampFace)).ToArray(), GrandPlan.FinishSize);
            return view;
        }

        // LampSign.Go lights one.
        private static LampFaces BuildFaces(GrandPlan plan, PaletteData palette, Transform parent)
        {
            var sheet = new MeshSheet();
            Color32 white = palette.Colour("white");
            for (int i = 0; i < plan.Faces.Count; i++)
            {
                sheet.AddLamp(plan.Faces[i], i, white);
            }

            MeshRenderer faces = WindMeshes.Show("Faces of the beacons", parent, SceneryBatches.Refill(FaceBatch, sheet.Fill), MaterialBuilder.BeaconLamp);
            LampFaces lamps = faces.gameObject.AddComponent<LampFaces>();
            lamps.Configure(faces);
            return lamps;
        }
    }
}
