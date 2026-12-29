namespace SpeedRunner.UI
{
    /// <summary>
    /// Keeps the picture of a sound on the screen long enough to be read (UI_DESIGN.md section 5): a stamp or a bounce is over in a moment.
    /// A sound of another kind or from another side takes the place at once.
    /// </summary>
    public sealed class CaptionHold
    {
        /// <summary>Least seconds a picture stays, counted from the beginning of its sound.</summary>
        public const float LeastSeconds = 0.9f;

        // The first and the last number of a sound that comes as the HUD goes, in HudModel.Caption.
        private const int Roller = 8, Finish = 10;

        private int _heard;
        private float _left;

        /// <summary>What shows: 0 nothing, 1 boot, 2 tyre and so on, see <see cref="CaptionChip.Show"/>.</summary>
        public int Kind { get; private set; }

        /// <summary>Where it comes from: -1 left, 0 ahead, 1 right.</summary>
        public int Side { get; private set; }

        /// <summary>
        /// Takes the sound of a picture in which the HUD goes. The roller, a lost bar and the finish sound in that very moment, so their pictures
        /// stay. Every other sound belongs to a danger that is over: it goes at once and takes no place any more.
        /// </summary>
        /// <param name="kind">What sounds, as for <see cref="Tick"/>.</param>
        /// <param name="side">-1 left, 0 ahead, 1 right.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Leave(int kind, int side, float dt)
        {
            int heard = Outlasts(kind) ? kind : 0;
            Tick(heard, side, heard != 0 || Outlasts(Kind), dt);
        }

        /// <summary>Takes the sound of a picture.</summary>
        /// <param name="kind">0 none, 1 boot, 2 tyre and so on.</param>
        /// <param name="side">-1 left, 0 ahead, 1 right.</param>
        /// <param name="allowed">False clears it at once: the HUD has gone, or a panel lies over the game.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(int kind, int side, bool allowed, float dt)
        {
            if (!allowed)
            {
                Kind = 0;
                _heard = 0;
                _left = 0f;
                return;
            }

            _left -= _left > 0f ? dt : 0f;
            if (kind != 0)
            {
                bool begins = kind != _heard || side != Side;
                Kind = kind;
                Side = side;
                _left = begins ? LeastSeconds : _left;
            }
            else if (_left <= 0f)
            {
                Kind = 0;
            }

            _heard = kind;
        }

        private static bool Outlasts(int kind)
        {
            return kind >= Roller && kind <= Finish;
        }
    }
}
