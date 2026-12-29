using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// How somebody runs straight on in the wind of Gust Alley: he steers against it by as much as it carries him, and what is left of his
    /// speed is his way along the road. The co-players and the automatic player lean with the same sum; it only makes a stick.
    /// </summary>
    public static class WindLean
    {
        private const int Looks = 6;

        // Against the strongest wind there is still a little way forward, or he would stand still at the edge of what his legs can do.
        private const float MostAside = 0.97f;

        /// <summary>Tells whether the wind blows some time from now.</summary>
        /// <param name="danger">The dangers as everybody sees them.</param>
        /// <param name="seconds">Seconds of the game from now, less than a gust and a pause.</param>
        /// <returns>True in a gust. Without a wind, and before it has begun, never.</returns>
        public static bool BlowsIn(in DangerView danger, float seconds)
        {
            float time = seconds * DangerClock.PaceOf(danger);
            WindPhase wind = danger.Wind;
            return wind.Blows ? time < wind.EndsIn : wind.NextIn > 0f && time >= wind.NextIn;
        }

        /// <summary>Gives the mean speed with which the wind carries a runner in the next moment.</summary>
        /// <param name="wind">The wind of the zone.</param>
        /// <param name="danger">The dangers as everybody sees them.</param>
        /// <param name="m">Where he is along zone 4.</param>
        /// <param name="speed">His speed along the road.</param>
        /// <param name="seconds">Length of the moment, longer than 0.</param>
        /// <returns>m/s along the world's X.</returns>
        public static float Drift(WindData wind, in DangerView danger, float m, float speed, float seconds)
        {
            float sum = 0f;
            for (int i = 0; i < Looks; i++)
            {
                float time = seconds * (i + 0.5f) / Looks;
                int column = BlowsIn(danger, time) ? WindClock.ColumnAt(wind, m + (speed * time)) : -1;
                sum -= column >= 0 ? wind.push[column] * wind.speed * DangerClock.PaceOf(danger) : 0f;
            }

            return sum / Looks;
        }

        /// <summary>Turns a wished way over the ground into the stick that leads there in the wind.</summary>
        /// <param name="wish">The way he wants to go, as a stick in calm air.</param>
        /// <param name="drift">What <see cref="Drift"/> gives.</param>
        /// <param name="top">His top speed.</param>
        /// <returns>The stick. The side comes first, and the way along the road gets what is left.</returns>
        public static RunnerInput Against(in RunnerInput wish, float drift, float top)
        {
            if (drift == 0f)
            {
                return wish;
            }

            RunnerInput lean = wish;
            lean.MoveX = Math.Max(-MostAside, Math.Min(MostAside, wish.MoveX - (drift / top)));
            float most = (float)Math.Sqrt(1f - (lean.MoveX * lean.MoveX));
            lean.MoveZ = Math.Max(-most, Math.Min(most, wish.MoveZ));
            return lean;
        }
    }
}
