namespace SpeedRunner.Contracts
{
    /// <summary>
    /// The play test: a saved game of its own in which every zone is open. Only a build that is made for it registers this service. In every
    /// other build nobody finds it, and nothing of it shows.
    /// </summary>
    public interface IPlayTest
    {
        /// <summary>Gets a value indicating whether this session is a play test. It stays the same until the scene is loaded again.</summary>
        bool On { get; }

        /// <summary>Changes between the play test and the real game: the scene is loaded again with the other saved game.</summary>
        /// <param name="on">True for the play test.</param>
        void Turn(bool on);
    }
}
