using Traders.Core.Sound;

namespace Traders.App.Sound;

/// <summary>
/// One message of the game's thread (<see cref="GameSound"/>) to the player (<see cref="ISoundPlayer"/>), the only thing that goes
/// from one to the other (#475, docs/analyse/AUDIOTHREAD.md §4.2): a sound instruction or, with <paramref name="Time"/>, a time mark.
/// Immutable; nothing goes back.
/// </summary>
/// <param name="Tick">The game's timer tick after which the instruction came (0: before the first).</param>
/// <param name="Command">The command of the core.</param>
/// <param name="File">Function 00h: the name of the module, read from the core's data segment when the command was given.</param>
/// <param name="Time">A time mark; the message then is no instruction.</param>
public readonly record struct SoundInstruction(long Tick, SoundCommand Command, string? File, HostTime? Time = null)
{
    /// <summary>The time mark of a host update.</summary>
    public static SoundInstruction Mark(HostTime time) => new(0, default, null, time);
}

/// <summary>Where the game's clock stands at a moment of the computer's: tells the audio thread when a tick of the game was.</summary>
/// <param name="Clocks">PIT clocks of the game (<see cref="Timing.HostClock.Clocks"/>).</param>
/// <param name="Timestamp">The same moment by <see cref="TimeProvider.GetTimestamp"/>.</param>
public readonly record struct HostTime(long Clocks, long Timestamp);
