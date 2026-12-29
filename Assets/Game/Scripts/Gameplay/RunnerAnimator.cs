using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The body of one runner, on the root of its model: place, pose, face, scarf and detail level. It decides nothing; it shows a
    /// <see cref="RunnerLook"/>. The animator is moved by hand, so a pause and the hold of a knock-out are exact, the foot that is
    /// seen is the foot that presses the key, and far co-players cost less.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunnerAnimator : MonoBehaviour
    {
        /// <summary>Parameters of SR_Runner.controller, all of them floats.</summary>
        public const string SpeedName = "Speed", StrideName = "Stride", LeanName = "Lean";

        /// <summary>Names of the states of layer 0, in the order of <see cref="RunnerPose"/>.</summary>
        public static readonly string[] StateNames =
        {
            "Idle", "Gait", "JumpStart", "JumpRise", "JumpFall", "Land", "KnockOut", "Tumble", "Cheer", "Wave", "Sit"
        };

        private const int LeanLayer = 1;
        private const float NearRate = 1f / 30f, FarRate = 1f / 15f;
        private const float ScarfFrom = 1f, ScarfFlies = 13f;

        // At 0 the two tails hang flat on the back and touch, like an apron. At rest a breath of wind keeps them apart and off the pack.
        private const float ScarfRests = 24f;
        private const float OpenMouthFrom = 16f;
        private const float RateTolerance = 1e-3f;
        private const string BodyPart = "Body", ScarfPart = "Scarf", FarPart = "Far";
        private const string OpenShape = "open", DizzyShape = "dizzy", StreamShape = "stream";

        // Speeds of the clips run, sprint and bound, as in the blend tree of the state Gait.
        private static readonly float[] GaitSpeeds = { 6f, 12f, 24f };

        // Seconds in which a pose comes in.
        private static readonly float[] Blends = { 0.15f, 0.1f, 0.04f, 0.1f, 0.15f, 0.04f, 0.04f, 0.04f, 0.12f, 0.12f, 0.25f };
        private static readonly int[] StateIds = Array.ConvertAll(StateNames, Animator.StringToHash);
        private static readonly int SpeedId = Animator.StringToHash(SpeedName);
        private static readonly int StrideId = Animator.StringToHash(StrideName);
        private static readonly int LeanId = Animator.StringToHash(LeanName);
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        [Tooltip("The clips run, sprint and bound: one loop is two steps, the left foot lands at its start.")]
        [SerializeField] private AnimationClip[] _gaits = Array.Empty<AnimationClip>();

        private Animator _animator;
        private Renderer[] _full = Array.Empty<Renderer>();
        private Renderer[] _simple = Array.Empty<Renderer>();
        private SkinnedMeshRenderer _face;
        private SkinnedMeshRenderer _scarf;
        private GaitFeet _soles;
        private MaterialPropertyBlock _block;
        private int _open = -1;
        private int _dizzy = -1;
        private int _stream = -1;
        private float _openShown;
        private float _dizzyShown;
        private float _streamShown;
        private float _opacity = 1f;
        private float _waited;
        private bool _fades;
        private bool _leans;
        private bool _started;
        private bool _simpleShown;

        /// <summary>Gets the pose that is shown or comes in.</summary>
        public RunnerPose Pose { get; private set; }

        /// <summary>Gets whether any part of the body is drawn.</summary>
        public bool Shown { get; private set; }

        /// <summary>Sets the clips. For the builder of the scene and for tests.</summary>
        /// <param name="gaits">run, sprint and bound, in this order.</param>
        public void Configure(AnimationClip[] gaits)
        {
            _gaits = gaits;
        }

        /// <summary>Finds the parts of the model and measures its steps. Call it once, before the first picture.</summary>
        /// <param name="castsShadow">True for Tavi; the crew has a soft shade below its feet only.</param>
        /// <exception cref="MissingReferenceException">The clips or the animator controller are missing.</exception>
        public void Prepare(bool castsShadow)
        {
            _animator = GetComponent<Animator>();
            if (_gaits == null || _gaits.Length != GaitSpeeds.Length || Array.Exists(_gaits, clip => clip == null))
            {
                throw new MissingReferenceException(name + " needs the clips run, sprint and bound.");
            }

            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                throw new MissingReferenceException(name + " needs an Animator with SR_Runner.controller.");
            }

            FindParts(castsShadow);
            _block = new MaterialPropertyBlock();
            _soles = new GaitFeet(transform, _gaits);
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.Rebind();
            _leans = _animator.layerCount > LeanLayer;

            // From here on only this component moves it.
            _animator.enabled = false;
            Shown = true;
            SetShown(false);
        }

        /// <summary>Gives the place of a sole at the moment it lands.</summary>
        /// <param name="speed">Speed of the runner in m/s.</param>
        /// <param name="left">The left foot, else the right one.</param>
        /// <returns>Metres from the runner's place: x to the right, y ahead.</returns>
        public Vector2 SoleAt(float speed, bool left)
        {
            if (speed <= GaitSpeeds[0])
            {
                return _soles.At(0, left);
            }

            int upper = speed < GaitSpeeds[1] ? 1 : 2;
            float share = Mathf.InverseLerp(GaitSpeeds[upper - 1], GaitSpeeds[upper], speed);
            return Vector2.Lerp(_soles.At(upper - 1, left), _soles.At(upper, left), share);
        }

        /// <summary>Switches the whole body on or off.</summary>
        /// <param name="shown">True draws it.</param>
        public void SetShown(bool shown)
        {
            if (shown == Shown)
            {
                return;
            }

            Shown = shown;
            _started &= shown;
            ShowParts();
        }

        /// <summary>Shows the runner in a picture.</summary>
        /// <param name="look">The runner.</param>
        /// <param name="rank">How much detail it gets.</param>
        /// <param name="opacity">1 solid, 0 gone. Without a shader that can do it the body stays solid until it is gone.</param>
        /// <param name="dt">Seconds since the last picture; 0 holds the pose.</param>
        public void Present(in RunnerLook look, RunnerRank rank, float opacity, float dt)
        {
            SetShown(opacity > 0f);
            if (!Shown)
            {
                return;
            }

            transform.SetPositionAndRotation(look.Feet, Quaternion.Euler(0f, look.Yaw, 0f));
            bool simple = rank == RunnerRank.CrewFar && _simple.Length > 0;
            if (simple != _simpleShown)
            {
                _simpleShown = simple;
                ShowParts();
            }

            SetOpacity(opacity);
            if (dt <= 0f && _started)
            {
                return;
            }

            Move(look, rank, dt);
            Paint(look);
        }

        private void Move(in RunnerLook look, RunnerRank rank, float dt)
        {
            _waited += dt;
            float rate = rank == RunnerRank.Tavi ? 0f : rank == RunnerRank.CrewNear ? NearRate : FarRate;
            if (_started && _waited + RateTolerance < rate)
            {
                return;
            }

            RunnerPose pose = RunnerPoses.Of(look);
            if (!_started)
            {
                _animator.Play(StateIds[(int)pose], 0, 0f);
            }
            else if (pose != Pose)
            {
                _animator.CrossFadeInFixedTime(StateIds[(int)pose], Blends[(int)pose], 0, 0f);
            }

            _started = true;
            Pose = pose;
            _animator.SetFloat(SpeedId, pose == RunnerPose.Gait && look.State.Mode == RunnerMode.Ring ? look.TopSpeed : look.Speed);
            _animator.SetFloat(StrideId, look.Stride);
            if (_leans)
            {
                _animator.SetFloat(LeanId, look.Lean < 0f ? -1f : 1f);
                _animator.SetLayerWeight(LeanLayer, Mathf.Min(1f, Mathf.Abs(look.Lean)));
            }

            _animator.Update(_waited);
            _waited = 0f;
        }

        private void Paint(in RunnerLook look)
        {
            bool dizzy = Pose == RunnerPose.KnockOut || Pose == RunnerPose.Tumble;
            bool open = !dizzy && (Pose == RunnerPose.JumpRise || Pose == RunnerPose.JumpFall || Pose == RunnerPose.Cheer || Pose == RunnerPose.Wave
                || Pose == RunnerPose.Sit || (Pose == RunnerPose.Gait && look.Speed > OpenMouthFrom));
            Weigh(_face, _dizzy, dizzy ? 100f : 0f, ref _dizzyShown);
            Weigh(_face, _open, open ? 100f : 0f, ref _openShown);
            float speed = look.State.Mode == RunnerMode.Ring && Pose == RunnerPose.Gait ? look.TopSpeed : look.Speed;
            Weigh(_scarf, _stream, Mathf.Lerp(ScarfRests, 100f, Mathf.InverseLerp(ScarfFrom, ScarfFlies, speed)), ref _streamShown);
        }

        private static void Weigh(SkinnedMeshRenderer part, int shape, float weight, ref float shown)
        {
            if (part != null && shape >= 0 && Mathf.Abs(weight - shown) > 0.5f)
            {
                shown = weight;
                part.SetBlendShapeWeight(shape, weight);
            }
        }

        private void SetOpacity(float opacity)
        {
            if (!_fades || Mathf.Abs(opacity - _opacity) < 0.004f)
            {
                return;
            }

            // Without a block the runners of the same material stay in one batch.
            _opacity = opacity;
            bool solid = opacity > 0.995f;
            _block.SetFloat(OpacityId, opacity);
            foreach (Renderer part in _full)
            {
                part.SetPropertyBlock(solid ? null : _block);
            }

            foreach (Renderer part in _simple)
            {
                part.SetPropertyBlock(solid ? null : _block);
            }
        }

        private void ShowParts()
        {
            foreach (Renderer part in _full)
            {
                part.enabled = Shown && !_simpleShown;
            }

            foreach (Renderer part in _simple)
            {
                part.enabled = Shown && _simpleShown;
            }
        }

        private void FindParts(bool castsShadow)
        {
            var full = new List<Renderer>();
            var simple = new List<Renderer>();
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                bool far = part.name.EndsWith(FarPart, StringComparison.Ordinal);
                (far ? simple : full).Add(part);
                part.shadowCastingMode = castsShadow && !far ? ShadowCastingMode.On : ShadowCastingMode.Off;
                _fades |= part.sharedMaterial != null && part.sharedMaterial.HasProperty(OpacityId);
                if (part is SkinnedMeshRenderer skin && skin.sharedMesh != null && !far)
                {
                    if (part.name == BodyPart)
                    {
                        _face = skin;
                        _open = ShapeOf(skin.sharedMesh, OpenShape);
                        _dizzy = ShapeOf(skin.sharedMesh, DizzyShape);
                    }

                    int stream = ShapeOf(skin.sharedMesh, StreamShape);
                    if (stream >= 0 || part.name == ScarfPart)
                    {
                        _scarf = skin;
                        _stream = stream >= 0 ? stream : skin.sharedMesh.blendShapeCount > 0 ? 0 : -1;
                    }
                }
            }

            _full = full.ToArray();
            _simple = simple.ToArray();
        }

        // Some importers write the name of the shape group in front.
        private static int ShapeOf(Mesh mesh, string shape)
        {
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                if (mesh.GetBlendShapeName(i).EndsWith(shape, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
