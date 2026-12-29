using System.Runtime.CompilerServices;

// The tests of the interface open its menu screens without a finger, because a button needs a running game.
[assembly: InternalsVisibleTo("SpeedRunner.Tests.UI")]
