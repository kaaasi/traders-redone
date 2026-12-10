namespace Traders.Vga;

/// <summary>
/// Computing time of the driver routines: every routine that mirrors a driver routine adds the number of instructions the
/// original executes for the same arguments and data (from its entry to its return, the far call of the caller not
/// included). The host turns the work between two retrace waits into display frames (finding
/// docs/routines/0D73_00D3_rechenzeit.md: a retrace wait ends 1 + ⌊instructions/42 857⌋ frames after the one before at
/// 3 000 000 instructions per second). Routines without such a count add nothing, so the sum never exceeds the original's.
/// </summary>
// [APPROX] Only some routines charge their count yet (objects 23CD:06E9/071C, 21FD:03EB with 2295:00C5, 23CD:30D1, 0D73:00F7);
// the others (command list, text, lines, blits, numbers, game logic, interrupts) charge nothing, so the port is still faster
// where they push a step beyond a frame (#429, docs/routines/0D73_00D3_rechenzeit.md).
public sealed partial class ModeXDriver
{
    /// <summary>Instructions of the original counted so far (only grows).</summary>
    public long Instructions { get; private set; }

    /// <summary>Adds <paramref name="instructions"/> instructions of the original routine being mirrored.</summary>
    public void Charge(long instructions) => Instructions += instructions;

    /// <summary>Row count of a loop that decrements a 16-bit counter to zero: 0 means 65536.</summary>
    private static long Rows(ushort count) => count == 0 ? 0x10000 : count;
}
