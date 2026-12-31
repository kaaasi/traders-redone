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
internal static class CorrectedOriginal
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
}
