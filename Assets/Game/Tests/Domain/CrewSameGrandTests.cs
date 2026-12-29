using System;
using System.Globalization;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// All of zone 9, held to the last bit as <see cref="CrewSameTownTests"/> does it for zone 6: whole runs to the finish with its falling deck and
    /// its bolsters, every place and state of every step in one number, also when Tavi goes back to each of his beacons. The numbers were written down on
    /// 28 December 2026. Whoever changes on purpose how the zone plays writes down new ones: a case that fails names them.
    /// </summary>
    public sealed class CrewSameGrandTests
    {
        private const int Seeds = 24;
        private static readonly int[] Levels = { 40, 44, 52, 48, 41, 46, 50, 43 };

        // A float formula worked out with 64 bits in between ends in other last bits than one with 32: the Editor and a phone.
        private static float _big = 16777216f;

        /// <summary>The runs give the number they gave before.</summary>
        /// <param name="crew">The crew setting.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="beacon">Index of the beacon before the beat in which Tavi makes a mistake in every run; -1 for none.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase(0, false, -1, "AF266D43683AD902", "5A79D5A085DAD85B")]
        [TestCase(1, false, -1, "0F03B34757C4FCF3", "9D088FB4050EE3D3")]
        [TestCase(2, false, -1, "7FE1CC2ECAEB976D", "F501407CF66CFD3B")]
        [TestCase(2, true, -1, "7108DE28E6E690C9", "E53A92ACF9E8655F")]
        [TestCase(2, false, 0, "307D4BDC23DC3500", "1067301631F723CC")]
        [TestCase(2, false, 1, "CF8B776D2FDF442A", "2572F324A869D26E")]
        [TestCase(2, false, 2, "78E06CBDC4CB7369", "5BF5268F516EE26E")]
        [TestCase(2, false, 3, "349E6C5FA6FFFA29", "0523893478C358CF")]
        [TestCase(2, false, 4, "38B00822B7CF3514", "1E00D5087D4BDE40")]
        public void TheLastZoneGivesTheSameNumbers(int crew, bool calm, int beacon, string editor, string phone)
        {
            var hashes = new ulong[Seeds];
            int came = 0;
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                hashes[i] = Play(crew, calm, beacon, i, out bool there);
                System.Threading.Interlocked.Add(ref came, there ? 1 : 0);
            });
            ulong all = 14695981039346656037UL;
            foreach (ulong hash in hashes)
            {
                all = unchecked((all ^ hash) * 1099511628211UL);
            }

            bool wide = _big + 1f - _big > 0.5f;
            Assert.That(came, Is.EqualTo(Seeds), "runs that come to the finish");
            Assert.That(all.ToString("X16", CultureInfo.InvariantCulture), Is.EqualTo(wide ? editor : phone), wide ? "64 bits in between" : "32 bits");
        }

        private static ulong Play(int crew, bool calm, int beacon, int index, out bool came)
        {
            var game = new GrandTrial(Levels[index % Levels.Length], calm, course: CrewGrandTests.OpenRoad(), crew: true, run: index + 1, people: crew);
            ulong hash = 14695981039346656037UL;
            if (beacon >= 0)
            {
                game.PlayUntil(() => game.Tavi.State.M > game.Data.beacons.m[beacon] + 10f);
                game.Fail(beacon);
            }

            while (game.Rules.Phase != RunPhase.Result && game.Ticks < 60 * 120)
            {
                game.Play();
                Add(ref hash, game.Tavi.State);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    CrewView view = game.Crew.Crew[id];
                    Add(ref hash, view.State);
                    Add(ref hash, (view.Drawn ? 1 : 0) + ((int)view.Label * 10) + ((int)view.Rank * 100) + (view.Emote * 1000));
                    Add(ref hash, (int)game.Crew.PlaceOf(id) + ((int)game.Crew.StateOf(id) * 10) + ((int)game.Crew.ChoiceOf(id) * 1000) + (game.Crew.LevelOf(id) * 10000) + (game.Crew.BarsOf(id) * 1000000));
                }
            }

            came = game.Tavi.State.Area == AreaId.Crown;
            foreach (int id in game.Crew.TerraceGuests)
            {
                Add(ref hash, id);
            }

            return hash;
        }

        private static void Add(ref ulong hash, in RunnerState state)
        {
            Add(ref hash, state.Feet.X);
            Add(ref hash, state.Feet.Y);
            Add(ref hash, state.Feet.Z);
            Add(ref hash, state.Velocity.X);
            Add(ref hash, state.Velocity.Y);
            Add(ref hash, state.Velocity.Z);
            Add(ref hash, state.Yaw);
            Add(ref hash, state.M);
            Add(ref hash, state.U);
            Add(ref hash, (int)state.Mode + ((int)state.Area * 10) + (state.Deck * 1000) + (state.Grounded ? 100000 : 0));
        }

        private static void Add(ref ulong hash, float value)
        {
            Add(ref hash, BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
        }

        private static void Add(ref ulong hash, int value)
        {
            hash = unchecked((hash ^ (uint)value) * 1099511628211UL);
        }
    }
}
