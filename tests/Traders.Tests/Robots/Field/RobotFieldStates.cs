using Traders.Core.State;
using Traders.RefEmu;
using Traders.RefEmu.Machine;

namespace Traders.Tests.Robots.Field;

/// <summary>
/// Oracle states of a real game for the battle field 1E7E:0004 and the battle preparation 150F:012E: the default game (four
/// computers) runs in the RefEmu with ROBOT BATTLE switched on (DS:411A = 1 at the start of week 0, cycle DS:08EC = 1),
/// through <see cref="Weeks"/> robot weeks. In each, the whole machine is captured at the entry of 1E7E:0004 (call 18 of the
/// week, after the purchase) and the data segment at the entry of 150F:012E. Then, to keep the run short, the rest of call
/// 18 – placement and battle – is left out: at the entry of 12C8:000B the run returns from 1C68:000B (its <c>pop bp; retf</c>
/// at 1C68:0069), and the week goes on. The states of later weeks are therefore those of games without battle results; the
/// purchase, the field and the preparation are the original's. Snapshots stay in memory (AGENTS.md 2.1).
/// </summary>
internal static class RobotFieldStates
{
    /// <summary>Number of robot weeks captured.</summary>
    public const int Weeks = 4;

    /// <summary>
    /// One robot week: the machine at the entry of 0004, the data segment there, at the entry of 150F:012E and at the entry
    /// of 12C8:000B, and the stack pointer at these entries (the stack lies in the data segment, SS = DS).
    /// </summary>
    public sealed record Captured(int Week, MachineSnapshot AtField, byte[] FieldEntry, byte[] FieldExit, byte[] PreparationExit,
        ushort Sp);

    /// <summary>Bytes below the stack pointer of a call from 1C68:000B that its callees use (locals, return addresses).</summary>
    public const int StackWindow = 0x400;

    /// <summary>
    /// True for an offset of the data segment that the original's stack uses during a callee of 1C68:000B entered with
    /// <paramref name="sp"/>: the window below SP and the return address at SP (it differs between the callees). The core
    /// has no stack in the data segment.
    /// </summary>
    public static bool InStack(int offset, ushort sp) => offset >= sp - StackWindow && offset < sp + 2;

    private static readonly Lazy<IReadOnlyList<Captured>> States = new(Capture);

    public static IReadOnlyList<Captured> All => States.Value;

    private static IReadOnlyList<Captured> Capture()
    {
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        Assert.True(p.RunToWeekStart(0, 600), "week 0 not reached");
        p.WriteByte(0x411A, 1);
        var list = new List<Captured>();
        for (int k = 0; k < Weeks; k++)
        {
            Assert.True(p.RunToRoutine(0x1E7E, 0x0004, 1800), $"1E7E:0004 not reached (robot week {k}, week {p.Week})");
            Assert.Equal(p.Dgroup, p.Machine.Cpu.Ss);
            ushort sp = p.Machine.Cpu.Sp;
            Assert.True(sp - StackWindow >= Traders.Core.State.DgroupLayout.Size, $"stack at {sp:X4} reaches the game data");
            var snapshot = p.Snapshot();
            byte[] entry = p.DataSegment();
            Assert.True(p.RunToRoutine(0x150F, 0x012E, 60), $"150F:012E not reached (week {p.Week})");
            byte[] fieldExit = p.DataSegment();
            Assert.True(p.RunToRoutine(0x12C8, 0x000B, 60), $"12C8:000B not reached (week {p.Week})");
            byte[] preparationExit = p.DataSegment();
            Assert.Equal(sp, p.Machine.Cpu.Sp);
            list.Add(new Captured(p.Week, snapshot, entry, fieldExit, preparationExit, sp));
            SkipRestOfRobotCall(p);
        }
        return list;
    }

    /// <summary>At the entry of 12C8:000B (called from 1C68:004B): drop the return address and continue at 1C68:0069.</summary>
    private static void SkipRestOfRobotCall(OriginalProgram p)
    {
        var cpu = p.Machine.Cpu;
        ushort ip = p.Machine.Mem.Read16(cpu.Ss, cpu.Sp), cs = p.Machine.Mem.Read16(cpu.Ss, (ushort)(cpu.Sp + 2));
        Assert.Equal((ushort)0x0050, ip);
        Assert.Equal(p.Segment(0x1C68), cs);
        cpu.Sp = (ushort)(cpu.Sp + 4);
        cpu.Cs = cs;
        cpu.IP = 0x0069;
    }

    /// <summary>A machine at the entry of 1E7E:0004 of robot week <paramref name="k"/>.</summary>
    public static OriginalProgram Resume(int k) => OriginalProgram.Resume(TestGameData.DosDir, All[k].AtField);

    /// <summary>The data segment (DGROUP part) of a captured state.</summary>
    public static Dgroup Dgroup(byte[] ds) => new((byte[])ds.Clone());
}
