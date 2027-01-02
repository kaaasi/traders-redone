using Traders.Core.State;

namespace Traders.Core.Field;

/// <summary>
/// Two field-layer helpers of segment 0609 that the computer turn 135D needs (findings
/// docs/routines/0609_074D_pflanzbar.md and 0609_100F_nachbar.md): whether a plot may be planted and whether a field borders
/// the current player's land. Owned by lane anbau-ki (R5P-2). Pure predicates on the data segment, no random, no state change.
/// </summary>
public static class PlantingAiHelpers
{
    private const int LoopX = 0x2EB0;   // global loop column (sbyte)
    private const int LoopY = 0x2F00;   // global loop row (sbyte)
    private const int KindLeft = 0x2EAB;  // FieldGrid.Kind - 6, i.e. field (x-1, y)
    private const int KindRight = 0x2EB7; // FieldGrid.Kind + 6, i.e. field (x+1, y)

    private static int Cell(short x, short y) => Int16Math.U(Int16Math.S(x * 6) + y);

    /// <summary>
    /// 0609:074D – 1 if the field at the global loop coordinates DS:2EB0/2F00 may be planted: a quality-3 field only while free,
    /// and no horizontally adjacent HQ (left when x &gt; 0, right when x &lt; columns-1).
    /// </summary>
    // [ORIGINAL] 0609:074D
    public static bool CanPlant(Dgroup d) => CanPlant(d, d.S8(LoopX), d.S8(LoopY));

    /// <summary>The same for the field (x, y).</summary>
    public static bool CanPlant(Dgroup d, short x, short y)
    {
        int cell = Cell(x, y);
        if (d.S8(Int16Math.U(DgroupLayout.FieldQuality + cell)) != 3) return false; // only quality-3 terrain
        if (d.U8(Int16Math.U(FieldGrid.Owner + cell)) != 0xFF) return false;         // and only while free
        if (x > 0 && d.U8(Int16Math.U(KindLeft + cell)) == 4) return false;
        if (x < Int16Math.S(d.S16(FieldGrid.Columns) - 1) && d.U8(Int16Math.U(KindRight + cell)) == 4) return false;
        return true;
    }

    /// <summary>Instructions of 0609:074D from its entry to its return for the data segment (computing time, #429).</summary>
    // [ORIGINAL] 0609:074D instruction count: 13 to the quality test (not 3: 4 more); 11 to the owner test (taken: 4 more);
    // 2 for the test of x above 0, then 11 for the left field (an HQ: 4 more); 6 for the test of x below columns - 1, then
    // 11 for the right field; 4 for the result and the return
    public static long CanPlantCost(Dgroup d)
    {
        short x = d.S8(LoopX), y = d.S8(LoopY);
        int cell = Cell(x, y);
        if (d.S8(Int16Math.U(DgroupLayout.FieldQuality + cell)) != 3) return 13 + 4;
        if (d.U8(Int16Math.U(FieldGrid.Owner + cell)) != 0xFF) return 13 + 11 + 4;
        long n = 13 + 11 + 2;
        if (x > 0)
        {
            n += 11;
            if (d.U8(Int16Math.U(KindLeft + cell)) == 4) return n + 4;
        }
        n += 6;
        if (x < Int16Math.S(d.S16(FieldGrid.Columns) - 1)) n += 11;
        return n + 4;
    }

    /// <summary>0609:100F(x, y) – 1 if one of the four orthogonal neighbours (left, right, up, down) is owned by DS:37AA.</summary>
    // [ORIGINAL] 0609:100F
    public static bool HasOwnNeighbour(Dgroup d, short x, short y) =>
        FieldGrid.OwnedByCurrent(d, Int16Math.S(x - 1), y) || FieldGrid.OwnedByCurrent(d, Int16Math.S(x + 1), y) ||
        FieldGrid.OwnedByCurrent(d, x, Int16Math.S(y - 1)) || FieldGrid.OwnedByCurrent(d, x, Int16Math.S(y + 1));

    /// <summary>Instructions of 0609:100F(x, y) from its entry to its return (computing time, #429).</summary>
    // [ORIGINAL] 0609:100F instruction count: 11 to the first call of 1072, 5 to each further call, 4 after each call; 2 for
    // the result and 4 for the return
    public static long HasOwnNeighbourCost(Dgroup d, short x, short y)
    {
        long n = 11 - 5 + 2 + 4;
        foreach (var (nx, ny) in new[] { (Int16Math.S(x - 1), y), (Int16Math.S(x + 1), y), (x, Int16Math.S(y - 1)), (x, Int16Math.S(y + 1)) })
        {
            n += 5 + FieldGrid.OwnedByCurrentCost(d, nx, ny) + 4;
            if (FieldGrid.OwnedByCurrent(d, nx, ny)) break;
        }
        return n;
    }
}
