namespace Traders.Vga;

/// <summary>
/// Computing time of the driver routines: every routine that mirrors a driver routine adds the number of instructions the
/// original executes for the same arguments and data (from its entry to its return, the far call of the caller not
/// included). The host turns the work between two retrace waits into display frames (finding
/// docs/routines/0D73_00D3_rechenzeit.md: a retrace wait ends 1 + ⌊instructions/42 857⌋ frames after the one before at
/// 3 000 000 instructions per second). Routines without such a count add nothing, so the sum never exceeds the original's.
/// </summary>
// [APPROX] The drawing routines charge their count (driver 23CD, command list 0A96, helpers 0A69, numbers 2295, pages 0B67,
// flip and fades 21FD, each with a differential test of the count); the game logic of the core (e.g. the robot shop loop 1C68,
// 16D6:06F6, 0E9E:000E, the battle set-up 1E7E:0004 with 21FD:01BA) and the timer interrupts charge nothing yet, so the port
// is still faster where they push a step beyond a frame (#429, docs/routines/0D73_00D3_rechenzeit.md).
public sealed partial class ModeXDriver
{
    /// <summary>Instructions of the original counted so far (only grows).</summary>
    public long Instructions { get; private set; }

    /// <summary>Adds <paramref name="instructions"/> instructions of the original routine being mirrored.</summary>
    public void Charge(long instructions) => Instructions += instructions;

    /// <summary>
    /// <see cref="Instructions"/> at the last retrace wait done at once inside a routine (−1: none since
    /// <see cref="ClearWaitMark"/>). A scene that calls such a routine ends its frame only after the routine returns, but
    /// what the routine does after the wait belongs to the next frame, as in the original (21FD:03EB writes the DAC after
    /// the wait of 2295:00C5).
    /// </summary>
    private long _waitMark = -1;

    /// <summary>Marks a retrace wait done inside a routine (not a step that yields).</summary>
    public void MarkWait() => _waitMark = Instructions;

    /// <summary>Instructions up to the last wait marked since <see cref="ClearWaitMark"/>, or all if none.</summary>
    public long InstructionsBeforeWait => _waitMark < 0 ? Instructions : _waitMark;

    /// <summary>Starts a new frame of the host: no wait marked.</summary>
    public void ClearWaitMark() => _waitMark = -1;

    /// <summary>Row count of a loop that decrements a 16-bit counter to zero: 0 means 65536.</summary>
    private static long Rows(ushort count) => count == 0 ? 0x10000 : count;
}
