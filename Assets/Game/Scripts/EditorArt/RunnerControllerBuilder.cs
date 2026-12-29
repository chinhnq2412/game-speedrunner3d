using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Builds the one animator controller of all nine runners from the clips of clips.json, as DevTools/world-wiring.md section 4 asks
    /// for it: a state for each pose and no transitions, because the game names the state and the length of the blend itself.
    /// The asset is refilled in place, so its GUID stays.
    /// </summary>
    /// <remarks>
    /// UNITY_PLAN.md section 3.2 names the parameters Speed, Rise, Grounded, Mode and Emote. The game reads the last four in code and
    /// chooses the state from them, so the controller has only what a clip needs: Speed blends the three gaits, Stride is the time in
    /// their loop of two steps, Lean the bend to a side. This assembly does not see the game, so the names stand here a second time;
    /// Audit compares them with the constants of RunnerAnimator. The way of clearing a controller follows AnimationLibraryBuilder of
    /// com.gamefactory.gamekit.
    /// </remarks>
    public static class RunnerControllerBuilder
    {
        /// <summary>The controller.</summary>
        public const string ControllerPath = ArtFiles.ArtFolder + "/Animation/SR_Runner.controller";

        /// <summary>Names of the parameters.</summary>
        public const string Speed = "Speed", Stride = "Stride", Lean = "Lean";

        /// <summary>Name of the first layer, and of the layer with the bend to a side and its only state.</summary>
        public const string BaseLayer = "Base", LeanLayer = "Lean";

        /// <summary>Name of the state with the three gaits.</summary>
        public const string GaitState = "Gait";

        /// <summary>States of the first layer with one clip each. The first one is the state at the start.</summary>
        internal static readonly (string State, string Clip)[] Poses =
        {
            ("Idle", "idle"), ("JumpStart", "jump-start"), ("JumpRise", "jump-rise"), ("JumpFall", "jump-fall"), ("Land", "land"),
            ("KnockOut", "knock-out"), ("Tumble", "crew-tumble"), ("Cheer", "cheer"), ("Wave", "crew-wave"), ("Sit", "sit-snow")
        };

        private const float RunAt = 6f, SprintAt = 12f, BoundAt = 24f;
        private const int ColumnWidth = 260, RowHeight = 60;

        /// <summary>Builds the controller. Safe to run more than once. Editor main thread only.</summary>
        public static void Build()
        {
            ArtFiles.Run("RunnerControllerBuilder.Build", () => BuildAll());
        }

        /// <summary>Loads a clip by its name in clips.json.</summary>
        /// <param name="name">Name of the clip.</param>
        /// <returns>The clip.</returns>
        /// <exception cref="FileNotFoundException">clips.json does not name it, or its file does not hold it.</exception>
        public static AnimationClip Clip(string name)
        {
            ClipEntry entry = Array.Find(ArtFiles.Read<ClipsFile>(ArtFiles.ClipsPath).clips, found => found.name == name);
            string path = ArtFiles.ArtFolder + "/Animation/" + (entry != null ? entry.file : "?") + ".fbx";
            AnimationClip clip = entry == null ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(found => found.name == name);
            return clip != null ? clip : throw new FileNotFoundException("no clip " + name + " in " + path);
        }

        /// <summary>Builds the controller and lets an exception pass.</summary>
        /// <returns>The controller.</returns>
        internal static AnimatorController BuildAll()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            Clear(controller);
            controller.parameters = new[] { Number(Speed), Number(Stride), Number(Lean) };
            while (controller.layers.Length < 2)
            {
                controller.AddLayer(LeanLayer);
            }

            // The property gives a copy: it has to be written back.
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].name = BaseLayer;
            layers[1].name = LeanLayer;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Additive;
            layers[1].defaultWeight = 0f;
            controller.layers = layers;

            AnimatorStateMachine poses = controller.layers[0].stateMachine;
            for (int i = 0; i < Poses.Length; i++)
            {
                AnimatorState state = poses.AddState(Poses[i].State, new Vector3(ColumnWidth, i * RowHeight));
                state.motion = Clip(Poses[i].Clip);
                state.writeDefaultValues = true;
                if (i == 0)
                {
                    poses.defaultState = state;
                }
            }

            AnimatorState gait = Blend(controller, 0, GaitState, Speed, ("run", RunAt), ("sprint", SprintAt), ("bound", BoundAt));
            gait.timeParameterActive = true;
            gait.timeParameter = Stride;
            controller.layers[1].stateMachine.defaultState = Blend(controller, 1, LeanLayer, Lean, ("lean-left", -1f), ("lean-right", 1f));
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[SpeedRunner] animator: " + controller.layers.Sum(layer => layer.stateMachine.states.Length) + " states, " + controller.parameters.Length +
                      " parameters, " + controller.animationClips.Distinct().Count() + " clips");
            return controller;
        }

        private static AnimatorControllerParameter Number(string name)
        {
            return new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float };
        }

        private static AnimatorState Blend(AnimatorController controller, int layer, string name, string parameter, params (string Clip, float At)[] parts)
        {
            AnimatorState state = controller.CreateBlendTreeInController(name, out BlendTree tree, layer);
            tree.name = name;
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = parameter;
            tree.useAutomaticThresholds = false;
            foreach ((string clip, float at) in parts)
            {
                tree.AddChild(Clip(clip), at);
            }

            state.writeDefaultValues = true;
            return state;
        }

        /// <summary>Empties the state machines and removes what earlier builds left inside the asset.</summary>
        /// <param name="controller">The controller.</param>
        internal static void Clear(AnimatorController controller)
        {
            var kept = new HashSet<UnityEngine.Object> { controller };
            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                AnimatorStateMachine machine = layer.stateMachine;
                kept.Add(machine);
                foreach (AnimatorStateTransition way in machine.anyStateTransitions)
                {
                    machine.RemoveAnyStateTransition(way);
                }

                foreach (ChildAnimatorState child in machine.states)
                {
                    machine.RemoveState(child.state);
                }
            }

            foreach (UnityEngine.Object part in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller)))
            {
                if (part != null && !kept.Contains(part) && (part is BlendTree || part is AnimatorState || part is AnimatorTransitionBase))
                {
                    UnityEngine.Object.DestroyImmediate(part, true);
                }
            }
        }
    }
}
