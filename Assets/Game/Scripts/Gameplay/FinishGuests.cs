using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The co-players at the end of the road. Those who are not on it wait on the steps of the Crown and wave as Tavi comes up the last stretch.
    /// Once he is over the line, five of them come to him on the keys, those who ran with him first, and hop round him by turns; the others
    /// cheer on the steps (concept 12). They are only a picture. The director knows nothing of it, and nobody can run into them.
    /// </summary>
    public sealed class FinishGuests
    {
        /// <summary>Most co-players round Tavi on the keys.</summary>
        public const int OnKeys = 5;

        // They take their places while the Crown is far out of sight, are drawn from here on, and wave when he is so near: metres to the steps.
        private const float OpensAtM = 440f, SeenFrom = 120f, WavesWithin = 90f;

        // Metres from the camera of the finish to the steps, about: they look there.
        private const float LooksAt = 15f;

        // Crew setting "a few" and "all": how many there are, those on the road counted in.
        private const int Few = 3, All = CrewRoster.Count;

        // The first ones on the keys are drawn as finely as the nearest ones on the road.
        private const int Fine = 3;

        // One after the other they begin to cheer: whole rounds of the clip, then a rest. With "Less motion" they wave instead.
        private const float CheersFrom = 0.4f, EachLater = 0.16f, HopsFrom = 1.2f, HopsLater = 0.22f, CheerLasts = 3.6f, CheersEvery = 4.8f, WaveLasts = 1.2f;

        // How they come to him: m/s at the start of a braking run and the most seconds of it, seconds after which those on the steps set off,
        // metres of a step, the farthest place before the line from which somebody comes, and seconds in which one turns to the camera and gets
        // his breath back.
        private const float FromSteps = 11f, Slowest = 12f, LongestRun = 2.5f, SetsOff = 0.25f, StepM = 1.5f, Farthest = 25f, Turns = 0.3f, Rests = 0.1f;

        // Whoever crosses the line in the air comes down so fast, half of it in m/s². So many metres aside is worse the next key of the list.
        private const float Falls = 15f, NextBest = 0.5f;

        // Metres to the side within which they come up the road; farther than any road is long.
        private const float Aside = 5f, OutOfSight = 1e5f;

        private const float LongAgo = 10f;
        private const int Nowhere = -1;

        // The steps of the model crown-near (sr_grand_props.py): round, with their middle in the axis of the tower.
        private const float Tread = 1.3f, Rise = 0.35f, Top = 9.1f, Axis = 11.7f;
        private const int Steps = 3;

        // Where they wait: metres to the right in the picture of the finish, and the step from 0. The first three stay there; from the camera they
        // are seen between those on the keys. Klonk has the right side.
        private static readonly (float Right, int Step)[] Waiting = { (2.5f, 2), (-4.4f, 1), (-2.3f, 2), (-3.1f, 0), (4.2f, 1), (-5.9f, 0), (3f, 0), (-1.5f, 0) };
        private const int Stay = 3;

        // Where they hop: metres to the right and m on the Crown, each on a key of its own. Two before him to the sides, three beside him and
        // behind; from the camera nobody is before his face or his Medal.
        private static readonly (float Right, float M)[] Keys = { (-2.6f, 9.7f), (2.6f, 9.7f), (-2.1f, 11f), (2.6f, 13f), (-1.6f, 13f) };

        private readonly CourseMap _course;
        private readonly V3 _foot;
        private readonly int[] _waits = new int[CrewRoster.Count];
        private readonly Way[] _ways = new Way[CrewRoster.Count];
        private readonly bool[] _taken = new bool[OnKeys];
        private bool _open;
        private bool _finished;
        private bool _still;
        private int _most;
        private float _away;
        private float _before;
        private float _now;

        /// <summary>Finds the steps.</summary>
        /// <param name="course">A road with the Crown.</param>
        public FinishGuests(CourseMap course)
        {
            _course = course;
            _foot = course.ToWorld(AreaId.Crown, course.Data(AreaId.Crown).steps.m, 0f);
            Cut();
        }

        /// <summary>A foot of a co-player came down on the keys: its number, how it is, and whether it was a hop.</summary>
        public event Action<int, RunnerState, bool> Trod;

        /// <summary>Gets how many there are, on the steps and, after the finish, on the keys.</summary>
        public int Count { get; private set; }

        /// <summary>Sends all of them away.</summary>
        public void Cut()
        {
            _open = false;
            _finished = false;
            Count = 0;
            _before = 0f;
            _now = 0f;
            Array.Fill(_waits, Nowhere);
            Array.Clear(_ways, 0, _ways.Length);
        }

        /// <summary>Takes a fixed step.</summary>
        /// <param name="finished">Tavi is over the line.</param>
        /// <param name="seconds">Seconds since then.</param>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="crew">The director.</param>
        /// <param name="mode">Crew setting: 0 none, 1 a few, 2 all.</param>
        /// <param name="lessMotion">Setting: they are at their places at once, and wave there.</param>
        public void Follow(bool finished, float seconds, in RunnerState tavi, CrewDirector crew, int mode, bool lessMotion)
        {
            bool near = tavi.Area == AreaId.Crown || (tavi.Area == AreaId.Zone9 && tavi.M >= OpensAtM);
            if (near != _open)
            {
                Cut();
                _open = near;
                Invite(crew, !near || mode <= 0 ? 0 : mode == 1 ? Few : All);
            }

            _still = lessMotion;
            _away = _foot.Z - tavi.Feet.Z;
            _before = _now;
            _now = seconds;
            if (_open && finished && !_finished)
            {
                _finished = true;
                _before = _now;
                Gather(crew, tavi);
            }

            if (_finished && Trod != null)
            {
                for (int id = 0; id < _ways.Length; id++)
                {
                    Listen(id);
                }
            }
        }

        /// <summary>Lets a fixed step pass in which everybody holds still.</summary>
        public void Hold()
        {
            _before = _now;
        }

        /// <summary>Tells whether a co-player belongs to the finish now, wherever the director has it.</summary>
        /// <param name="id">Number in the roster.</param>
        /// <returns>True from the finish on.</returns>
        public bool Leads(int id)
        {
            return _finished && _ways[id].Goes;
        }

        /// <summary>Gives a co-player on the steps or on the keys.</summary>
        /// <param name="id">Number in the roster.</param>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="look">How it looks in this picture.</param>
        /// <param name="rank">How finely it is drawn.</param>
        /// <returns>False when it is not there.</returns>
        public bool TryLook(int id, float share, out RunnerLook look, out RunnerRank rank)
        {
            look = default;
            rank = RunnerRank.CrewFar;
            if (Leads(id))
            {
                rank = _ways[id].Key != Nowhere && _ways[id].Key < Fine ? RunnerRank.CrewNear : rank;
                look = LookAt(id, Mathf.Lerp(_before, _now, share));
                return true;
            }

            int place = _waits[id];
            if (place == Nowhere || _away > SeenFrom)
            {
                return false;
            }

            Vector3 at = OnStep(place, out float yaw);
            look = Standing(at, yaw);
            look.Emote = _away < WavesWithin && place % 2 == 0 ? CrewEmote.Wave : CrewEmote.None;
            return true;
        }

        private static RunnerLook Standing(Vector3 at, float yaw)
        {
            return new RunnerLook
            {
                Feet = at, Yaw = yaw, TopSpeed = Slowest, LandTime = LongAgo, Crew = true,
                State = new RunnerState { Area = AreaId.Crown, Mode = RunnerMode.Run, Grounded = true, Feet = new V3(at.x, at.y, at.z), Yaw = yaw }
            };
        }

        // Whoever runs on the road is not here.
        private void Invite(CrewDirector crew, int most)
        {
            _most = most;
            int left = most;
            for (int id = 0; id < _waits.Length; id++)
            {
                left -= crew.Crew[id].Drawn ? 1 : 0;
            }

            // First those who cheered him on from the terrace before the chase: they took the lift. Then the others.
            for (int i = 0; i < crew.TerraceGuests.Count; i++)
            {
                Seat(crew, crew.TerraceGuests[i], left);
            }

            for (int id = 0; id < _waits.Length; id++)
            {
                Seat(crew, id, left);
            }
        }

        private void Seat(CrewDirector crew, int id, int most)
        {
            if (Count < most && _waits[id] == Nowhere && !crew.Crew[id].Drawn)
            {
                _waits[id] = Count++;
            }
        }

        // Tavi is over the line. Whoever ran with him comes first, the nearest one at the head, then those on the steps, until five are on the keys.
        private void Gather(CrewDirector crew, in RunnerState tavi)
        {
            Array.Clear(_taken, 0, _taken.Length);
            int keys = 0;
            int stairs = 0;
            Count = 0;
            for (int id = NextRunner(crew, tavi); id != Nowhere; id = NextRunner(crew, tavi))
            {
                RunnerState state = crew.Crew[id].State;
                _waits[id] = Nowhere;
                float behind = _course.ToWorld(AreaId.Crown, -Farthest, 0f).Z;
                var from = new Vector3(Mathf.Clamp(state.Feet.X, -Aside, Aside), state.Feet.Y, state.Feet.Z);
                if (from.z < behind)
                {
                    from.z = behind;
                    from.y = HeightAt(from);
                }

                int key = keys < OnKeys ? FreeKey(from) : Nowhere;
                keys += key == Nowhere ? 0 : 1;
                stairs = FreeStair(stairs);
                Send(id, from, 0f, Mathf.Max(Slowest, RunnerTrack.SpeedOf(state)), key, stairs);
                stairs += key == Nowhere ? 1 : 0;
            }

            // First those who do not stay on the steps, then the others for as long as a key is free.
            for (int i = 0; i < Waiting.Length; i++)
            {
                int place = (i + Stay) % Waiting.Length;
                int id = Array.IndexOf(_waits, place);
                if (id != Nowhere)
                {
                    Vector3 from = OnStep(place, out _);
                    int key = keys < OnKeys ? FreeKey(from) : Nowhere;
                    Send(id, from, key == Nowhere ? 0f : SetsOff + (EachLater * keys), FromSteps, key, place);
                    keys += key == Nowhere ? 0 : 1;
                }
            }
        }

        // Those in the picture first. Whom he has outrun since the others took their places comes up from behind the camera, until all are there
        // that the setting asks for.
        private int NextRunner(CrewDirector crew, in RunnerState tavi)
        {
            int next = Nowhere;
            int there = Count;
            float least = float.MaxValue;
            for (int id = 0; id < _ways.Length; id++)
            {
                bool drawn = crew.Crew[id].Drawn;
                there += _waits[id] != Nowhere && !drawn ? 1 : 0;
                float apart = Mathf.Abs(crew.Crew[id].State.Feet.Z - tavi.Feet.Z) + (drawn ? 0f : OutOfSight);
                if ((drawn || _waits[id] == Nowhere) && !_ways[id].Goes && apart < least)
                {
                    least = apart;
                    next = id;
                }
            }

            return next != Nowhere && (crew.Crew[next].Drawn || there < _most) ? next : Nowhere;
        }

        // A free key on the side from which one comes, so that no two run through each other or through Tavi; of two like that the better one.
        private int FreeKey(Vector3 from)
        {
            int best = Nowhere;
            float least = float.MaxValue;
            for (int key = 0; key < Keys.Length; key++)
            {
                float aside = Mathf.Abs(OnKey(key).x - from.x) + (key * NextBest);
                if (!_taken[key] && aside < least)
                {
                    least = aside;
                    best = key;
                }
            }

            _taken[best] = true;
            return best;
        }

        // The next place on the steps where nobody waits.
        private int FreeStair(int place)
        {
            while (Array.IndexOf(_waits, place) >= 0)
            {
                place++;
            }

            return place;
        }

        private void Send(int id, Vector3 from, float leaves, float speed, int key, int place)
        {
            Vector3 to = key == Nowhere ? OnStep(place, out _) : OnKey(key);
            float away = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            _ways[id] = new Way
            {
                Goes = true, Key = key, Place = place, From = from, To = to, Away = away, Lift = Mathf.Max(0f, from.y - HeightAt(from)),
                Leaves = _still ? 0f : leaves, Takes = _still ? 0f : Mathf.Min(LongestRun, 2f * away / speed)
            };
            Count++;
        }

        // Everything about one of them follows from the seconds since the finish.
        private RunnerLook LookAt(int id, float seconds)
        {
            Way way = _ways[id];
            float share = way.Covered(seconds);
            Vector3 along = way.To - way.From;
            Vector3 at = Vector3.Lerp(way.From, way.To, share);
            at.y = HeightAt(at) + (_still ? 0f : Mathf.Max(0f, way.Lift - (Falls * seconds * seconds)));
            float faces = Facing(way);
            float yaw = way.Takes <= 0f ? faces : Mathf.LerpAngle(Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg, faces, Mathf.SmoothStep(0f, 1f, (seconds - way.Arrives) / Turns));
            RunnerLook look = Standing(at, yaw);
            look.Speed = seconds < way.Leaves || seconds >= way.Arrives ? 0f : 2f * way.Away / way.Takes * (1f - ((seconds - way.Leaves) / way.Takes));
            look.Stride = Mathf.Repeat(0.5f * share * way.Away / StepM, 1f);
            if (way.Takes > 0f && way.Away > 0f)
            {
                look.State.Velocity = new V3(along.x / way.Away * look.Speed, 0f, along.z / way.Away * look.Speed);
            }

            look.Emote = EmoteOf(way, seconds);
            return look;
        }

        private int EmoteOf(in Way way, float seconds)
        {
            float since = seconds - Begins(way);
            return since < 0f ? CrewEmote.None
                : _still ? Mathf.Repeat(since, CheersEvery) < WaveLasts ? CrewEmote.Wave : CrewEmote.None
                : Mathf.Repeat(since, CheersEvery) < CheerLasts ? CrewEmote.Cheer : CrewEmote.None;
        }

        private static float Begins(in Way way)
        {
            return way.Key == Nowhere ? Mathf.Max(way.Arrives, CheersFrom + (way.Place * EachLater)) : Mathf.Max(way.Arrives + Rests, HopsFrom + (way.Key * HopsLater));
        }

        // Its feet on the keys in this step: those of its run, and those of its hops.
        private void Listen(int id)
        {
            Way way = _ways[id];
            if (!way.Goes || way.Key == Nowhere || _still)
            {
                return;
            }

            float metres = way.Away / StepM;
            bool steps = _now < way.Arrives && Mathf.FloorToInt(way.Covered(_now) * metres) > Mathf.FloorToInt(way.Covered(_before) * metres);
            float begins = Begins(way);
            bool lands = FinishWalk.LandingsIn(_now - begins, CheerLasts, CheersEvery) > FinishWalk.LandingsIn(_before - begins, CheerLasts, CheersEvery);
            if (steps || lands)
            {
                RunnerState state = LookAt(id, _now).State;
                if (state.Feet.Y < _foot.Y + (0.5f * Rise))
                {
                    Trod(id, state, lands);
                }
            }
        }

        private float Facing(in Way way)
        {
            if (way.Key == Nowhere)
            {
                OnStep(way.Place, out float yaw);
                return yaw;
            }

            Vector3 eye = FinishWalk.Stand(_course).At;
            return Mathf.Atan2(eye.x - way.To.x, eye.z - way.To.z) * Mathf.Rad2Deg;
        }

        private Vector3 OnKey(int key)
        {
            V3 at = _course.ToWorld(AreaId.Crown, Keys[key].M, -Keys[key].Right);
            return new Vector3(at.X, at.Y, at.Z);
        }

        private Vector3 OnStep(int place, out float yaw)
        {
            (float right, int step) = Waiting[place];
            float round = Top + ((Steps - 1 - step) * Tread) - (0.5f * Tread);
            float back = Axis - Mathf.Sqrt((round * round) - (right * right));
            yaw = 180f + (Mathf.Atan2(right, LooksAt + back) * Mathf.Rad2Deg);
            return new Vector3(_foot.X + right, _foot.Y + ((step + 1) * Rise), _foot.Z + back);
        }

        // Up and down the steps as over a ramp through the middle of each.
        private float HeightAt(Vector3 at)
        {
            float round = new Vector2(at.x - _foot.X, at.z - _foot.Z - Axis).magnitude;
            float steps = Mathf.Clamp((Top + ((Steps - 0.5f) * Tread) - round) / Tread, 0f, Steps);
            return steps > 0f || !_course.TryGround(at.x, at.z, out GroundHit ground) ? _foot.Y + (Rise * steps) : ground.Y;
        }

        // From a place to another one in a braking run; without one it is there at once.
        private struct Way
        {
            public bool Goes;
            public int Key, Place;
            public Vector3 From, To;
            public float Away, Lift, Leaves, Takes;

            public readonly float Arrives => Leaves + Takes;

            public readonly float Covered(float seconds)
            {
                float share = Takes <= 0f ? 1f : Mathf.Clamp01((seconds - Leaves) / Takes);
                return share * (2f - share);
            }
        }
    }
}
