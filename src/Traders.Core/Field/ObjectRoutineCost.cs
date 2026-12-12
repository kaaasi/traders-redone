using Traders.Core.Rules;
using Traders.Core.State;

namespace Traders.Core.Field;

/// <summary>
/// Computing time of the object set-up routines 21AF:022B (save buffers) and 21AF:00CA (an object's frame), which neither the
/// output layers nor the driver count (#429, finding docs/routines/0D73_00D3_rechenzeit.md): their instructions from entry
/// to return, with the runtime helpers LXMUL 0000:4F4E and the huge pointer addition 0000:5101 they call. Both pick the branch
/// of the display mode DS:090E from a table (0, 1, 2, 63h).
/// </summary>
public static class ObjectRoutineCost
{
    private const int AtlasOffset = 0x45D6; // dword, atlas pointer (offset DS:45D6, segment DS:45D8)

    private static int ModeIndex(Dgroup d) => d.U16(Planting.CardMode) switch
    {
        0 => 0,
        1 => 1,
        2 => 2,
        0x63 => 3,
        var m => throw new NotSupportedException($"Display mode {m}: 21AF:00CA/022B use an uninitialised offset."),
    };

    /// <summary>Instructions of 21AF:00CA(object, frame, <paramref name="x"/>, <paramref name="y"/>, mx, my).</summary>
    // [ORIGINAL] 21AF:00CA instruction count: 9 to the table scan; per mode before the display mode 5 (cmp, jz, inc, inc, loop),
    // 2 for the match and 1 for the jump; mode 0 16, mode 1 25 with LXMUL (140h · y), modes 2 and 63h 16; 2 for the mode test,
    // on VGA 20 with 0000:5101 (atlas + offset), else 13; 36 to the return
    public static long Image(Dgroup d, short x, short y)
    {
        int k = ModeIndex(d);
        long n = 9 + 5 * k + 2 + 1;
        int offset;
        switch (k)
        {
            case 0:
                n += 16;
                offset = Int16Math.S(Int16Math.S(y * 0xA0) + x / 8 + 4);
                break;
            case 1:
                n += 25 + LongMath.MulCost(0x140, y);
                offset = unchecked(0x140 * y + x / 4 + 4);
                break;
            default:
                n += 16;
                offset = Int16Math.S(Int16Math.S(y * 0xA0) + x / 2 + 4);
                break;
        }
        n += 2;
        n += k == 1 ? 20 + HugeAddCost(d, offset) : 13;
        return n + 36;
    }

    /// <summary>Instructions of 21AF:022B(object, <paramref name="x1"/>, <paramref name="y1"/>, <paramref name="x2"/>, <paramref name="y2"/>).</summary>
    // [ORIGINAL] 21AF:022B instruction count: 2 + 9 to the table scan; per mode before the display mode 6 (mov, cmp, jz, inc,
    // inc, loop), 3 for the match and 1 for the jump; mode 0 31, mode 1 65 with LXMUL twice (x rounded up to 4 first), modes 2
    // and 63h 31; 2 for the mode test, on VGA 31 with 0000:5101 twice, else 18; 5 for the return
    public static long Buffers(Dgroup d, short x1, short y1, short x2, short y2)
    {
        int k = ModeIndex(d);
        long n = 2 + 9 + 6 * k + 3 + 1 + 2 + 5;
        if (k != 1) return n + 31 + 18;
        short di = Int16Math.S(Int16Math.S(x1 + 3) / 4 << 2), si = Int16Math.S(Int16Math.S(x2 + 3) / 4 << 2);
        n += 65 + LongMath.MulCost(0x140, y1) + LongMath.MulCost(0x140, y2);
        int first = unchecked(0x140 * y1 + di / 4 + 4), second = unchecked(0x140 * y2 + si / 4 + 4);
        return n + 31 + HugeAddCost(d, first) + HugeAddCost(d, second);
    }

    /// <summary>Instructions of 0000:5101 (huge pointer DS:45D8:45D6 plus a non-negative <paramref name="offset"/>).</summary>
    // [ORIGINAL] 0000:5101 instruction count: or, jnl, add, jnc (4), 1 more on a carry of the low words, 10 to the return
    private static long HugeAddCost(Dgroup d, int offset)
    {
        // [APPROX] a negative offset (the routine's subtraction path) never occurs: the object positions are on the screen
        if (offset < 0) throw new NotSupportedException($"0000:5101 with a negative offset {offset}");
        return 4 + (d.U16(AtlasOffset) + (offset & 0xFFFF) > 0xFFFF ? 1 : 0) + 10;
    }
}
