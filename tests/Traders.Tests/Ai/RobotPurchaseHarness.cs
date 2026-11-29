using Traders.Core;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Input;

namespace Traders.Tests.Ai;

/// <summary>
/// Runs one entry of 16D6 in the original (T.EXE loaded with <see cref="OriginalProgram.LoadOnly"/>, direct far call) and the
/// port on the same data segment; compares the whole DGROUP, the random state DS:10D2, the number of random() draws and AL
/// where the routine returns a value (docs/routines/16D6_000E_roboterkauf_ki.md). Expected values come only from the RefEmu.
/// </summary>
internal sealed class RobotPurchaseHarness
{
    public const ushort Seg = 0x16D6;

    public readonly OriginalProgram P = OriginalProgram.LoadOnly(TestGameData.DosDir);
    public readonly byte[] Initial;
    public int Draws;

    public RobotPurchaseHarness()
    {
        Initial = P.DataSegment();
        P.Machine.AddCodeHook(P.Segment(0x21FD), 0x01BA, _ => Draws++);
    }

    public Dgroup Reset()
    {
        P.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(P.Dgroup, 0), Initial);
        Draws = 0;
        return new Dgroup(P.DataSegment());
    }

    public void Load(Dgroup d)
    {
        P.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(P.Dgroup, 0), d.Bytes.AsSpan(0, DgroupLayout.Size).ToArray());
        Draws = 0;
    }

    /// <summary>Runs <paramref name="offset"/> in the original and <paramref name="port"/> on a copy; compares everything.</summary>
    public void Compare(string label, Dgroup arranged, ushort offset, ushort[] args, Func<Dgroup, OriginalRandom, int?> port)
    {
        Load(arranged);
        var ported = new Dgroup((byte[])arranged.Bytes.Clone());
        var random = new OriginalRandom(new RecordedClock([]), ported.U32(DgroupLayout.RandomSeed));
        int? result = port(ported, random);
        ported.Set(DgroupLayout.RandomSeed, random.Seed);
        ushort ax = P.Call(Seg, offset, args).Ax;
        ControlHarness.AssertSameData(label, P.DataSegment(), ported.Bytes);
        Assert.True(P.ReadDword(OriginalProgram.RandomStateOffset) == ported.U32(DgroupLayout.RandomSeed), $"{label}: random state");
        Assert.True(Draws == random.Calls, $"{label}: draws original {Draws}, port {random.Calls}");
        if (result is int r) Assert.True((byte)ax == (byte)r, $"{label}: AL original {(byte)ax}, port {r}");
    }
}
