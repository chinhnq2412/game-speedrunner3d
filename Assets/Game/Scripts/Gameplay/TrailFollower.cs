using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Lets the trail that Tavi wears fly behind him and behind every co-player in the picture; without a trail nobody has one
    /// (ART_DIRECTION.md section 3). It reads the runners as the picture shows them and changes nothing in the rules.
    /// </summary>
    public sealed class TrailFollower
    {
        // A co-player that fades away near the camera leaves nothing more behind.
        private const float SolidEnough = 0.9f;

        private readonly SessionParts _parts;

        /// <summary>Connects the runners.</summary>
        /// <param name="parts">The session's parts.</param>
        public TrailFollower(SessionParts parts)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
        }

        /// <summary>Forgets all pieces, after everybody was put somewhere.</summary>
        public void Cut()
        {
            _parts.Trails.Pieces.Clear();
        }

        /// <summary>Shows the trails of a picture. Call it after the bodies.</summary>
        /// <param name="tavi">Tavi in this picture.</param>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="dt">Seconds since the last picture; 0 holds everything.</param>
        public void Present(in RunnerLook tavi, V3 eye, float dt)
        {
            ProgressData save = _parts.Progress.Current;
            TrailPieces pieces = _parts.Trails.Pieces;
            var worn = (TrailKind)save.trailWorn;
            pieces.LessMotion = save.lessMotion;
            pieces.Tick(dt);
            Follow(pieces, 0, worn, RunnerRank.Tavi, tavi, dt);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewView view = _parts.CrewView.Shown[id];
                bool seen = view.Drawn && _parts.CrewView.OpacityOf(id) >= SolidEnough;
                Follow(pieces, id + 1, seen ? worn : TrailKind.None, view.Rank, _parts.CrewView.LookOf(id), dt);
            }

            _parts.Trails.Present(eye);
        }

        private void Follow(TrailPieces pieces, int runner, TrailKind worn, RunnerRank rank, in RunnerLook look, float dt)
        {
            RunnerMode mode = look.State.Mode;
            bool ring = mode == RunnerMode.Ring && look.RingTime > RunnerMotion.RingUnfold;
            if (worn == TrailKind.None || (!ring && mode != RunnerMode.Run && mode != RunnerMode.Air))
            {
                pieces.Stop(runner);
                return;
            }

            float turn = look.Yaw * Mathf.Deg2Rad;
            var ahead = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
            pieces.Follow(runner, worn, rank, look.Feet, ahead, ring ? 0f : look.Speed, ring ? look.TopSpeed : look.Speed, dt);
        }
    }
}
