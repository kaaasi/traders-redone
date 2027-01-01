using Traders.Core;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Input;

namespace Traders.Tests.Ai.Combat;

/// <summary>
/// Runs one entry of the battle AI 150F in the original (T.EXE loaded with <see cref="OriginalProgram.LoadOnly"/>, direct far
/// call) and the port on the same data segment; compares the whole DGROUP, the random state DS:10D2, the number of random()
/// draws and AL or AX where the routine returns a value (docs/routines/150F_0000_kampf_ki.md). Expected values come only from
/// the RefEmu. Also counts the calls of the inner routines (<see cref="Calls"/>) so tests can show which branches they reached.
/// </summary>
internal sealed class CombatAiHarness
{
    public const ushort Seg = 0x150F;

    public readonly OriginalProgram P = OriginalProgram.LoadOnly(TestGameData.DosDir);
    public readonly byte[] Initial;
    public int Draws;
    public readonly Dictionary<ushort, int> Calls = [];

    private static readonly ushort[] Counted =
    [
        0x000B, 0x18A0, 0x18F1, 0x1A8E, 0x1AD8, 0x1BFE, 0x07C2, 0x0844, 0x0964, 0x09CA, 0x0AB4, 0x0BB6, 0x0C0B, 0x0C60, 0x0C7E,
        0x0DCC, 0x0DEC, 0x0FA3, 0x0FD4, 0x100B, 0x11E9, 0x12CF, 0x13C6, 0x140E, 0x15AB, 0x15E2, 0x15F2, 0x1629, 0x1644,
    ];

    public CombatAiHarness()
    {
        P.CorrectMoney(); // debts at the battle's start (150F:004C, #541)
        Initial = P.DataSegment();
        P.Machine.AddCodeHook(P.Segment(0x21FD), 0x01BA, _ => Draws++);
        foreach (ushort entry in Counted)
            P.Machine.AddCodeHook(P.Segment(Seg), entry, _ => Calls[entry] = Calls.GetValueOrDefault(entry) + 1);
    }

    public Dgroup Fresh() => new((byte[])Initial.Clone());

    public void Load(Dgroup d)
    {
        P.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(P.Dgroup, 0), d.Bytes.AsSpan(0, DgroupLayout.Size).ToArray());
        Draws = 0;
    }

    /// <summary>
    /// Runs <paramref name="offset"/> in the original and <paramref name="port"/> on a copy; compares everything. The port
    /// returns null (no value), a byte result (compared with AL) or a word result (compared with AX) as <paramref name="width"/> says.
    /// Returns the number of random() draws of the original.
    /// </summary>
    public int Compare(string label, Dgroup arranged, ushort offset, ushort[] args, Func<Dgroup, OriginalRandom, int?> port,
        int width = 0)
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
        if (result is int r)
        {
            if (width == 1) Assert.True((byte)ax == (byte)r, $"{label}: AL original {(byte)ax}, port {(byte)r}");
            else Assert.True(ax == (ushort)r, $"{label}: AX original {(short)ax}, port {(short)r}");
        }
        return Draws;
    }
}
