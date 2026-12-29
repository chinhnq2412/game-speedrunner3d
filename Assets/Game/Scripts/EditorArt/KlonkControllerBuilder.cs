using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Builds the animator controller of Klonk from his eleven clips: one state for each clip, named like it, and no transitions, because
    /// KlonkView follows Klonk's clock and names the state itself. The asset is refilled in place, so its GUID stays.
    /// </summary>
    public static class KlonkControllerBuilder
    {
        /// <summary>The controller.</summary>
        public const string ControllerPath = ArtFiles.ArtFolder + "/Animation/SR_Klonk.controller";

        // The first one is the state at the start. Audit compares the names with those of KlonkView, which this assembly does not see.
        private static readonly string[] Clips =
        {
            "klonk-stand", "klonk-walk", "klonk-lift", "klonk-stomp", "klonk-stuck", "klonk-spring", "klonk-sit", "klonk-drop", "klonk-run", "klonk-throw", "klonk-cheer"
        };

        private const int ColumnWidth = 260, RowHeight = 60;

        /// <summary>Builds the controller and lets an exception pass.</summary>
        /// <returns>The controller.</returns>
        internal static AnimatorController BuildAll()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            RunnerControllerBuilder.Clear(controller);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            for (int i = 0; i < Clips.Length; i++)
            {
                AnimatorState state = machine.AddState(Clips[i], new Vector3(ColumnWidth, i * RowHeight));
                state.motion = RunnerControllerBuilder.Clip(Clips[i]);
                state.writeDefaultValues = true;
                if (i == 0)
                {
                    machine.defaultState = state;
                }
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[SpeedRunner] animator of Klonk: " + machine.states.Length + " states");
            return controller;
        }
    }
}
