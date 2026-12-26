using System;
using System.Globalization;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What a co-player does in the hall. AI_CO_PLAYERS.md section 5.</summary>
    public enum HallActivity
    {
        /// <summary>Nothing yet.</summary>
        None,

        /// <summary>Spins in bay 2 or 3.</summary>
        Ring,

        /// <summary>Runs the Charge Loop.</summary>
        Loop,

        /// <summary>Looks at stand 3, 4 or 5.</summary>
        Shop,

        /// <summary>Rests at the rim.</summary>
        Rest,

        /// <summary>Stands beside the runway, looks at Tavi and waves.</summary>
        Greet,

        /// <summary>Walks in at the gate.</summary>
        WalkIn,

        /// <summary>Warms up on the start apron.</summary>
        Apron,

        /// <summary>Stands ready beside the gate.</summary>
        Ready,

        /// <summary>Runs the zone alone while Tavi trains.</summary>
        OwnRun
    }

    /// <summary>A place in the hall.</summary>
    public struct HallPlace
    {
        /// <summary>What one does there.</summary>
        public HallActivity Activity;

        /// <summary>Which one: bay, stand, or angle in degrees.</summary>
        public int Number;

        /// <summary>World point, and heading while standing there.</summary>
        public V3 At;

        /// <summary>Heading in degrees.</summary>
        public float Yaw;
    }

    /// <summary>
    /// Decides who does what in the hall: the opening places of a visit and the next thing to do. Nobody gets the same place or
    /// activity twice in a row, counted across visits.
    /// </summary>
    internal sealed class HallPlanner
    {
        private const float StandInFront = 1.9f;
        // Beside the runway, 6 to 8 m before the first spawn, so that the first picture of the game has faces in it.
        private const float GreetX = 3.7f;
        private const float GreetLeftY = 5.4f;
        private const float GreetRightY = 6.6f;
        private const float WalkInX = 4.4f;
        private const float WalkInY = 29.3f;
        private const int Tries = 60;

        private static readonly int[] RestAngles = { 188, 206, 334, 352, 22 };

        private readonly AreaData _hall;
        private readonly HallPlace[] _opened = new HallPlace[CrewRoster.Count];
        private readonly HallPlace[] _now = new HallPlace[CrewRoster.Count];
        private readonly int[] _order = new int[CrewRoster.Count];
        private readonly int[] _best = new int[CrewRoster.Count];
        private readonly int[] _choices = new int[8];
        private XorShift _random = new XorShift(0);

        /// <summary>Creates the planner.</summary>
        /// <param name="hall">Data of the hall.</param>
        public HallPlanner(AreaData hall)
        {
            _hall = hall ?? throw new ArgumentNullException(nameof(hall));
        }

        /// <summary>Gives the present place of a co-player.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The place.</returns>
        public HallPlace Now(int id)
        {
            return _now[id];
        }

        /// <summary>Notes that a co-player has another activity than one of the planner's own: apron, ready, own run.</summary>
        /// <param name="id">Number.</param>
        /// <param name="activity">The activity.</param>
        public void Note(int id, HallActivity activity)
        {
            _now[id] = new HallPlace { Activity = activity };
        }

        /// <summary>Gives out the opening places of a visit.</summary>
        /// <param name="spawn">Spawn of Tavi: "S0", "S1" or "S2".</param>
        /// <param name="few">The short list for the setting "A few".</param>
        /// <param name="run">Number of the run to come.</param>
        /// <param name="people">Those who get a place inside the hall.</param>
        /// <param name="count">How many they are. With fewer people than places the last places stay empty.</param>
        /// <param name="places">Receives one place for each of them.</param>
        public void Open(string spawn, bool few, int run, int[] people, int count, HallPlace[] places)
        {
            OpeningData opening = Array.Find(_hall.crew.openings, item => item.spawn == spawn);
            if (opening == null)
            {
                throw new ArgumentException("the hall has no opening for '" + spawn + "'", nameof(spawn));
            }

            string[] names = few ? opening.few : opening.places;
            int inside = 0;
            foreach (string name in names)
            {
                if (!name.StartsWith("apron", StringComparison.Ordinal) && inside < count)
                {
                    places[inside++] = Parse(name);
                }
            }

            _random = new XorShift(run * 7919 + spawn[1]);
            int fewest = int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                _order[i] = i;
            }

            // The first order without a repeat; with none after many tries the one with the fewest.
            for (int attempt = 0; attempt < Tries && fewest > 0; attempt++)
            {
                for (int i = count - 1; i > 0; i--)
                {
                    int other = _random.Below(i + 1);
                    int kept = _order[i];
                    _order[i] = _order[other];
                    _order[other] = kept;
                }

                int repeats = 0;
                for (int i = 0; i < count; i++)
                {
                    HallPlace place = places[_order[i]];
                    repeats += Same(place, _opened[people[i]]) ? 10 : 0;
                    repeats += place.Activity == _opened[people[i]].Activity || place.Activity == _now[people[i]].Activity ? 1 : 0;
                }

                if (repeats < fewest)
                {
                    fewest = repeats;
                    Array.Copy(_order, _best, count);
                }
            }

            var given = new HallPlace[count];
            for (int i = 0; i < count; i++)
            {
                given[i] = places[_best[i]];
                _opened[people[i]] = given[i];
                _now[people[i]] = given[i];
            }

            Array.Copy(given, places, count);
        }

        /// <summary>Notes the opening place of somebody outside the hall.</summary>
        /// <param name="id">Number.</param>
        /// <param name="place">Its place.</param>
        public void NoteOpening(int id, HallPlace place)
        {
            _opened[id] = place;
            _now[id] = place;
        }

        /// <summary>
        /// Picks the next thing to do for somebody inside the hall. One that has reached its target still runs in a bay and on the
        /// loop, only less often, so that the hall stays alive; the director counts no more sparks for it.
        /// </summary>
        /// <param name="id">Number.</param>
        /// <param name="wantsToTrain">Its level is below its target.</param>
        /// <param name="busy">Tells whether somebody else has a place.</param>
        /// <returns>The place.</returns>
        public HallPlace Next(int id, bool wantsToTrain, Func<int, bool> busy)
        {
            HallActivity last = _now[id].Activity;
            int count = 0;
            if (last != HallActivity.Ring && FreeBay(id, busy) >= 0)
            {
                Offer(ref count, HallActivity.Ring, wantsToTrain ? 3 : 2);
            }

            if (last != HallActivity.Loop && Count(HallActivity.Loop, id, busy) < _hall.crew.loopMax)
            {
                Offer(ref count, HallActivity.Loop, wantsToTrain ? 3 : 1);
            }

            if (last != HallActivity.Shop && Count(HallActivity.Shop, id, busy) < 2)
            {
                Offer(ref count, HallActivity.Shop, 1);
            }

            if (last != HallActivity.Rest && Count(HallActivity.Rest, id, busy) < 1)
            {
                Offer(ref count, HallActivity.Rest, 1);
            }

            HallActivity next = count > 0 ? (HallActivity)_choices[_random.Below(count)] : last == HallActivity.Rest ? HallActivity.Shop : HallActivity.Rest;
            _now[id] = Place(next, id, busy);
            return _now[id];
        }

        /// <summary>Makes a training place for somebody who joins Tavi.</summary>
        /// <param name="id">Number.</param>
        /// <param name="busy">Tells whether somebody else has a place.</param>
        /// <param name="place">The bay.</param>
        /// <returns>False when both bays are taken.</returns>
        public bool TryJoin(int id, Func<int, bool> busy, out HallPlace place)
        {
            int bay = FreeBay(id, busy);
            place = bay >= 0 ? Bay(bay) : default;
            if (bay >= 0)
            {
                _now[id] = place;
            }

            return bay >= 0;
        }

        /// <summary>Gives a number of seconds between two limits.</summary>
        /// <param name="from">Lower limit.</param>
        /// <param name="to">Upper limit.</param>
        /// <returns>Seconds.</returns>
        public float Seconds(float from, float to)
        {
            return from + (to - from) * _random.Share();
        }

        /// <summary>Tells whether two places are the same.</summary>
        /// <param name="one">A place.</param>
        /// <param name="two">Another one.</param>
        /// <returns>True for the same activity at the same number.</returns>
        public static bool Same(in HallPlace one, in HallPlace two)
        {
            return one.Activity == two.Activity && one.Number == two.Number;
        }

        private void Offer(ref int count, HallActivity activity, int weight)
        {
            for (int i = 0; i < weight && count < _choices.Length; i++)
            {
                _choices[count++] = (int)activity;
            }
        }

        private int Count(HallActivity activity, int except, Func<int, bool> busy)
        {
            int count = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                count += id != except && busy(id) && _now[id].Activity == activity ? 1 : 0;
            }

            return count;
        }

        private bool Taken(HallActivity activity, int number, int except, Func<int, bool> busy)
        {
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (id != except && busy(id) && _now[id].Activity == activity && _now[id].Number == number)
                {
                    return true;
                }
            }

            return false;
        }

        // Index of a free bay of the crew. Bay 1 is Tavi's.
        private int FreeBay(int id, Func<int, bool> busy)
        {
            int from = _random.Below(_hall.bays.Length);
            for (int i = 0; i < _hall.bays.Length; i++)
            {
                int bay = (from + i) % _hall.bays.Length;
                if (_hall.bays[bay].owner == "crew" && !Taken(HallActivity.Ring, Number(_hall.bays[bay].id), id, busy))
                {
                    return bay;
                }
            }

            return -1;
        }

        private HallPlace Place(HallActivity activity, int id, Func<int, bool> busy)
        {
            switch (activity)
            {
                case HallActivity.Ring:
                    return Bay(FreeBay(id, busy));
                case HallActivity.Loop:
                    return new HallPlace { Activity = activity, Number = -1 };
                case HallActivity.Shop:
                    int stand = 3 + _random.Below(3);
                    while (Taken(activity, stand, id, busy))
                    {
                        stand = stand == 5 ? 3 : stand + 1;
                    }

                    return Stand(stand);
                default:
                    int angle = RestAngles[_random.Below(RestAngles.Length)];
                    return Rest(angle);
            }
        }

        private HallPlace Parse(string name)
        {
            int cut = name.IndexOf(':');
            string kind = name.Substring(0, cut);
            string rest = name.Substring(cut + 1);
            switch (kind)
            {
                case "ring":
                    return Bay(Array.FindIndex(_hall.bays, bay => bay.id == rest));
                case "loop":
                case "loopYield":
                    int angle = Number(rest);
                    V3 at = CrewBrain.OnRing(_hall, _hall.crew.loopRadius, angle);
                    return new HallPlace { Activity = HallActivity.Loop, Number = angle, At = at, Yaw = -angle };
                case "shop":
                    return Stand(Number(rest));
                case "rest":
                    return Rest(Number(rest));
                case "greet":
                    int hand = rest == "left" ? -1 : 1;
                    var here = new V3(hand * GreetX, 0f, hand < 0 ? GreetLeftY : GreetRightY);
                    double yaw = Math.Atan2(-here.X, -here.Z) * 180.0 / Math.PI;
                    return new HallPlace { Activity = HallActivity.Greet, Number = hand, At = here, Yaw = (float)yaw };
                case "walkIn":
                    int side = rest == "left" ? -1 : 1;
                    return new HallPlace { Activity = HallActivity.WalkIn, Number = side, At = new V3(side * WalkInX, 0f, WalkInY), Yaw = 180f };
                default:
                    throw new ArgumentException("unknown place '" + name + "' in the hall", nameof(name));
            }
        }

        private static int Number(string text)
        {
            return int.Parse(text, CultureInfo.InvariantCulture);
        }

        // In the middle of the bay, looking across the runway.
        private HallPlace Bay(int index)
        {
            SpotData bay = _hall.bays[index];
            return new HallPlace { Activity = HallActivity.Ring, Number = Number(bay.id), At = new V3(bay.at[0], 0f, bay.at[1]), Yaw = 90f };
        }

        // On the side of the runway, looking at the shoes.
        private HallPlace Stand(int number)
        {
            SpotData stand = Array.Find(_hall.stands, item => Number(item.id) == number);
            return new HallPlace { Activity = HallActivity.Shop, Number = number, At = new V3(stand.at[0] - StandInFront, 0f, stand.at[1]), Yaw = 90f };
        }

        private HallPlace Rest(int angle)
        {
            V3 at = CrewBrain.OnRing(_hall, _hall.crew.restRadius, angle);
            float yaw = (float)(Math.Atan2(_hall.deck.centre[0] - at.X, _hall.deck.centre[1] - at.Z) * 180.0 / Math.PI);
            return new HallPlace { Activity = HallActivity.Rest, Number = angle, At = at, Yaw = yaw };
        }
    }
}
