using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Where the pieces of Grand Sparkway and of the Crown stand that no other zone has: beacons, low walls, the lamps of the chase road, the
    /// banner, the Crown and Klonk's seat. The places come from zone9.json and crown.json, the measures from pictures 33 and 34. What belongs
    /// to a beat stands in the plans of the older zones: <see cref="AlleyPlan"/>, <see cref="PressPlan"/>, <see cref="BeltPlan"/> and
    /// <see cref="SwingPlan"/>. Everything here has its real height.
    /// </summary>
    internal sealed class GrandPlan
    {
        /// <summary>Size of the two beacons at the finish, which carry the banner, against those along the road.</summary>
        public const float FinishSize = 1.35f;

        /// <summary>Size of the Medal on the tower of the Crown against the one over the banks.</summary>
        public const float MedalSize = 4.6f;

        private const float FacesRunner = 180f, LooksLeft = 270f, LooksRight = 90f;

        // The lit face of a beacon from its foot, and its radius: sr_grand_props.py, FACE and FACE_R.
        private static readonly Vector3 BeaconFace = new Vector3(0f, 3.6f, 0.31f);
        private const float BeaconFaceRadius = 0.62f;

        // A beacon stands this far outside the edge of the road; where the road gets narrower at its line, this far behind the wall across the corner.
        private const float Beside = 1.25f, BehindCorner = 1.4f;

        // The lamps of the chase road, picture 34, which begins at the last beacon.
        private const float LampEvery = 8f, LampOut = 0.85f, LampFirst = 4f, LampLast = 3f;

        // Metres between the masts below the deck in the air.
        private const float PylonEvery = 11f;

        // Picture 34: the banner hangs over the first row of the Crown, its beacons beside it.
        private const float BannerBehind = 1f, BannerHalf = 7.7f;

        // The Medal from the foot of the steps: sr_grand_props.py, the_crown().
        private static readonly Vector3 MedalAt = new Vector3(0f, 14.4f, 8.56f);

        // The steps of the Crown are round: at the sides of its deck they begin this far behind their foot in the middle.
        private const float StepsBesideWall = 4f;

        // Klonk sits on the beam of the last portal. The snow on it lies this high over the road, and he sits this far left of the middle:
        // there his boots hang free between the box of the axle and a floodlight.
        private const float SeatHigh = 14.35f, SeatLeft = 2.2f;

        private readonly CourseMap _course;

        /// <summary>Reads the places.</summary>
        /// <param name="course">The course of the build. It has zone 9 and the Crown.</param>
        public GrandPlan(CourseMap course)
        {
            _course = course;
            Data = course.Data(AreaId.Zone9);
            Finish = course.Data(AreaId.Crown);
            Wind = new AlleyPlan(course, AreaId.Zone9);
            Presses = new PressPlan(course, AreaId.Zone9);
            Belts = new BeltPlan(course, AreaId.Zone9);
            Swings = new SwingPlan(course, AreaId.Zone9);
            Launcher = new Stand(PropList.Launcher, World(Data.tyres.spawnM, 0f), FacesRunner);
            Walls = LowWalls().ToList();
            CrownWalls = WallsOfCrown().ToList();
            foreach (float line in Data.beacons.m)
            {
                BesideLine(line);
            }

            foreach (PartData air in Data.parts.Where(part => part.open))
            {
                float length = air.m[1] - air.m[0];
                int spans = Mathf.RoundToInt(length / PylonEvery);
                for (int i = 1; i < spans; i++)
                {
                    Pylons.Add(new Stand(PropList.AlleyPylon, World(air.m[0] + (length * i / spans), 0f), 0f));
                }
            }

            for (float m = Data.chase.from + LampFirst; m < Data.length - LampLast; m += LampEvery)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    RoadLamps.Add(new Stand(PropList.GrandLamp, World(m, course.CentreU(AreaId.Zone9, m) + (side * (HalfAt(m) + LampOut))), 0f));
                }
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var post = new Stand(PropList.Beacon, World(Data.length + BannerBehind, side * BannerHalf), FacesRunner);
                FinishPosts.Add(post);
                Faces.Add(FaceOf(post, FinishSize));
            }

            Banner = new Stand(PropList.FinishBanner, World(Data.length + BannerBehind, 0f), FacesRunner);
            V3 steps = course.ToWorld(AreaId.Crown, course.Data(AreaId.Crown).steps.m, 0f);
            Crown = new Stand(PropList.CrownNear, new Vector3(steps.X, steps.Y, steps.Z), FacesRunner);
            Beam = new Stand(PropList.CrownBeam, Crown.At, FacesRunner);
            Medal = new Stand(PropList.Medal, Crown.At + MedalAt, FacesRunner);
            Seat = new Stand(null, World(Data.swing.groups[Data.swing.groups.Length - 1].to, SeatLeft) + (SeatHigh * Vector3.up), FacesRunner);
        }

        /// <summary>The data of the zone.</summary>
        public AreaData Data { get; }

        /// <summary>The data of the Crown.</summary>
        public AreaData Finish { get; }

        /// <summary>The fans of the first beat with their lamps and streamers.</summary>
        public AlleyPlan Wind { get; }

        /// <summary>The presses of the second beat.</summary>
        public PressPlan Presses { get; }

        /// <summary>The belts of the third beat.</summary>
        public BeltPlan Belts { get; }

        /// <summary>The bolsters of the fourth beat, over a deck that falls.</summary>
        public SwingPlan Swings { get; }

        /// <summary>The gantry at the crest, out of which the tyres drop. Its model is made for the angle of the ramp.</summary>
        public Stand Launcher { get; }

        /// <summary>The beacons, two for each stage line, the right one first.</summary>
        public List<Stand> Posts { get; } = new List<Stand>();

        /// <summary>The two beacons at the finish, to be made <see cref="FinishSize"/> as big.</summary>
        public List<Stand> FinishPosts { get; } = new List<Stand>();

        /// <summary>
        /// Where the lit faces go, for <see cref="MeshSheet.AddLamp"/>: 0 and 1 the first line, up to 8 and 9 the last one, 10 and 11 the
        /// finish. That is as many as one SR/Lamp material can switch.
        /// </summary>
        public List<Matrix4x4> Faces { get; } = new List<Matrix4x4>();

        /// <summary>The pieces of low wall, which follow the bends of the chase road.</summary>
        public List<Stand> Walls { get; }

        /// <summary>The pieces of low wall beside the Crown and across its corners.</summary>
        public List<Stand> CrownWalls { get; }

        /// <summary>The lamps on both sides of the chase road.</summary>
        public List<Stand> RoadLamps { get; } = new List<Stand>();

        /// <summary>The masts below the deck in the air.</summary>
        public List<Stand> Pylons { get; } = new List<Stand>();

        /// <summary>The banner over the finish.</summary>
        public Stand Banner { get; }

        /// <summary>The Crown. Its pivot is the foot of the steps, the axis of the tower is 11.7 m behind that.</summary>
        public Stand Crown { get; }

        /// <summary>The beam over the great lamp, shown when the Crown is lit.</summary>
        public Stand Beam { get; }

        /// <summary>The Medal on the front of the tower, to be made <see cref="MedalSize"/> as big.</summary>
        public Stand Medal { get; }

        /// <summary>Where Klonk sits before the chase: the snow on the beam of the last portal. It has no model.</summary>
        public Stand Seat { get; }

        /// <summary>Gives a place of the zone in the world.</summary>
        /// <param name="m">Metres along it.</param>
        /// <param name="u">Metres across it, to the left, from the straight middle: the bend of the road is not in it.</param>
        /// <returns>The point at the height of the road.</returns>
        public Vector3 World(float m, float u)
        {
            V3 at = _course.ToWorld(AreaId.Zone9, m, u);
            return new Vector3(at.X, at.Y, at.Z);
        }

        private float HalfAt(float m)
        {
            return 0.5f * Data.parts.First(part => m < part.m[1]).width;
        }

        private void BesideLine(float line)
        {
            bool narrows = line > 0f && HalfAt(line) < HalfAt(line - 1f);
            float m = narrows ? line + BehindCorner : line;
            for (int side = -1; side <= 1; side += 2)
            {
                var post = new Stand(PropList.Beacon, World(m, side * (HalfAt(line) + Beside)), FacesRunner);
                Posts.Add(post);
                Faces.Add(FaceOf(post, 1f));
            }
        }

        // MeshSheet.AddLamp draws the face of a timing lamp: brings that one to the place and the size of the face of a beacon.
        private static Matrix4x4 FaceOf(Stand post, float size)
        {
            float grow = BeaconFaceRadius / MeshSheet.LampRadius;
            return Matrix4x4.TRS(post.At, Quaternion.Euler(0f, post.Turn, 0f), size * Vector3.one)
                * Matrix4x4.TRS(BeaconFace - (grow * MeshSheet.LampFace), Quaternion.identity, grow * Vector3.one);
        }

        // Along both sides of all parts that are not open, and across the corners where the road gets narrower or wider.
        private IEnumerable<Stand> LowWalls()
        {
            for (int i = 0; i < Data.parts.Length; i++)
            {
                PartData part = Data.parts[i];
                float half = 0.5f * part.width;
                if (!part.open)
                {
                    foreach (Stand piece in Along(part.m[0], part.m[1], half))
                    {
                        yield return piece;
                    }
                }

                float before = 0.5f * (i > 0 ? Data.parts[i - 1].width : _course.Data(Road.Behind(Road.NumberOf(AreaId.Zone9) - 1)).width);
                foreach (Stand piece in Corners(before, half, World(part.m[0], 0f)))
                {
                    yield return piece;
                }
            }
        }

        // Where the road changes its width, from the one half width to the other on both sides. The front looks into the wider part.
        private static IEnumerable<Stand> Corners(float before, float behind, Vector3 middle)
        {
            float narrow = Mathf.Min(before, behind);
            float turn = before > behind ? FacesRunner : 0f;
            for (float outer = Mathf.Max(before, behind); outer > narrow + 0.01f; outer -= AlleyPlan.Piece)
            {
                float beside = Mathf.Max(outer - (0.5f * AlleyPlan.Piece), narrow + (0.5f * AlleyPlan.Piece));
                yield return new Stand(PropList.AlleyWallA, middle + (beside * Vector3.left), turn);
                yield return new Stand(PropList.AlleyWallA, middle + (beside * Vector3.right), turn);
            }
        }

        // The Crown is wider than the road before it. Its walls end where the round steps go through them.
        private IEnumerable<Stand> WallsOfCrown()
        {
            float half = 0.5f * Finish.width;
            foreach (Stand piece in Corners(0.5f * Data.parts[Data.parts.Length - 1].width, half, World(Data.length, 0f)))
            {
                yield return piece;
            }

            int count = Mathf.RoundToInt((Finish.steps.m + StepsBesideWall) / AlleyPlan.Piece);
            for (int i = 0; i < count; i++)
            {
                V3 at = _course.ToWorld(AreaId.Crown, (i + 0.5f) * AlleyPlan.Piece, half);
                string piece = i % 2 == 0 ? PropList.AlleyWallA : PropList.AlleyWallB;
                yield return new Stand(piece, new Vector3(at.X, at.Y, at.Z), LooksRight);
                yield return new Stand(piece, new Vector3(-at.X, at.Y, at.Z), LooksLeft);
            }
        }

        // The road is straight between two points of its bends. There the pieces turn with it, and lie as close as its true length needs.
        private IEnumerable<Stand> Along(float from, float to, float half)
        {
            List<float> cuts = Data.bends.m.Where(m => m > from && m < to).Prepend(from).Append(to).ToList();
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                float length = cuts[k + 1] - cuts[k];
                float slope = (_course.CentreU(AreaId.Zone9, cuts[k + 1]) - _course.CentreU(AreaId.Zone9, cuts[k])) / length;
                float lean = Mathf.Atan(slope) * Mathf.Rad2Deg;
                int count = Mathf.Max(1, Mathf.RoundToInt(length * Mathf.Sqrt(1f + (slope * slope)) / AlleyPlan.Piece));
                for (int i = 0; i < count; i++)
                {
                    float m = cuts[k] + (length * (i + 0.5f) / count);
                    float middle = _course.CentreU(AreaId.Zone9, m);
                    string piece = i % 2 == 0 ? PropList.AlleyWallA : PropList.AlleyWallB;
                    yield return new Stand(piece, World(m, middle + half), LooksRight - lean);
                    yield return new Stand(piece, World(m, middle - half), LooksLeft - lean);
                }
            }
        }
    }
}
