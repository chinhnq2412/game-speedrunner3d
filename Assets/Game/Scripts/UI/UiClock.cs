using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The clock of the interface. It goes on while the game stands still, so it does not follow the time scale; but it never runs away
    /// from the game either: a picture that takes long, as after a cut, counts at most as much as the game makes up for it. While
    /// pictures are recorded at a fixed rate it counts like the game does, or a still would show the interface of a later moment.
    /// </summary>
    public static class UiClock
    {
        /// <summary>Gets the seconds since the last picture.</summary>
        public static float Dt => Time.captureFramerate > 0 ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
    }
}
