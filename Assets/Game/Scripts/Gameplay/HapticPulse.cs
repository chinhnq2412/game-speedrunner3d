namespace SpeedRunner.Gameplay
{
    /// <summary>The ways the phone answers in the hand (GDD.md section 8, UI_DESIGN.md sections 7 and 8), the weakest first.</summary>
    public enum HapticPulse
    {
        /// <summary>Small things: a level, a landing, the Spin Ring, a purchase, a tyre that comes near, a press that lands nearby, the way back into the hall, Overdrive is ready.</summary>
        Light,

        /// <summary>Klonk's ring has stopped, so now is the moment to leave it; and the arch of a zone.</summary>
        Medium,

        /// <summary>A prize was banked.</summary>
        Double,

        /// <summary>Tavi was hit.</summary>
        Heavy
    }
}
