using Traders.Core.Sound;

namespace Traders.App.Sound;

/// <summary>
/// One sound instruction of the game (<see cref="GameSound"/>) to the player (<see cref="SoundPlayer"/>), the only thing that goes
/// from one to the other (#475, docs/analyse/AUDIOTHREAD.md §4.2). Immutable; nothing goes back.
/// </summary>
/// <param name="Tick">The game's timer tick after which the instruction came (0: before the first).</param>
/// <param name="Command">The command of the core.</param>
/// <param name="File">Function 00h: the name of the module, read from the core's data segment when the command was given.</param>
public readonly record struct SoundInstruction(long Tick, SoundCommand Command, string? File);
