using Traders.App.Sound;
using Traders.RefEmu;

namespace Traders.Tests.App;

/// <summary>
/// The host's part of the music driver's interrupt (#429 A073, spur rechenzeit-kampf part 1): the DOS call by which the driver
/// sets int 8 back at the end of a piece goes through the game's DOS filter 27C6:058B, whose instructions the host adds
/// (<see cref="HostSound.DosSetTimerVector"/>). The driver's own instructions per tick: <c>Audio.MusicDriverCostTests</c>.
/// </summary>
public class HostSoundInterruptCostTests
{
    /// <summary>
    /// In the RefEmu booted to the main menu with FXDRIVER resident: int 21h with AX = 2508h and the chain's current target
    /// costs the stub's int, retf and stop trap (3) plus <see cref="HostSound.DosSetTimerVector"/> own instructions (interrupts
    /// not counted), stores the target in 27C6:0412 and leaves vector 8 at the game's handler. Counter-check (local): 14 instead
    /// of 5 + 10 → red.
    /// </summary>
    // [DIFFERENTIAL] 27C6:058B – instructions of DOS 25h for int 8 (the music driver's end of a piece)
    [GameDataFact]
    public void Dos_filter_sets_the_timer_vector_in_the_instructions_of_the_host()
    {
        var p = OriginalProgram.BootToMainMenu(TestGameData.DosDir, runFxDriver: true);
        var m = p.Machine;
        ushort input = p.Segment(0x27C6);
        ushort off = m.Mem.Read16(input, 0x0412), seg = m.Mem.Read16(input, 0x0414);
        ushort vector8 = m.Mem.Read16(0, 0x22);
        const ushort stubSeg = 0x8000;
        byte[] saved = [m.Mem.Read8(stubSeg, 0), m.Mem.Read8(stubSeg, 1), m.Mem.Read8(stubSeg, 2)];
        byte[] stub = [0xCD, 0x21, 0xCB]; // int 21h; retf
        for (int i = 0; i < stub.Length; i++) m.Mem.Write8(stubSeg, (ushort)i, stub[i]);
        // a target of its own, so the store is visible; the old one back afterwards
        (m.Cpu.Ax, m.Cpu.Ds, m.Cpu.Dx) = (0x2508, (ushort)(seg ^ 0x1111), (ushort)(off ^ 0x2222));
        long before = m.Cpu.InstructionCount - m.InterruptInstructions;
        m.CallFar(stubSeg, 0, []);
        long own = m.Cpu.InstructionCount - m.InterruptInstructions - before;
        ushort newOff = m.Mem.Read16(input, 0x0412), newSeg = m.Mem.Read16(input, 0x0414);
        m.Mem.Write16(input, 0x0412, off);
        m.Mem.Write16(input, 0x0414, seg);
        for (int i = 0; i < saved.Length; i++) m.Mem.Write8(stubSeg, (ushort)i, saved[i]);
        Assert.Equal(((ushort)(seg ^ 0x1111), (ushort)(off ^ 0x2222)), (newSeg, newOff));
        Assert.Equal(input, m.Mem.Read16(0, 0x22));
        Assert.Equal(vector8, m.Mem.Read16(0, 0x22));
        Assert.Equal(3 + HostSound.DosSetTimerVector, own);
    }
}
