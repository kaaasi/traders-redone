namespace Traders.Audio.Music;

/// <summary>
/// One piece of music as the game's thread sees it (#475): for every call of the driver's timer handler the instructions of the
/// original (<see cref="FxMusicDriver.TickInstructions"/>) and whether the piece ended; no notes, no OPL writes. Recorded once by
/// <see cref="FxMusicDriver.Record"/> for a piece, repeat, fade step and start sub-tick.
/// </summary>
public sealed class MusicTimetable
{
    /// <summary>Voices whose note the driver keeps (DS:0170–0178).</summary>
    public const int Voices = 9;

    /// <summary>In the notes after a tick: the piece has not set the voice's note yet, it is the one from before the start.</summary>
    public const byte Unknown = 0xFF;

    /// <summary>
    /// The instructions of tick <paramref name="Tick"/> depend on the note voice <paramref name="Voice"/> kept from before the start:
    /// the difference to <see cref="Instructions"/> by that note.
    /// </summary>
    public sealed record Remainder(int Tick, int Voice, int[] Differences);

    private readonly int[] _instructions;
    private readonly byte[] _after; // per tick: sub-tick, notes

    internal MusicTimetable(int[] instructions, byte[] after, int loopStart, bool percussion, IReadOnlyList<Remainder> remainders)
    {
        _instructions = instructions;
        _after = after;
        LoopStart = loopStart;
        Percussion = percussion;
        Remainders = remainders;
    }

    /// <summary>Ticks recorded (up to the end of the piece or the end of the loop).</summary>
    public int Length => _instructions.Length;

    /// <summary>First tick of the part that repeats up to <see cref="Length"/>; −1: the piece ends with its last tick.</summary>
    public int LoopStart { get; }

    /// <summary>Loading the piece switches the driver to percussion mode, which sets the notes of voices 7 and 8.</summary>
    public bool Percussion { get; }

    public IReadOnlyList<Remainder> Remainders { get; }

    /// <summary>True when tick <paramref name="tick"/> (0 = first after the start) ends the piece.</summary>
    public bool Ends(long tick) => LoopStart < 0 && tick == Length - 1;

    /// <summary>Instructions of tick <paramref name="tick"/> when every voice's note from before the start is 0.</summary>
    public int Instructions(long tick) => _instructions[Index(tick)];

    /// <summary>The driver's sub-tick (DS:004A) after tick <paramref name="tick"/>.</summary>
    public byte SubTickAfter(long tick) => _after[Index(tick) * (1 + Voices)];

    /// <summary>The note of <paramref name="voice"/> after tick <paramref name="tick"/>, or <see cref="Unknown"/>.</summary>
    public byte NoteAfter(long tick, int voice) => _after[Index(tick) * (1 + Voices) + 1 + voice];

    private int Index(long tick) =>
        tick < Length ? (int)tick : LoopStart >= 0 ? LoopStart + (int)((tick - LoopStart) % (Length - LoopStart))
            : throw new ArgumentOutOfRangeException(nameof(tick));
}
