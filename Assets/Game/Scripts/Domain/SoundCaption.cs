using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The picture of a warning sound for whoever does not hear it: which danger sounds, and on which side of the picture. UI_DESIGN.md
    /// section 5. Whoever plays a warning sound calls <see cref="Hear"/>, so the two can never differ.
    /// </summary>
    public sealed class SoundCaption
    {
        /// <summary>The numbers of <see cref="HudModel.Caption"/>: nothing sounds, Klonk's boot, a row of tyres, the fans of Gust Alley, a press, the lamps
        /// over the belts, a road that falls away, the bolsters of Swing Yard.</summary>
        public const int None = 0, Boot = 1, Tyre = 2, Fan = 3, Press = 4, Belt = 5, Fade = 6, Swing = 7;

        /// <summary>Metres to the left and to the right of Tavi that still count as the middle.</summary>
        public const float MiddleHalf = 1.5f;

        /// <summary>Seconds that the warnings sound: Klonk's key, his boot on the way up, a row of tyres. They are the lengths of the files.</summary>
        public const float KeySounds = 0.42f, LiftSounds = 0.9f, TyreSounds = 2f;

        /// <summary>Seconds that the fans sound: while they spin up before a gust, and the gust. They are the lengths of the files.</summary>
        public const float SpinSounds = 0.6f, GustSounds = 1.2f;

        /// <summary>Seconds that a press sounds: while it shakes, as it lands, and on its way up. They are the lengths of the files.</summary>
        public const float PressShakeSounds = 0.5f, PressLandSounds = 0.5f, PressLiftSounds = 0.45f;

        /// <summary>Seconds that the lamps over the belts tick before the helper changes. It is the length of the file.</summary>
        public const float BeltTickSounds = 0.6f;

        /// <summary>Seconds that some rows of a road crackle as they fall away. It is the length of the file.</summary>
        public const float FadeSounds = 0.7f;

        /// <summary>Seconds that the bolsters of a group sound as they cross the road. It is the length of the file.</summary>
        public const float SwingPassSounds = 0.7f;

        private int _kind;
        private int _side;
        private float _left;

        /// <summary>Gets what sounds now.</summary>
        public int Kind => _left > 0f ? _kind : None;

        /// <summary>Gets the side it began on: -1 left, 0 the middle, 1 right. It stays while the picture turns, or it would jump about.</summary>
        public int Side => _left > 0f ? _side : 0;

        /// <summary>Notes that a warning sound begins.</summary>
        /// <param name="kind"><see cref="Boot"/>, <see cref="Tyre"/>, <see cref="Fan"/>, <see cref="Press"/>, <see cref="Belt"/>, <see cref="Fade"/> or <see cref="Swing"/>.</param>
        /// <param name="at">World point that the warning is about.</param>
        /// <param name="tavi">World point of Tavi's feet.</param>
        /// <param name="viewYaw">Heading of the picture in degrees.</param>
        /// <param name="seconds">How long it sounds.</param>
        public void Hear(int kind, V3 at, V3 tavi, float viewYaw, float seconds)
        {
            _kind = kind;
            _side = SideOf(at, tavi, viewYaw);
            _left = seconds;
        }

        /// <summary>Lets a fixed step pass.</summary>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Tick(float dt)
        {
            _left = Math.Max(0f, _left - dt);
        }

        /// <summary>Ends it at a cut: the sound belonged to the old place.</summary>
        public void Silence()
        {
            _left = 0f;
        }

        /// <summary>Gives the side of a place in the picture.</summary>
        /// <param name="at">World point.</param>
        /// <param name="tavi">World point of Tavi's feet.</param>
        /// <param name="viewYaw">Heading of the picture in degrees.</param>
        /// <returns>-1 left, 0 the middle, 1 right.</returns>
        public static int SideOf(V3 at, V3 tavi, float viewYaw)
        {
            float across = Across(at, tavi, viewYaw);
            return across < -MiddleHalf ? -1 : across > MiddleHalf ? 1 : 0;
        }

        /// <summary>Gives how far a place is beside Tavi in the picture.</summary>
        /// <param name="at">World point.</param>
        /// <param name="tavi">World point of Tavi's feet.</param>
        /// <param name="viewYaw">Heading of the picture in degrees.</param>
        /// <returns>Metres, plus to the right.</returns>
        public static float Across(V3 at, V3 tavi, float viewYaw)
        {
            double yaw = viewYaw * Math.PI / 180.0;
            return (float)((at.X - tavi.X) * Math.Cos(yaw) - (at.Z - tavi.Z) * Math.Sin(yaw));
        }

        /// <summary>Finds the tyre of a row that comes down nearest to Tavi: the sound of the row is about this one.</summary>
        /// <param name="tyres">All tyres of this step.</param>
        /// <param name="row">Number of the row.</param>
        /// <param name="u">Where Tavi is across the road.</param>
        /// <returns>Index of the tyre, -1 when none of the row rolls.</returns>
        public static int NearestOf(IReadOnlyList<TyreBody> tyres, int row, float u)
        {
            int nearest = -1;
            for (int i = 0; i < tyres.Count; i++)
            {
                bool rolls = tyres[i].Row == row && tyres[i].Stage == TyreStage.Rolling;
                if (rolls && (nearest < 0 || Math.Abs(tyres[i].U - u) < Math.Abs(tyres[nearest].U - u)))
                {
                    nearest = i;
                }
            }

            return nearest;
        }
    }
}
