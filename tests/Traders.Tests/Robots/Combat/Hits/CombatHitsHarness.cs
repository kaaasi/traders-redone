using Traders.Core;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.State;
using Traders.RefEmu;

namespace Traders.Tests.Robots.Combat.Hits;

/// <summary>
/// Runs one hit routine of the battle (finding docs/routines/0EDE_0BEF_treffer.md) in the original (T.EXE loaded with
/// <see cref="OriginalProgram.LoadOnly"/>, direct far call) and the port on a copy of the same data segment. In the original the
/// sound request 21A7:0054 and the drawing routines of the command list (0A96:04D7/0311/013B/0525/057A/05FB, 0A69:0090) are
/// replaced by a far return and recorded with their arguments, as the port's <see cref="HitCommand"/>s are; every routine of
/// the other lanes and of R10 the hit routines call (235F, 1851, 09C3, 1AAC, 1D67, 23AA, 150F:1736/1774, 1E7E:083F/088D/08D3/
/// 08F1/0DB3/0E21, 0535:095C) runs in the original. A frame (21FD:051F, 0D73:00D3, 0A96:06A8) is recorded as "Frame" and
/// so fails the comparison: no hit routine waits for a frame. Compared are the data segment (0..DgroupLayout.Size, with the
/// random state DS:10D2), the number of random draws (code hook on 21FD:01BA), AL where the routine returns a value and the
/// recorded calls. Expected values come only from the RefEmu.
/// </summary>
internal sealed class CombatHitsHarness
{
    public const ushort Seg = 0x0EDE, Field = 0x1E7E;

    private static readonly (ushort Seg, ushort Off, HitCommandKind? Kind, int Args)[] Stubs =
    [
        (0x21A7, 0x0054, HitCommandKind.Sound, 2),
        (0x0A96, 0x04D7, HitCommandKind.FillRect, 5),
        (0x0A96, 0x0311, HitCommandKind.Blit8, 5),
        (0x0A96, 0x013B, HitCommandKind.MaskedBlit, 8),
        (0x0A69, 0x0090, HitCommandKind.Text, 7),
        (0x0A96, 0x0525, HitCommandKind.CellText, 6),
        (0x0A96, 0x057A, HitCommandKind.Number, 7),
        (0x0A96, 0x05FB, HitCommandKind.Money, 7),
        (0x21FD, 0x051F, null, 0),
        (0x0D73, 0x00D3, null, 0),
        (0x0A96, 0x06A8, null, 0),
    ];

    public OriginalProgram P { get; } = OriginalProgram.LoadOnly(TestGameData.DosDir);
    public byte[] Initial { get; }
    public List<string> Calls { get; } = [];
    public int Draws { get; private set; }

    /// <summary>Entries of the original reached in the last run (offset in 0EDE), for branch counts of the tests.</summary>
    public Dictionary<ushort, int> Reached { get; } = [];

    private static readonly ushort[] Counted =
        [0x0C0D, 0x0DC7, 0x1007, 0x1039, 0x11DA, 0x12E8, 0x136C, 0x141A, 0x167B, 0x1851, 0x1B83, 0x1AAC, 0x1D67, 0x23AA];

    /// <param name="prepare">Changes the original before the first call (corrections of #541, <see cref="CorrectedOriginal"/>).</param>
    public CombatHitsHarness(Action<OriginalProgram>? prepare = null)
    {
        if (prepare is not null) prepare(P);
        else P.CorrectFields(); // loot from 1,000 units on (#546); less: the unchanged original
        var m = P.Machine;
        foreach (var (seg, off, kind, args) in Stubs)
        {
            ushort s = P.Segment(seg);
            m.AddCodeHook(s, off, _ => Calls.Add(kind is { } k
                ? $"{k}({string.Join(", ", Enumerable.Range(0, args).Select(i => P.StackArgument(i).ToString("X4")))})"
                : $"Frame {seg:X4}:{off:X4}"));
            m.Mem.Write8(s, off, 0xCB); // retf: the caller removes the arguments
        }
        m.AddCodeHook(P.Segment(0x21FD), 0x01BA, _ => Draws++);
        foreach (ushort entry in Counted)
            m.AddCodeHook(P.Segment(Seg), entry, _ => Reached[entry] = Reached.GetValueOrDefault(entry) + 1);
        Initial = P.DataSegment();
    }

    /// <summary>A copy of the load image's data segment to arrange a case on.</summary>
    public Dgroup Fresh() => new((byte[])Initial.Clone());

    /// <summary>
    /// Runs <paramref name="segment"/>:<paramref name="offset"/> on <paramref name="arranged"/> in the original and
    /// <paramref name="port"/> on a copy; compares everything. The port returns null (no value) or the byte result (AL).
    /// Returns the original's number of random draws.
    /// </summary>
    public int Compare(string label, Dgroup arranged, ushort segment, ushort offset, ushort[] args,
        Func<Dgroup, OriginalRandom, List<HitCommand>, int?> port)
    {
        P.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(P.Dgroup, 0), arranged.Bytes.AsSpan(0, 0x10000).ToArray());
        Calls.Clear();
        Reached.Clear();
        Draws = 0;
        var ported = new Dgroup((byte[])arranged.Bytes.Clone());
        var random = new OriginalRandom(new RecordedClock([]), ported.U32(DgroupLayout.RandomSeed));
        var commands = new List<HitCommand>();
        int? result = port(ported, random, commands);
        ported.Set(DgroupLayout.RandomSeed, random.Seed);
        ushort ax = P.Call(segment, offset, args).Ax;

        byte[] original = P.DataSegment();
        for (int i = 0; i < DgroupLayout.Size; i++)
            if (original[i] != ported.Bytes[i])
                Assert.Fail($"{label}: DS:{i:X4} original {original[i]:X2}, port {ported.Bytes[i]:X2}, before {arranged.Bytes[i]:X2}; reached {string.Join(" ", Reached.Keys.Select(k => k.ToString("X4")))}; calls {string.Join("; ", Calls)}");
        Assert.True(Draws == random.Calls, $"{label}: draws original {Draws}, port {random.Calls}");
        var portCalls = commands.Select(c => c.ToString()).ToList();
        Assert.True(Calls.SequenceEqual(portCalls),
            $"{label}: calls original [{string.Join("; ", Calls)}], port [{string.Join("; ", portCalls)}]");
        if (result is int r) Assert.True((byte)ax == (byte)r, $"{label}: AL original {(byte)ax}, port {(byte)r}");
        return Draws;
    }
}
