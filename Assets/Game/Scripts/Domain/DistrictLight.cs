using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The windows of the districts that the five tiers of Overdrive light for good: Station Row (the town round the hall and along zones 1
    /// and 2), Harbour Steps (zones 3 and 4), Market Loop (5 and 6), Theatre Hill (7 and 8) and Crown Terrace (9). LEVEL_DESIGN.md sections 2
    /// and 11. Station Row lights up block by block between 0.8 and 1.6 s of the change (UI_DESIGN.md section 7). An Overdrive is always taken
    /// in the hall, where the fog hides the other four, so each of them lights up as a whole.
    /// </summary>
    /// <remarks>
    /// The town is a few large meshes and stays so: every window carries the number of the step in which its block lights up, in the alpha
    /// of its vertex colour. Alpha says how much of a surface is lit from outside, and windows know only 0 and 255 there, so the numbers lie
    /// close to these two. The builder of the scene writes them, the shader SR/VertexLit reads them (SRCityWindow in SRCore.hlsl). No mesh,
    /// no material and no draw call is added by it.
    /// </remarks>
    public sealed class DistrictLight
    {
        /// <summary>Districts, one for each tier of Overdrive.</summary>
        public const int Districts = 5;

        /// <summary>Steps in which the blocks of Station Row light up.</summary>
        public const int Steps = 16;

        /// <summary>The highest number: the steps of Station Row and one for each other district. The shader knows no higher one: other models have alphas from 25 to 228.</summary>
        public const int LastStep = Steps + Districts - 1;

        /// <summary>Seconds after the second confirmation at which the first block lights up, and how long it goes on.</summary>
        public const float Starts = 0.8f, Lasts = 0.8f;

        private bool _known;
        private int _tier;
        private float _clock;

        /// <summary>Gets the step up to which the city is lit: 0 nothing, <see cref="LastStep"/> everything; a half step is a block half lit.</summary>
        public float Lit { get; private set; }

        /// <summary>Tells which district a zone belongs to.</summary>
        /// <param name="zone">1 to 9, or 0 for the hall.</param>
        /// <returns>1 to 5, the tier of Overdrive that lights it.</returns>
        public static int DistrictOf(int zone)
        {
            return Math.Max(1, Math.Min(Districts, (zone + 1) / 2));
        }

        /// <summary>
        /// Tells how many tiers a build offers: those whose district it has as a whole. The tier after it would take the player back to
        /// level 0 for zones that are not there.
        /// </summary>
        /// <param name="lastZone">Last zone of the build that a runner can reach.</param>
        /// <returns>1 to 5.</returns>
        public static int TiersUpTo(int lastZone)
        {
            return lastZone >= Road.ZoneCount ? Districts : Math.Max(1, lastZone / 2);
        }

        /// <summary>Gives the step up to which the city is lit when a tier has been taken.</summary>
        /// <param name="tier">0 to 5.</param>
        /// <returns>0 to <see cref="LastStep"/>; it is also the step of every window in a district behind Station Row.</returns>
        public static int StepOf(int tier)
        {
            return tier <= 0 ? 0 : Steps + Math.Min(tier, Districts) - 1;
        }

        /// <summary>Gives the alpha of a window's colour.</summary>
        /// <param name="step">Step in which its block lights up, from 1.</param>
        /// <param name="glows">There is light in it already, a cream one; else it is dark glass.</param>
        /// <returns>The alpha, 0 to 255.</returns>
        public static byte AlphaOf(int step, bool glows)
        {
            if (step < 1 || step > LastStep)
            {
                throw new ArgumentOutOfRangeException(nameof(step), step, "not a step");
            }

            return (byte)(glows ? step : byte.MaxValue - step);
        }

        /// <summary>
        /// Shares the blocks of Station Row out over the steps, the nearest first and about as many in each. What nobody sees from the hall
        /// lights up with the last ones.
        /// </summary>
        /// <param name="away">Metres from the hall to each block.</param>
        /// <param name="sight">Metres from which the fog hides a block.</param>
        /// <returns>The step of each block, 1 to <see cref="Steps"/>.</returns>
        public static int[] StepsOf(IReadOnlyList<float> away, float sight)
        {
            if (away == null)
            {
                throw new ArgumentNullException(nameof(away));
            }

            var order = new List<int>();
            for (int i = 0; i < away.Count; i++)
            {
                if (away[i] < sight)
                {
                    order.Add(i);
                }
            }

            // Two blocks at the same distance keep the order of the file, so every build gives the same town.
            order.Sort((a, b) => away[a] != away[b] ? away[a].CompareTo(away[b]) : a.CompareTo(b));
            var steps = new int[away.Count];
            for (int i = 0; i < steps.Length; i++)
            {
                steps[i] = Steps;
            }

            for (int rank = 0; rank < order.Count; rank++)
            {
                steps[order[rank]] = 1 + (rank * Steps / order.Count);
            }

            return steps;
        }

        /// <summary>Moves the light on by one picture. The first call shows the saved game as it is.</summary>
        /// <param name="tier">The tier of Overdrive that Tavi has taken, 0 to 5.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Tick(int tier, float dt)
        {
            if (!_known || tier < _tier)
            {
                // A saved game that is loaded, or one that begins anew: no change to look at.
                _known = true;
                _clock = Starts + Lasts;
            }
            else if (tier > _tier)
            {
                _clock = 0f;
            }
            else if (_clock < Starts + Lasts)
            {
                _clock += dt;
            }

            _tier = tier;
            float before = StepOf(tier - 1);
            Lit = before + ((StepOf(tier) - before) * Math.Min(1f, Math.Max(0f, (_clock - Starts) / Lasts)));
        }
    }
}
