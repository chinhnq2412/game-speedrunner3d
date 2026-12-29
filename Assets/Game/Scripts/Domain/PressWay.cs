using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// When a pair of presses lets a runner through and how fast he has to come: the same sums for the crew and for the automatic player.
    /// All seconds are those of the game, also with calm dangers.
    /// </summary>
    public static class PressWay
    {
        /// <summary>Gives the seconds until one may run in under a pair, the shutter before the first one included.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="danger">The dangers of this step.</param>
        /// <param name="pair">Index of the pair from 0.</param>
        /// <param name="next">Asks for the next opening when one is on already.</param>
        /// <returns>Seconds; 0 while one may.</returns>
        public static float OpensIn(PressData press, in DangerView danger, int pair, bool next = false)
        {
            float pace = DangerClock.PaceOf(danger);
            if (pair == 0 && PressClock.IsShut(press, danger.PressTime))
            {
                return (float)(PressClock.CycleOf(press) - danger.PressTime) / pace;
            }

            PressPhase phase = PressClock.PhaseOf(press, danger.PressTime, pair);
            float closed = phase.ClosesIn > 0f && next ? phase.ClosesIn + press.drop + press.down : phase.OpensIn;
            return closed / pace;
        }

        /// <summary>Gives the seconds until the heads of a pair land on a runner under them.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="danger">The dangers of this step.</param>
        /// <param name="pair">Index of the pair from 0.</param>
        /// <returns>Seconds; 0 while they are down.</returns>
        public static float LandsIn(PressData press, in DangerView danger, int pair)
        {
            PressPhase phase = PressClock.PhaseOf(press, danger.PressTime, pair);
            float felt = press.drop * (float)Math.Sqrt(1f - (PressClock.Felt / PressClock.HeadUp));
            float left = phase.ClosesIn > 0f ? phase.ClosesIn + felt : phase.Step == PressStep.Drop ? phase.EndsIn - press.drop + felt : 0f;
            return Math.Max(0f, left) / DangerClock.PaceOf(danger);
        }

        /// <summary>Gives the seconds for which one has been able to run in under a pair.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="danger">The dangers of this step.</param>
        /// <param name="pair">Index of the pair from 0.</param>
        /// <returns>Seconds; less than 0 while one may not.</returns>
        public static float OpenFor(PressData press, in DangerView danger, int pair)
        {
            PressPhase phase = PressClock.PhaseOf(press, danger.PressTime, pair);
            bool shut = pair == 0 && PressClock.IsShut(press, danger.PressTime);
            return shut || phase.ClosesIn <= 0f ? -1f : (press.open + press.shake - phase.ClosesIn) / DangerClock.PaceOf(danger);
        }

        /// <summary>
        /// Gives the seconds that one has to spare who comes under the heads at full speed as they lift. It is how late he may be.
        /// </summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="danger">The dangers of this step, for their pace.</param>
        /// <param name="top">His top speed.</param>
        /// <returns>Seconds; less than 0 for one who is too slow for these presses.</returns>
        public static float Spare(PressData press, in DangerView danger, float top)
        {
            float felt = press.drop * (float)Math.Sqrt(1f - (PressClock.Felt / PressClock.HeadUp));
            return ((press.open + press.shake + felt) / DangerClock.PaceOf(danger)) - ((press.length + CourseMap.RunnerRadius) / top);
        }

        /// <summary>Gives the seconds for a way with all his might.</summary>
        /// <param name="way">Metres.</param>
        /// <param name="speed">His speed along the road now.</param>
        /// <param name="top">His top speed.</param>
        /// <returns>Seconds.</returns>
        public static float SecondsFor(float way, float speed, float top)
        {
            const float Push = KitDefaults.GroundAcceleration;
            float now = Math.Max(0f, Math.Min(speed, top));
            float rises = ((top * top) - (now * now)) / (2f * Push);
            return way < rises ? ((float)Math.Sqrt((now * now) + (2f * Push * Math.Max(0f, way))) - now) / Push : ((top - now) / Push) + ((way - rises) / top);
        }

        /// <summary>
        /// Gives the speed for the next moment with which he comes over a way in just so many seconds and is as fast as he can be at its end: he
        /// holds back now, and after this moment he runs with all his might.
        /// </summary>
        /// <param name="way">Metres.</param>
        /// <param name="seconds">Seconds.</param>
        /// <param name="speed">His speed along the road now, not above the top speed.</param>
        /// <param name="top">His top speed.</param>
        /// <param name="moment">Seconds until he thinks again.</param>
        /// <returns>Metres in a second; the top speed when he is only just there in time.</returns>
        public static float RunUpSpeed(float way, float seconds, float speed, float top, float moment)
        {
            if (seconds <= moment || SecondsFor(way, speed, top) >= seconds)
            {
                return top;
            }

            float low = 0f;
            float high = top;
            for (int i = 0; i < 8; i++)
            {
                float middle = (low + high) * 0.5f;
                float change = Math.Abs(middle - speed);
                float push = middle > speed ? KitDefaults.GroundAcceleration : KitDefaults.GroundDeceleration;
                float changes = Math.Min(moment, change / push);
                float reached = speed + (Math.Sign(middle - speed) * push * changes);
                float gone = ((speed + reached) * 0.5f * changes) + (reached * (moment - changes));
                bool early = gone >= way || moment + SecondsFor(way - gone, reached, top) < seconds;
                low = early ? low : middle;
                high = early ? middle : high;
            }

            return low;
        }

        /// <summary>Gives the speed with which he comes over a way in just so many seconds.</summary>
        /// <param name="way">Metres.</param>
        /// <param name="seconds">Seconds.</param>
        /// <param name="speed">His speed along the road now.</param>
        /// <param name="top">His top speed.</param>
        /// <returns>Metres in a second; the top speed when he cannot be there in time.</returns>
        public static float SpeedFor(float way, float seconds, float speed, float top)
        {
            if (way <= 0f || seconds <= 0f)
            {
                return way <= 0f ? 0f : top;
            }

            const float Push = KitDefaults.GroundAcceleration;
            float steady = way / seconds;
            if (steady <= speed)
            {
                return Math.Min(top, steady);
            }

            // While he gets faster he is behind a runner who has that speed already.
            float most = speed + (Push * seconds);
            float root = (most * most) - (speed * speed) - (2f * Push * way);
            return root <= 0f ? top : Math.Min(top, most - (float)Math.Sqrt(root));
        }
    }
}
