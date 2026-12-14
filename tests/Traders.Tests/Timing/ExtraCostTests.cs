using Traders.Core;
using Traders.Core.Extra;
using Traders.RefEmu;
using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.Tests.Extra;
using C = Traders.Core.Field.FieldCursor;
using F = Traders.Core.Field.FieldGrid;
using L = Traders.Core.State.DgroupLayout;
using X = Traders.Core.Extra.ExtraPhase;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the extra phase 1DEF:000C (#429 A063, spur rechenzeit-phasen part 3): for the random states of
/// <see cref="ExtraDifferentialTests"/> the instructions a routine of 1DEF charges equal those the original executes from its
/// entry to its return (RefEmu, interrupts masked, the call overhead measured). The cost harness
/// (<c>ExtraHarness(cost: true)</c>) replaces only the output, the flips, delays and fades of the scene, the sound, the
/// controls, the wait loop and the load (one far return each, not counted; the sound bodies are taken off the port's side);
/// the routines whose counts the core charges (0609:1912, 1ED9, 1256, 13C5, 21FD:026C, 02C9, 060D, 0245, the typewriter
/// 0A69:0288, random) run in the original.
/// </summary>
public sealed class ExtraCostTests
{
    private const ushort Seg = ExtraHarness.Seg;

    private static readonly Lazy<(ExtraHarness H, long Overhead)> Shared = new(() =>
    {
        var h = new ExtraHarness(cost: true);
        var p = h.Program;
        p.WriteByte(L.KeyState + 0x19, 0);
        long i = p.Machine.Cpu.InstructionCount, q = p.Machine.InterruptInstructions;
        p.Call(0x21FD, 0x0245, []);
        return (h, p.Machine.Cpu.InstructionCount - i - (p.Machine.InterruptInstructions - q) - 6);
    });

    private static ExtraHarness H => Shared.Value.H;

    /// <summary>The port's charge on a copy of the RefEmu's state, then the original's count.</summary>
    private static (long Original, long Port) Cost(ushort off, Action<Dgroup, OriginalRandom, ExtraRecorder, ExtraBoard> port,
        ExtraBoard? board, params ushort[] args)
    {
        var h = H;
        var d = new Dgroup(h.Program.DataSegment());
        var random = new OriginalRandom(new RecordedClock([]), d.U32(L.RandomSeed));
        var rec = new ExtraRecorder(h) { Cost = new LogicCost() };
        var b = board is null ? new ExtraBoard() : ExtraHarness.Copy(board);
        long sound = Traders.Core.Sound.SoundCost.Effect(d);
        port(d, random, rec, b);
        h.Calls.Clear();
        h.StubHits = 0;
        var m = h.Program.Machine;
        long i = m.Cpu.InstructionCount, q = m.InterruptInstructions;
        h.Program.Call(Seg, off, args);
        long original = m.Cpu.InstructionCount - i - (m.InterruptInstructions - q) - Shared.Value.Overhead - h.StubHits;
        return (original, rec.Cost!.Instructions - rec.Sounds * sound);
    }

    private static void Drain(IEnumerable<FieldWait> frames)
    {
        foreach (var _ in frames) { }
    }

    private static void Check(List<string> wrong, string label, (long Original, long Port) c)
    {
        if (c.Original != c.Port) wrong.Add($"{label}: original {c.Original}, port {c.Port}");
    }

    /// <summary>The decision, the board's set-up, its drawing, the notice and the players.</summary>
    // [DIFFERENTIAL] 1DEF:00DB – instruction count
    // [DIFFERENTIAL] 1DEF:0173 – instruction count
    // [DIFFERENTIAL] 1DEF:01AF – instruction count
    // [DIFFERENTIAL] 1DEF:020E – instruction count
    // [DIFFERENTIAL] 1DEF:0308 – instruction count
    // [DIFFERENTIAL] 1DEF:0227 – instruction count (with 0609:1ED9, 1256, 13C5, 1912 and 0308)
    // [DIFFERENTIAL] 1DEF:0105 – instruction count (with 0A69:0288)
    // [DIFFERENTIAL] 1DEF:03CD – instruction count (with 0609:1FCC)
    [GameDataFact]
    public void Set_up_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        var r = new Random(0x1DEF);
        for (int n = 0; n < 300; n++)
        {
            var b = ExtraDifferentialTests.Arrange(H, r, board: false);
            if (r.Next(3) == 0) H.Program.WriteDword(OriginalProgram.RandomStateOffset, ExtraDifferentialTests.SeedFor(r, true));
            Check(wrong, $"00DB case {n}", Cost(0x00DB, (d, rnd, rec, _) => X.Triggered(d, rnd, rec), null));
            b = ExtraDifferentialTests.Arrange(H, r);
            Check(wrong, $"0173 case {n}", Cost(0x0173, (_, rnd, rec, pb) => X.Ground(rnd, pb, rec), b));
            b = ExtraDifferentialTests.Arrange(H, r);
            Check(wrong, $"01AF case {n}", Cost(0x01AF, (_, rnd, rec, pb) => X.Scatter(rnd, pb, rec), b));
            b = ExtraDifferentialTests.Arrange(H, r);
            Check(wrong, $"020E case {n}", Cost(0x020E, (_, _, rec, pb) => X.ClearClaims(pb, rec), b));
            b = ExtraDifferentialTests.Arrange(H, r);
            short cell = (short)r.Next(0, ExtraBoard.Cells);
            Check(wrong, $"0308 case {n}", Cost(0x0308, (d, _, rec, pb) => X.DrawCell(d, rec, pb, cell), b, (ushort)cell));
            b = ExtraDifferentialTests.Arrange(H, r);
            Check(wrong, $"0227 case {n}", Cost(0x0227, (d, rnd, rec, pb) => Drain(X.BoardFrames(d, rnd, rec, pb)), b));
            b = ExtraDifferentialTests.Arrange(H, r);
            Check(wrong, $"0105 case {n}", Cost(0x0105, (d, _, rec, _) => Drain(X.NoticeFrames(d, rec)), b));
            b = ExtraDifferentialTests.Arrange(H, r);
            Check(wrong, $"03CD case {n}", Cost(0x03CD, (d, rnd, rec, _) => X.Players(d, rnd, rec), b));
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
    }

    /// <summary>Picking up with the gain shown, the computer's direction and the credit.</summary>
    // [DIFFERENTIAL] 1DEF:0651 – instruction count (with 06F8 and 0308)
    // [DIFFERENTIAL] 1DEF:07AD – instruction count
    // [DIFFERENTIAL] 1DEF:0751 – instruction count
    [GameDataFact]
    public void Walk_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        var r = new Random(0x0651);
        for (int n = 0; n < 1500; n++)
        {
            var b = ExtraDifferentialTests.Arrange(H, r);
            int pl = (sbyte)H.Program.ReadByte(F.CurrentPlayer);
            int x = (sbyte)H.Program.ReadByte((ushort)(C.CursorX + pl)), y = (sbyte)H.Program.ReadByte((ushort)(C.CursorY + pl));
            int cell = y * 6 + x;
            if (cell < 0 || cell >= ExtraBoard.Cells)
            {
                H.Program.WriteByte((ushort)(C.CursorX + pl), 0);
                H.Program.WriteByte((ushort)(C.CursorY + pl), 0);
                cell = 0;
            }
            if (r.Next(2) == 0)
            {
                b.Goods[cell] = (short)r.Next(0, 4);
                H.WriteBoard(b);
            }
            Check(wrong, $"0651 case {n}", Cost(0x0651, (d, _, rec, pb) => X.Collect(d, rec, pb), b));
            b = ExtraDifferentialTests.Arrange(H, r);
            if (r.Next(10) == 0)
            {
                for (int i = 0; i < ExtraBoard.Cells; i++)
                    if (r.Next(2) == 0) b.Goods[i] = -1;
                    else b.Claims[i] = (byte)((H.Program.ReadByte(F.CurrentPlayer) + 1) % 4);
                H.WriteBoard(b);
            }
            Check(wrong, $"07AD case {n}", Cost(0x07AD, (d, _, rec, pb) => X.Aim(d, pb, rec), b));
            ExtraDifferentialTests.Arrange(H, r, board: false);
            Check(wrong, $"0751 case {n}", Cost(0x0751, (d, _, rec, _) => X.Credit(d, rec), null));
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
    }
}
