using Traders.Core;
using Traders.Core.Field;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Input;

namespace Traders.Tests.Ai;

/// <summary>
/// Differential tests of the two field helpers the computer turn needs (findings docs/routines/0609_074D_pflanzbar.md and
/// 0609_100F_nachbar.md). The same data segment goes into the original (RefEmu, LoadOnly, direct Call) and the port; AL and
/// the whole data segment must match. These routines write nothing to the data segment.
/// </summary>
public class PlantingAiHelpersDifferentialTests
{
    private const ushort Seg = 0x0609;
    private const int Owner = 0x4442, Kind = 0x2EB1, Quality = 0x45DA, Cols = 0x08FC, Rows = 0x08FE, Cur = 0x37AA;
    private const int LoopX = 0x2EB0, LoopY = 0x2F00;

    private static (OriginalProgram P, byte[] Initial) Load()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        return (p, p.DataSegment());
    }

    private static void Arrange(OriginalProgram p, byte[] initial, Random r)
    {
        p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
        p.WriteWord(Cols, (ushort)r.Next(1, 10));
        p.WriteWord(Rows, (ushort)r.Next(1, 7));
        p.WriteByte(Cur, (byte)r.Next(4));
        for (int c = 0; c < 9 * 6; c++)
        {
            p.WriteByte((ushort)(Owner + c), (byte)(r.Next(4) == 0 ? 0xFF : r.Next(4)));
            p.WriteByte((ushort)(Kind + c), (byte)new[] { -2, 0, 1, 2, 3, 4 }[r.Next(6)]);
            p.WriteByte((ushort)(Quality + c), (byte)r.Next(0, 4));
        }
    }

    // [DIFFERENTIAL] 0609:074D
    [GameDataFact]
    public void CanPlant_matches_the_original()
    {
        var (p, initial) = Load();
        var r = new Random(0x074D);
        for (int n = 0; n < 800; n++)
        {
            Arrange(p, initial, r);
            p.WriteByte(LoopX, (byte)(r.Next(10) == 0 ? r.Next(-2, 11) : r.Next(0, 9)));
            p.WriteByte(LoopY, (byte)(r.Next(10) == 0 ? r.Next(-2, 8) : r.Next(0, 6)));
            var ds = new Dgroup(p.DataSegment());
            byte al = (byte)p.Call(Seg, 0x074D).Ax;
            Assert.True(al == (PlantingAiHelpers.CanPlant(ds) ? 1 : 0),
                $"074D case {n}: x={ds.S8(LoopX)} y={ds.S8(LoopY)} al={al}");
            ControlHarness.AssertSameData($"074D case {n}", p.DataSegment(), ds.Bytes);
        }
    }

    // [DIFFERENTIAL] 0609:100F
    [GameDataFact]
    public void HasOwnNeighbour_matches_the_original()
    {
        var (p, initial) = Load();
        var r = new Random(0x100F);
        for (int n = 0; n < 800; n++)
        {
            Arrange(p, initial, r);
            short x = (short)(r.Next(10) == 0 ? r.Next(-2, 11) : r.Next(0, 9));
            short y = (short)(r.Next(10) == 0 ? r.Next(-2, 8) : r.Next(0, 6));
            var ds = new Dgroup(p.DataSegment());
            byte al = (byte)p.Call(Seg, 0x100F, (ushort)x, (ushort)y).Ax;
            Assert.True(al == (PlantingAiHelpers.HasOwnNeighbour(ds, x, y) ? 1 : 0), $"100F({x},{y}) case {n}");
            ControlHarness.AssertSameData($"100F case {n}", p.DataSegment(), ds.Bytes);
        }
    }

    /// <summary>Edge setup of R12P2-2 (#370): quality 0..4 and 80h..FFh, columns/rows at and below 0 and around the limit.</summary>
    private static void ArrangeEdges(OriginalProgram p, byte[] initial, Random r)
    {
        Arrange(p, initial, r);
        p.WriteWord(Cols, (ushort)r.Next(-3, 11));
        p.WriteWord(Rows, (ushort)r.Next(-3, 9));
        for (int c = 0; c < 9 * 6; c++)
            p.WriteByte((ushort)(Quality + c), (byte)(r.Next(8) == 0 ? r.Next(0x80, 0x100) : r.Next(0, 5)));
    }

    // [DIFFERENTIAL] 0609:074D
    [GameDataFact]
    public void CanPlant_matches_the_original_at_signed_limits_and_quality_4()
    {
        var (p, initial) = Load();
        var r = new Random(0x174D);
        for (int n = 0; n < 800; n++)
        {
            ArrangeEdges(p, initial, r);
            int cols = (short)p.ReadWord(Cols), rows = (short)p.ReadWord(Rows);
            // coordinates around the limits cols-1 / rows-1 (signed compare 08FC - 1) and outside
            p.WriteByte(LoopX, (byte)(r.Next(3) == 0 ? r.Next(-3, 11) : cols - 1 + r.Next(-1, 3)));
            p.WriteByte(LoopY, (byte)(r.Next(3) == 0 ? r.Next(-3, 9) : rows - 1 + r.Next(-1, 3)));
            var ds = new Dgroup(p.DataSegment());
            byte al = (byte)p.Call(Seg, 0x074D).Ax;
            Assert.True(al == (PlantingAiHelpers.CanPlant(ds) ? 1 : 0),
                $"074D edge case {n}: cols={cols} rows={rows} x={ds.S8(LoopX)} y={ds.S8(LoopY)} al={al}");
            ControlHarness.AssertSameData($"074D edge case {n}", p.DataSegment(), ds.Bytes);
        }
    }

    /// <summary>
    /// R12SP3-1 (rest of #370): the signed compare <c>x &lt; Columns - 1</c> of 0609:07B2 (jnl) at fixed cases. Quality 3, free field,
    /// kind 4 on the right, so the compare alone decides: Columns in {0, -1, -8000h} (Columns - 1 = -1, -2, 7FFFh), x in {-1, 0}.
    /// The mutation <c>(ushort)x &lt; (ushort)(Columns - 1)</c> flips the result of every one of these six cases but one; the cases
    /// are not left to the random edge test, which meets the combination hardly ever. Expected values come only from the RefEmu.
    /// </summary>
    // [DIFFERENTIAL] 0609:074D
    [GameDataFact]
    public void CanPlant_matches_the_original_at_fixed_signed_compare_cases()
    {
        var (p, initial) = Load();
        int planted = 0, refused = 0;
        foreach (short columns in new short[] { 0, -1, short.MinValue })
            foreach (short x in new short[] { -1, 0 })
            {
                p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
                p.WriteWord(Cols, (ushort)columns);
                p.WriteWord(Rows, 1);
                p.WriteByte(LoopX, (byte)x);
                p.WriteByte(LoopY, 0);
                ushort cell = (ushort)(x * 6);                       // 0609:074D: (x * 6 + y) in 16 bits, y = 0
                p.WriteByte((ushort)(Quality + cell), 3);
                p.WriteByte((ushort)(Owner + cell), 0xFF);
                p.WriteByte((ushort)(0x2EB7 + cell), 4);             // right neighbour: kind 4 (FieldGrid.Kind + 6)
                p.WriteByte((ushort)(0x2EAB + cell), 0);             // left neighbour: not kind 4
                var ds = new Dgroup(p.DataSegment());
                byte al = (byte)p.Call(Seg, 0x074D).Ax;
                Assert.True(al == (PlantingAiHelpers.CanPlant(ds) ? 1 : 0), $"074D fixed case columns={columns} x={x}: original {al}");
                ControlHarness.AssertSameData($"074D fixed case columns={columns} x={x}", p.DataSegment(), ds.Bytes);
                if (al == 1) planted++; else refused++;
            }
        Assert.True(planted > 0 && refused > 0, $"both outcomes expected: planted {planted}, refused {refused}");
    }

    // [DIFFERENTIAL] 0609:100F
    [GameDataFact]
    public void HasOwnNeighbour_matches_the_original_near_16_bit_limits()
    {
        var (p, initial) = Load();
        var r = new Random(0x1010);
        short[] big = { 0x7FFF, short.MinValue, -0x7FFF, 0x7FFE, 0x1FFF, -0x2000, 0x8000 - 0x100 };
        for (int n = 0; n < 800; n++)
        {
            ArrangeEdges(p, initial, r);
            short x = (short)(r.Next(2) == 0 ? big[r.Next(big.Length)] + r.Next(-1, 2) : r.Next(-3, 11));
            short y = (short)(r.Next(2) == 0 ? big[r.Next(big.Length)] + r.Next(-1, 2) : r.Next(-3, 9));
            var ds = new Dgroup(p.DataSegment());
            byte al = (byte)p.Call(Seg, 0x100F, (ushort)x, (ushort)y).Ax;
            Assert.True(al == (PlantingAiHelpers.HasOwnNeighbour(ds, x, y) ? 1 : 0), $"100F edge ({x},{y}) case {n}");
            ControlHarness.AssertSameData($"100F edge case {n}", p.DataSegment(), ds.Bytes);
        }
    }
}
