using Traders.Core.State;

namespace Traders.Core.Field;

/// <summary>
/// Computing time of the game's own drawing routines of the field scene (#429, finding docs/routines/0D73_00D3_rechenzeit.md):
/// the instructions of the original routine for the data segment at its call, its return included, without the list entries
/// of 0A96 it calls (the output layers charge those). The scene draws the picture itself; the core charges these counts at
/// the point where it emits the drawing request.
/// </summary>
public static class FieldPictureCost
{
    private const int Owner = FieldGrid.Owner, Kind = FieldGrid.Kind, Terrain = 0x45DA;
    private const int SoldX = 0x3CAF, SoldY = 0x3CB3;

    private static int At(int offset) => Int16Math.U(offset);
    private static int Cell(short x, short y) => Int16Math.U(Int16Math.S(x * 6) + y);

    /// <summary>Instructions of 0609:1C83(x, y) (one field: 1540 and 1CF4 when inside).</summary>
    // [ORIGINAL] 0609:1C83 instruction count: 14 + 0609:10A7 to the inside test; outside 1 + 4, inside 11 + 1540 + 1CF4 + 4
    public static long Field(Dgroup d, short x, short y) =>
        14 + FieldGrid.InsideCost(d, x, y) + (FieldGrid.Inside(d, x, y) ? 11 + Tile(d, x, y) + Border(d, x, y) + 4 : 1 + 4);

    /// <summary>Instructions of 0609:1CB1(x, y) (the field and its four neighbours through 1C83).</summary>
    // [ORIGINAL] 0609:1CB1 instruction count: 48 with the five calls of 1C83 (self, left, right, up, down)
    public static long FieldAndNeighbours(Dgroup d, short x, short y) =>
        48 + Field(d, x, y) + Field(d, Int16Math.S(x - 1), y) + Field(d, Int16Math.S(x + 1), y)
        + Field(d, x, Int16Math.S(y - 1)) + Field(d, x, Int16Math.S(y + 1));

    /// <summary>Own instructions of 0609:1540(x, y) (the field's tile and terrain edges).</summary>
    // [ORIGINAL] 0609:1540 instruction count: 25 + 0609:10A7 to the inside test (outside 1 + 5); 27 to the terrain test;
    // terrain 3: 2 + 2 + 13 (no kind), 2 + 2 + 2 + 16 (HQ) or 2 + 2 + 2 + 14 (else), 1; terrain 2: 2 + 21 (no kind) or
    // 2 + 14, 1; other terrain 3 + 4 (terrain 0) or 3 + 3, 7, per edge test 2 or 4 and 9 for a neighbour inside (same terrain:
    // 1), 90, 22 with a kind; 5 for the return
    public static long Tile(Dgroup d, short x, short y)
    {
        long n = 25 + FieldGrid.InsideCost(d, x, y);
        if (!FieldGrid.Inside(d, x, y)) return n + 1 + 5;
        int cell = Cell(x, y);
        short kind = d.S8(At(Kind + cell)), terrain = d.S8(At(Terrain + cell));
        n += 27;
        if (terrain == 3) return n + 2 + 2 + (kind == -2 ? 13 : 2 + (kind == 4 ? 16 : 14)) + 1 + 5;
        if (terrain == 2) return n + 2 + (kind == -2 ? 21 : 14) + 1 + 5;
        n += 3 + (terrain == 0 ? 4 : 3) + 7;
        long Edge(bool test, int neighbour) =>
            test ? 9 + (d.S8(At(Terrain + cell + neighbour)) == terrain ? 1 : 0) : 0;
        n += Edge(y > 0, -1) + 2 + Edge(x > 0, -6) + 4 + Edge(Int16Math.S(d.S16(FieldGrid.Columns) - 1) > x, 6)
             + 4 + Edge(Int16Math.S(d.S16(FieldGrid.Rows) - 1) > y, 1);
        return n + 90 + (kind != -2 ? 22 : 0) + 5;
    }

    /// <summary>Own instructions of 0609:1CF4(x, y) (the owner's border and the sale mark).</summary>
    // [ORIGINAL] 0609:1CF4 instruction count: 15 to the owner test (free: 1 + 5); 29, 9, 9 and 9 to the four calls of 1E6B
    // (left, right, up, down), after each a border line 9, 13, 9 or 13; 9 to the sale mark test, 5, 22 for the mark; 5
    public static long Border(Dgroup d, short x, short y)
    {
        int cell = Cell(x, y);
        short owner = d.S8(At(Owner + cell));
        if (owner == -1) return 15 + 1 + 5;
        long n = 15 + 29 + 9 + 9 + 9 + 9 + 5;
        n += Differs(d, Int16Math.S(x - 1), y, owner, out bool left) + (left ? 9 : 0);
        n += Differs(d, Int16Math.S(x + 1), y, owner, out bool right) + (right ? 13 : 0);
        n += Differs(d, x, Int16Math.S(y - 1), owner, out bool up) + (up ? 9 : 0);
        n += Differs(d, x, Int16Math.S(y + 1), owner, out bool down) + (down ? 13 : 0);
        if (d.S8(At(SoldX + owner)) == x)
        {
            n += 5;
            if (d.S8(At(SoldY + owner)) == y) n += 22;
        }
        return n;
    }

    /// <summary>Instructions of 0609:1E6B(x, y, owner): 1 when outside or owned by another.</summary>
    // [ORIGINAL] 0609:1E6B instruction count: 10 + 0609:10A7; outside 2, inside 9 + 2; 2 for the return
    private static long Differs(Dgroup d, short x, short y, short owner, out bool differs)
    {
        bool inside = FieldGrid.Inside(d, x, y);
        differs = !inside || d.S8(At(Owner + Cell(x, y))) != owner;
        return 10 + FieldGrid.InsideCost(d, x, y) + (inside ? 9 + 2 : 2) + 2;
    }

    /// <summary>Own instructions of 0609:1854 (the player's rank with 1879 and 1A61).</summary>
    // [ORIGINAL] 0609:1854 instruction count: 12 with the call of 1879, 3 with the call of 1A61 and the return; 1879: 19 to
    // the rank test, 27 for a rank above 0, 2; 1A61: 7, with the purchase marker 15 + 1, 2
    public static long Rank(Dgroup d)
    {
        int p = d.S8(FieldGrid.CurrentPlayer);
        return 12 + 19 + (d.U8(At(0x3D42 + p)) > 0 ? 27 : 0) + 2 + 3 + 7 + (d.U8(At(Planting.Purchase + p)) == 1 ? 15 + 1 : 0) + 2;
    }

    /// <summary>Own instructions of 0609:1A97 (purchase used), its call of 0A96:0311 included.</summary>
    // [ORIGINAL] 0609:1A97 instruction count: 20 (no branch)
    public const long PurchaseUsed = 20;

    /// <summary>Instructions of 0609:0EDD (out of time) with 21BA, 21AF:045E and the rank 1854.</summary>
    // [ORIGINAL] 0609:0EDD instruction count: 21 with 21BA (9, with 21AF:045E 9) and 1854
    public static long OutOfTime(Dgroup d) => 21 + 9 + 9 + Rank(d);
}
