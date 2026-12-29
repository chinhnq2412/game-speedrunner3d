using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What the camera has to know besides Tavi.</summary>
    public struct CameraCues
    {
        /// <summary>u of the middle between the Bank key and the Go gate while Tavi is on a plaza before its Go gate.</summary>
        public float PlazaMiddleU;

        /// <summary>Tavi is on a plaza, from the arch to the Go gate.</summary>
        public bool OnPlaza;

        /// <summary>Klonk hops close in front of Tavi: the camera takes the wide place it has at full speed, so that he stays in the picture.</summary>
        public bool Overhead;

        /// <summary>A danger comes after Tavi, see DangerClock.ComesBehind: the camera takes the step back that it has on a plaza.</summary>
        public bool FromBehind;

        /// <summary>
        /// Something carries Tavi to the side, see DangerClock.Drift. He leans against it for a second, and the camera keeps its heading:
        /// otherwise the picture would swing with each gust and the stick would mean something else in the middle of it.
        /// </summary>
        public bool CarriedAside;

        /// <summary>Share of the step at a knock-out and at an arrival, from the two timelines, and of the turn to Tavi with his prize.</summary>
        public float KnockOut01, Arrival01, Prize01;

        /// <summary>The two settings that quieten the camera.</summary>
        public bool CalmCamera, LessMotion;
    }

    /// <summary>Where the camera stands and where it looks, in metres and degrees.</summary>
    public struct CameraPose
    {
        /// <summary>World point of the camera, and the world point it looks at.</summary>
        public V3 At, LookAt;

        /// <summary>Yaw (0 = +Z) and pitch (plus looks down) in degrees, and the vertical field of view.</summary>
        public float Yaw, Pitch, FieldOfView;

        /// <summary>Distance behind Tavi, height above Tavi's feet and distance of the aim ahead, without the pitch drag.</summary>
        public float Back, Up, Aim;
    }

    /// <summary>
    /// The numbers of the camera: they follow the speed, the plaza, a knock-out and an arrival. GDD.md section 3. Gameplay moves the
    /// Unity camera to the pose and lets the kit pull it in when a wall is in the way.
    /// </summary>
    public sealed class CameraRules
    {
        /// <summary>Degrees of a drag of one pixel at a camera speed of 100%.</summary>
        public const float DegreesPerPixel = 0.15f;

        /// <summary>Seconds after the last drag until the camera turns by itself again.</summary>
        public const float FollowDelay = 0.8f;

        /// <summary>
        /// Degrees to each side of the road within which the camera goes back to look along it. A finger that has turned it farther wants to
        /// look back: there it follows Tavi's way.
        /// </summary>
        public const float RoadView = 100f;

        /// <summary>Degrees between the view and Tavi's way from which on he comes towards a camera that looks back, and it does not follow him.</summary>
        public const float ComesTowards = 135f;

        /// <summary>Limits of the pitch in degrees.</summary>
        public const float LowestPitch = 10f, HighestPitch = 35f;

        /// <summary>Field of view with Calm camera.</summary>
        public const float CalmFieldOfView = 52f;

        /// <summary>Time constant of the smoothing in seconds: 63% of a change is done after it.</summary>
        public const float Smoothing = 0.4f;

        /// <summary>
        /// Highest speed in m/s at which the camera comes up again. The steep slopes of zones 3 and 9 climb with 7 m/s at top speed, and the
        /// gentle climbs of zones 7 and 9 with half as much.
        /// </summary>
        public const float RiseSpeed = 9f;

        /// <summary>Highest speed in m/s at which the camera goes down with a fall.</summary>
        public const float SinkSpeed = 6f;

        // The step to the side is smoothed twice with half the time each: it is done as soon as the others and begins without a jolt. A
        // runner who comes along the end wall of a zone looks to the side, and there a step to the side is a step back.
        private const float SideSmoothing = 0.5f * Smoothing;
        private const float HeightSmoothing = 0.12f;
        private const float PlazaBack = 2f;
        private const float PlazaUp = 0.8f;
        private const float PlazaSide = 0.3f;
        private const float KnockOutBack = -1.8f;
        private const float KnockOutUp = -0.9f;
        private const float ArrivalBack = 2f;
        private const float ArrivalUp = 0.6f;
        private const float SlowSpeed = 6f;
        private const float SpeedSpan = 18f;
        private const float MovingFrom = 1f;
        private const float PitchReturn = 0.6f;

        // Degrees a second at most when it turns by itself, and the seconds in which it gets there and slows down: the eyes can follow that,
        // and the thumb on the stick too, for which every turn of the picture is a turn of the way.
        private const float TurnRate = 60f, TurnEase = 0.5f;

        private readonly YawFollower _follower;
        private float _speedShare;
        private float _plaza;
        private float _sideGoal;
        private float _side;
        private float _pitchDrag;
        private bool _offDeck;
        private float _sinceDrag = FollowDelay;

        /// <summary>Creates the camera behind a runner who looks along the road.</summary>
        public CameraRules()
        {
            _follower = new YawFollower(new CameraNumbers { YawSpeedLimit = TurnRate, YawEase = TurnEase });
        }

        /// <summary>Gets the yaw of the camera in degrees. The stick is read relative to it.</summary>
        public float Yaw => _follower.Yaw;

        /// <summary>Gets the height the camera stands on. After a fall it is below <see cref="Deck"/>.</summary>
        public float Ground { get; private set; }

        /// <summary>Gets the height of the floor on which Tavi stood last.</summary>
        public float Deck { get; private set; }

        /// <summary>Gets the height it really stands on: it follows <see cref="Ground"/> a little later. No drag of a finger is in it.</summary>
        public float Height { get; private set; }

        /// <summary>Gives the share between slow and fast that every number follows.</summary>
        /// <param name="speed">Speed in m/s.</param>
        /// <returns>0 at 6 m/s and below, 1 at 24 m/s.</returns>
        public static float ShareOf(float speed)
        {
            return Math.Max(0f, Math.Min(1f, (speed - SlowSpeed) / SpeedSpan));
        }

        /// <summary>
        /// Gives the heading to which the camera turns by itself. It does not turn with Tavi's legs: the stick is read against the picture,
        /// so each dodge would turn the picture, the player would steer against that, and it would swing to and fro (the owner's play test of
        /// 2026-12-29). Every road is straight, so there it looks along the road; in the hall it stays as the finger has left it.
        /// </summary>
        /// <param name="area">Where Tavi is.</param>
        /// <param name="view">Heading of the camera in degrees, 0 along the road.</param>
        /// <param name="heading">Tavi's way in degrees.</param>
        /// <returns>The heading; the one it has when it does not turn.</returns>
        public static float GoalOf(AreaId area, float view, float heading)
        {
            if (area == AreaId.Hall)
            {
                return view;
            }

            if (Math.Abs(MotorMath.DeltaAngle(0f, view)) <= RoadView)
            {
                return 0f;
            }

            // A runner who comes towards the camera is not followed: the stick would turn with the view and Tavi would run in circles.
            return Math.Abs(MotorMath.DeltaAngle(view, heading)) <= ComesTowards ? heading : view;
        }

        /// <summary>Puts the camera behind the runner at once, for a cut.</summary>
        /// <param name="tavi">Tavi.</param>
        public void Snap(in RunnerState tavi)
        {
            _follower.Snap(tavi.Yaw);
            _sinceDrag = FollowDelay;
            _speedShare = 0f;
            _plaza = 0f;
            _sideGoal = 0f;
            _side = 0f;
            _pitchDrag = 0f;
            _offDeck = false;
            Height = tavi.Feet.Y;
            Ground = Height;
            Deck = Height;
        }

        /// <summary>Turns the camera with a finger.</summary>
        /// <param name="pixelsX">Way of the finger to the right on the 1080 high canvas.</param>
        /// <param name="pixelsY">Way of the finger upwards.</param>
        /// <param name="cameraSpeed">Setting, 1 for 100%.</param>
        public void Drag(float pixelsX, float pixelsY, float cameraSpeed)
        {
            if (pixelsX == 0f && pixelsY == 0f)
            {
                return;
            }

            _sinceDrag = 0f;
            _follower.Snap(_follower.Yaw + pixelsX * DegreesPerPixel * cameraSpeed);
            _pitchDrag -= pixelsY * DegreesPerPixel * cameraSpeed;
        }

        /// <summary>Takes another heading at once, while the caller turns the picture back by as much: nobody sees it.</summary>
        /// <param name="yaw">The heading in degrees.</param>
        public void Face(float yaw)
        {
            _follower.Snap(yaw);
        }

        /// <summary>Moves the camera by one step.</summary>
        /// <param name="tavi">Tavi, smoothed between two fixed steps when it is called once a frame.</param>
        /// <param name="cues">Plaza, timelines and settings.</param>
        /// <param name="dt">Seconds since the last call.</param>
        /// <returns>The pose.</returns>
        public CameraPose Tick(in RunnerState tavi, in CameraCues cues, float dt)
        {
            float speed = (float)Math.Sqrt(tavi.Velocity.X * tavi.Velocity.X + tavi.Velocity.Z * tavi.Velocity.Z);
            bool scripted = tavi.Mode == RunnerMode.KnockedOut || tavi.Mode == RunnerMode.Scripted;
            _speedShare = CameraMath.Smooth(_speedShare, scripted ? _speedShare : cues.Overhead ? 1f : ShareOf(speed), Smoothing, dt);
            _plaza = CameraMath.Smooth(_plaza, cues.OnPlaza || cues.FromBehind ? 1f : 0f, Smoothing, dt);
            _sideGoal = CameraMath.Smooth(_sideGoal, cues.OnPlaza ? PlazaSide * (cues.PlazaMiddleU - tavi.U) : 0f, SideSmoothing, dt);
            _side = CameraMath.Smooth(_side, _sideGoal, SideSmoothing, dt);
            float quiet = cues.CalmCamera || cues.LessMotion ? 0f : 1f;
            StandOn(tavi, quiet == 0f, dt);
            Height = CameraMath.Smooth(Height, Ground, HeightSmoothing, dt);
            Follow(tavi, speed, scripted, cues.CarriedAside, dt);

            CameraPose pose = default;
            pose.FieldOfView = cues.CalmCamera ? CalmFieldOfView : 50f + 10f * _speedShare;
            pose.Back = 6.5f + 2f * _speedShare + PlazaBack * _plaza + quiet * (KnockOutBack * cues.KnockOut01 + ArrivalBack * cues.Arrival01);
            pose.Up = 3.4f + 0.6f * _speedShare + PlazaUp * _plaza + quiet * (KnockOutUp * cues.KnockOut01 + ArrivalUp * cues.Arrival01);
            pose.Aim = 5.5f + 6.5f * _speedShare;
            Stand(tavi, ref pose);
            return pose;
        }

        // The camera stays down in a jump and goes down with a fall, slower than Tavi. When the powder throws him up it comes along; without
        // that it would stay in the gap until he lands and then come up 5 m within a few pictures. The arrival in the hall drops him from
        // above, and there it waits on the floor. Who falls off a deck behind zone 1 goes down into the clouds and does not come back: the
        // camera stays above the deck, and SpeedCamera looks down after him, while the panel opens.
        private void StandOn(in RunnerState tavi, bool quiet, float dt)
        {
            float feet = tavi.Feet.Y;
            bool thrownUp = tavi.Mode == RunnerMode.Scripted && tavi.Area != AreaId.Hall;
            _offDeck = (tavi.Mode == RunnerMode.Fallen && tavi.Area != AreaId.Zone1) || (_offDeck && tavi.Mode == RunnerMode.KnockedOut);
            bool fell = tavi.Mode == RunnerMode.Fallen || thrownUp || _offDeck;
            if (tavi.Grounded)
            {
                Deck = feet;
            }

            float goal = tavi.Grounded || tavi.Mode == RunnerMode.Fallen ? feet : Math.Min(thrownUp ? Deck : Ground, feet);
            if (fell)
            {
                // A quiet camera waits up there for him to come back.
                goal = quiet || _offDeck ? Deck : Math.Max(goal, Ground - SinkSpeed * dt);
            }

            Ground = Math.Min(goal, Ground + RiseSpeed * dt);
        }

        private void Follow(in RunnerState tavi, float speed, bool scripted, bool carried, float dt)
        {
            _sinceDrag += dt;
            if (_sinceDrag < FollowDelay || scripted)
            {
                return;
            }

            _pitchDrag = CameraMath.Smooth(_pitchDrag, 0f, PitchReturn, dt);
            if (carried)
            {
                // Without the rate it had, so it does not go on turning after the gust.
                _follower.Snap(_follower.Yaw);
                return;
            }

            float heading = speed > MovingFrom ? MotorMath.YawOf(tavi.Velocity.X, tavi.Velocity.Z) : tavi.Yaw;
            _follower.Step(GoalOf(tavi.Area, _follower.Yaw, heading), dt);
        }

        private void Stand(in RunnerState tavi, ref CameraPose pose)
        {
            double natural = Math.Atan2(pose.Up, pose.Back + pose.Aim) * 180.0 / Math.PI;
            float pitch = (float)Math.Max(LowestPitch, Math.Min(HighestPitch, natural + _pitchDrag));
            _pitchDrag = pitch - (float)natural;

            // The drag swings the camera around Tavi on a circle and keeps its distance.
            double radius = Math.Sqrt(pose.Back * pose.Back + pose.Up * pose.Up);
            double rise = Math.Atan2(pose.Up, pose.Back) + _pitchDrag * Math.PI / 180.0;
            float back = (float)(radius * Math.Cos(rise));
            float up = (float)(radius * Math.Sin(rise));
            double yaw = _follower.Yaw * Math.PI / 180.0;
            float forwardX = (float)Math.Sin(yaw);
            float forwardZ = (float)Math.Cos(yaw);
            float middleX = tavi.Feet.X - _side;
            float middleZ = tavi.Feet.Z;
            float aimHeight = up - (float)((back + pose.Aim) * Math.Tan(pitch * Math.PI / 180.0));
            pose.Yaw = _follower.Yaw;
            pose.Pitch = pitch;
            pose.At = new V3(middleX - forwardX * back, Height + up, middleZ - forwardZ * back);
            pose.LookAt = new V3(middleX + forwardX * pose.Aim, Height + aimHeight, middleZ + forwardZ * pose.Aim);
        }
    }
}
