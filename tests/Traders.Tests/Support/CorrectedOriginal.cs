using Traders.RefEmu;

namespace Traders.Tests;

/// <summary>
/// The comparison program of the trade since #537: the original T.EXE with exactly one correction. The original's role choice
/// 141D:0397 leaves its local [bp-2] unset in the branch "countdown &gt; 4, both random(3) not 0" and then stores the word it
/// happens to find on the stack as the computer's action (docs/routines/141D_0008_handelski.md, "Uninitialisierte lokale
/// Variable"). The port corrects this on the user's order (31.12.2026): the computer does nothing there (−1). A code hook at
/// 141D:039C – the first instruction after <c>dec sp; dec sp</c>, the local is in place – sets the local to −1; every other
/// path of 0397 writes it itself, so nothing else changes: both draws, the instruction count and all other bytes stay the
/// original's. Every test that compares the port's trade with a running original uses it; a run without it is the unchanged
/// original (it shows the fault itself: <c>SideChoiceCorrectionTests</c>).
/// </summary>
internal static partial class CorrectedOriginal
{
    /// <summary>The routine corrected and the place of the correction (image address).</summary>
    public const ushort Segment = 0x141D, FrameReady = 0x039C;

    /// <summary>Installs the correction in <paramref name="p"/> (per machine: hooks are not part of a snapshot) and returns it.</summary>
    public static OriginalProgram CorrectSideChoice(this OriginalProgram p)
    {
        p.Machine.AddCodeHook(p.Segment(Segment), FrameReady,
            m => m.Mem.Write16(m.Cpu.Ss, (ushort)(m.Cpu.Bp - 2), 0xFFFF));
        return p;
    }

    /// <summary>
    /// The three calls of LDIV 0000:4F89 whose divisor comes from the players' cash and can be 0 (return address, image): shop
    /// price of oil 1777:02DC, minimum ware prices 0B9F:06A0, trade budget 141D:0029.
    /// </summary>
    public static readonly (ushort Segment, ushort Return)[] MoneyDivisions = [(0x1777, 0x03C1), (0x0B9F, 0x0747), (0x141D, 0x0075)];

    /// <summary>
    /// The other corrections of #537, only for tests with negative money: where the unchanged original ends in the divide error,
    /// this one goes on with the result the port defines. At the three <see cref="MoneyDivisions"/> a divisor 0 gives the quotient
    /// 0 (LDIV gets the divisor 7FFFFFFFh instead, larger than every amount), and the scale of the week report DS:1584 = 0 (at the
    /// end of 0825:02D7, before the drawing divides by it) becomes 1. Every other division by 0 still faults. The longer way
    /// through LDIV costs instructions the port does not count, so runs with these corrections compare states and pictures,
    /// not computing time. <paramref name="hit"/> gets the place (image segment) of every correction that took effect.
    /// </summary>
    public static OriginalProgram CorrectZeroDivisors(this OriginalProgram p, Action<ushort>? hit = null)
    {
        var m = p.Machine;
        m.AddCodeHook(p.Segment(0), 0x4F89, _ =>
        {
            ushort ss = m.Cpu.Ss, sp = m.Cpu.Sp;
            if (m.Mem.Read16(ss, (ushort)(sp + 8)) != 0 || m.Mem.Read16(ss, (ushort)(sp + 10)) != 0) return;
            ushort ip = m.Mem.Read16(ss, sp), cs = (ushort)(m.Mem.Read16(ss, (ushort)(sp + 2)) - m.LoadSegment);
            if (!MoneyDivisions.Contains((cs, ip))) return;
            m.Mem.Write16(ss, (ushort)(sp + 8), 0xFFFF);
            m.Mem.Write16(ss, (ushort)(sp + 10), 0x7FFF);
            hit?.Invoke(cs);
        });
        m.AddCodeHook(p.Segment(0x0825), 0x0360, _ =>
        {
            if (p.ReadWord(ReportScale) != 0) return;
            p.WriteWord(ReportScale, 1);
            hit?.Invoke(0x0825);
        });
        return p;
    }

    private const ushort ReportScale = 0x1584;
}
