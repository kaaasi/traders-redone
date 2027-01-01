using Traders.Core.Field;
using Traders.Core.Robots.Combat;
using Traders.Core.Rules;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;
using T = Traders.Core.Trade.TradeLayout;

namespace Traders.Core.Trade;

/// <summary>
/// Computing time of the trade's drawing routines in 0C29 and 0B9F (#429 A063, rechenzeit-folge part 5; finding
/// docs/routines/0B9F_0002_handel.md): their own instructions from entry to return, the far calls of the output routines they
/// make included (the list and driver routines 0A96/0A69/23CD, the number formatting 2295:0001 and the stock pictures
/// 0C29:1163/146B are charged by the output, not here), the runtime helper LDIV 0000:4F89 and the palette routines 21FD:026C/02C9
/// included. Each count is a function of the data segment at the routine's entry.
/// </summary>
public static class TradeCost
{
    private static int P(Dgroup d) => d.S8(T.Player);

    private static byte Role(Dgroup d, int p) => d.U8(T.Byte(T.Role, p));

    private static bool Party(Dgroup d, int p) => (d.U8(T.Byte(T.PlayerBits, p)) & d.U8(T.DealParties)) != 0;

    /// <summary>Instructions of 0C29:0F68 (the marker of player DS:37AA cleared).</summary>
    // [ORIGINAL] 0C29:0F68 instruction count: 8 to the role test, 2 (buyer) or 1, 23 up to the call of 0A96:04D7, 4 after it
    public static long ClearMarker(Dgroup d) => 8 + (Role(d, P(d)) == T.Buyer ? 2 : 1) + 23 + 4;

    /// <summary>Instructions of 0C29:09BB (cash and stock of player DS:37AA).</summary>
    // [ORIGINAL] 0C29:09BB instruction count: 16 to the picture test; picture A 63 + 4; picture B 1 + 28, 2 (buyer) or 1, 36,
    // 2 (buyer) or 1, 8 + 4
    public static long PlayerNumbers(Dgroup d)
    {
        if (d.U8(T.Variant) == 0) return 16 + 63 + 4;
        long b = Role(d, P(d)) == T.Buyer ? 2 : 1;
        return 16 + 1 + 28 + b + 36 + b + 8 + 4;
    }

    /// <summary>Instructions of 0C29:0B60 (the need of player DS:37AA), with LDIV(need, 10).</summary>
    // [ORIGINAL] 0C29:0B60 instruction count: 9 to the sign test of the need's high word; negative 1; positive 1 (jg); zero 1
    // + 2 for the low word; with need ≤ 0 then 1, else 2 for the picture test and 1 (picture B) or 35 with LDIV; 2 for the return
    public static long Need(Dgroup d)
    {
        int need = d.S32(T.Dword(T.Need, P(d)));
        short high = (short)(need >> 16);
        long n = 9 + (high < 0 ? 1 : high > 0 ? 1 : 3) + 2;
        if (need <= 0) return n + 1;
        return n + 2 + (d.U8(T.Variant) == 1 ? 1 : 35 + LongMath.DivCost(need, 10));
    }

    /// <summary>Instructions of 0C29:0CC1 (the countdown bar).</summary>
    // [ORIGINAL] 0C29:0CC1 instruction count: 6 to the picture test; picture A 4 + 1 above 1Eh, 18 to the second test, then 1
    // (≤ 1Eh) or 5 + 1 (remainder above 1Eh) + 17; picture B 4 + 1 above 39h, 12; 4 for the return
    public static long Countdown(Dgroup d)
    {
        short r = d.S16(Rules.Countdown.Remaining);
        long n = 6 + 4;
        if (d.U8(T.Variant) != 0) return n + 4 + (r > 0x39 ? 1 : 0) + 12;
        n += 4 + (r > 0x1E ? 1 : 0) + 18;
        if (r <= 0x1E) return n + 1;
        return n + 5 + (Int16Math.S(r - 0x1E) > 0x1E ? 1 : 0) + 17;
    }

    /// <summary>Instructions of 0C29:0D6A (one step of the countdown bar).</summary>
    // [ORIGINAL] 0C29:0D6A instruction count: 8 to the sign test, negative 1; 5 to the picture test; picture A: 2, above 3Ch 1,
    // else 4 + 3 (above 1Eh), 2 + 2 (above 1Eh) or 1, 19; picture B: 2, above 39h 1, else 12; 5 for the return
    public static long CountdownStep(Dgroup d)
    {
        short r = d.S16(Rules.Countdown.Remaining);
        long n = 8 + 5;
        if (r < 0) return n + 1;
        n += 5;
        short si = Int16Math.S(r + 1);
        if (d.U8(T.Variant) != 0) return n + 2 + (si > 0x39 ? 1 : 12);
        n += 2;
        if (si > 0x3C) return n + 1;
        return n + 4 + (si > 0x1E ? 3 : 0) + 2 + (si > 0x1E ? 2 : 1) + 19;
    }

    /// <summary>Instructions of 0C29:04BD (the trade's colours), with 21FD:026C and 21FD:02C9.</summary>
    // [ORIGINAL] 0C29:04BD instruction count: 8 with the call of 21FD:026C, 4 to the ware test; ware 2: 2, 5 colours of 7 + 3
    // and 6 tests of 2; 2 for the ware 3 test; ware 3: 2, 3 colours and 4 tests; 3 for the return
    public static long Palette(Dgroup d)
    {
        short ware = d.S16(T.Ware);
        long n = 8 + Battle.BasePaletteCost + 4 + 2 + 3;
        if (ware == 2) n += 2 + 5 * (7 + Battle.ColourCost + 3) + 6 * 2;
        else if (ware == 3) n += 2 + 3 * (7 + Battle.ColourCost + 3) + 4 * 2;
        return n;
    }

    /// <summary>Instructions of 0C29:0B1F (the base price).</summary>
    // [ORIGINAL] 0C29:0B1F instruction count: 26 up to the call of 0A96:057A, 5 after it
    public const long BasePrice = 26 + 5;

    /// <summary>Instructions of 0C29:0E01 (the markers of all players).</summary>
    // [ORIGINAL] 0C29:0E01 instruction count: 8; per player the loop test 2 and the jump 1, 6 + 5 to the role test; buyer 6, 3
    // (deal party) or 2, 3; seller 5 + 6, 3 or 2, 3; withdrawn 5 + 3; 14 with the call of 23CD:06D4, 9 to the withdrawn test;
    // withdrawn 1, else 2 (position < 0), 2 (≥ 64h), else 13, 14 and 19 with the calls of 2295:0001, 23CD:05C3, 23CD:05DD and 1;
    // the increment 1; the last test 2 and 5 for the return
    public static long Markers(Dgroup d)
    {
        long n = 8 + 2 + 5;
        for (int p = 0; p < 4; p++)
        {
            byte role = Role(d, p);
            short pos = d.S16(T.Word(T.Position, p));
            n += 3 + 6 + 5;
            n += role == T.Buyer ? 6 + (Party(d, p) ? 3 : 2) + 3
                : role == T.Seller ? 5 + 6 + (Party(d, p) ? 3 : 2) + 3
                : 5 + 3;
            n += 14 + 9;
            if (role == T.Withdrawn) n += 1;
            else if (pos < 0) n += 2;
            else if (pos >= 0x64) n += 4;
            else n += 4 + 13 + 14 + 19 + 1;
            n += 1;
        }
        return n;
    }

    /// <summary>Instructions of 0C29:0BD9(<paramref name="item"/>, x, y) (a panel of the board, picture A).</summary>
    // [ORIGINAL] 0C29:0BD9 instruction count: 8 to the item test; item 4 55, else 15; 4 for the return
    private static long Panel(short item) => 8 + (item == 4 ? 55 : 15) + 4;

    /// <summary>[ORIGINAL] 0C29:1050 instruction count: 31 with the call of 0A96:020E (the label).</summary>
    private const long Label = 31;

    /// <summary>[ORIGINAL] 0C29:0C8A instruction count: 5, four rows of 18 with the call of 0A69:002C, five tests of 2, 3.</summary>
    private const long Column = 5 + 4 * 18 + 5 * 2 + 3;

    /// <summary>Instructions of 0C29:0635 (the board) with 065C or 0739 and 0B1F.</summary>
    // [ORIGINAL] 0C29:0635 instruction count: 3 with the call of 0A96:001B, 2 for the picture test, 2 with the call of 065C
    // (picture A) or 1 with 0739, 1 with 0B1F, 1 with 0A96:06A8, 2 for the return
    // [ORIGINAL] 0C29:065C instruction count: 6, five loop tests of 2; per player 16 with the call of 0BD9(p), 6 to the role
    // test, 6 with 0BD9(8) and 2 (buyer) or 6 with 0BD9(6) and 1, the increment 1; then 6 with 0BD9(4), 6 with 0BD9(9), 4 with
    // 1050, 8 with 0BD9(5), 3 for the test of DS:2BCE, above 0 4 with 0C8A and 1; 4 with 0C8A and 5 for the return
    // [ORIGINAL] 0C29:0739 instruction count: 5; per player the loop test 2 and the jump 1, 10 to the role test; buyer 74, 15
    // (panel x 0) or 13, 1 + 1; other 1 + 74, 15 (panel x 100h) or 13, 1; the last test 2, 44 with 1050, above 0 5 with 0C8A;
    // 8 with 0C8A
    public static long Board(Dgroup d)
    {
        long n = 3 + 2 + 1 + 1 + 2 + BasePrice;
        bool scale = d.S16(T.ScaleX) > 0;
        if (d.U8(T.Variant) == 0)
        {
            n += 2 + 6 + 5 * 2;
            for (int p = 0; p < 4; p++)
                n += 16 + Panel((short)p) + 6 + 6 + Panel(Role(d, p) == T.Buyer ? (short)8 : (short)6) + (Role(d, p) == T.Buyer ? 2 : 1) + 1;
            n += 6 + Panel(4) + 6 + Panel(9) + 4 + Label + 8 + Panel(5) + 3 + (scale ? 4 + Column + 1 : 0) + 4 + Column + 5;
            return n;
        }
        n += 1 + 5;
        for (int p = 0; p < 4; p++)
        {
            short x = d.S16(T.Word(T.PanelX, p));
            n += 3 + 10 + (Role(d, p) == T.Buyer ? 74 + (x == 0 ? 15 : 13) + 1 + 1 : 1 + 74 + (x == 0x100 ? 15 : 13) + 1);
        }
        return n + 2 + 44 + Label + (scale ? 5 + Column : 0) + 8 + Column;
    }

    /// <summary>Instructions of 0C29:134D (the stock bars of player DS:37AA), with LDIV(need, 10).</summary>
    // [ORIGINAL] 0C29:134D instruction count: 8 to the role test, 2 (buyer) or 1, 1 + 2 for the card test, 1 on card 1, 18 with
    // the call of 146B, 3 to the ware test; except ware 3: 7, then the need's sign as in 0B60 (negative 0, positive 1, zero 3)
    // and with need > 0 18 with LDIV and 8 + 1 with 146B; 23 with 146B, 1, 20 and 3 for the return
    public static long StockBars(Dgroup d)
    {
        int p = P(d);
        long n = 8 + (Role(d, p) == T.Buyer ? 2 : 1) + 3 + (d.S16(Planting.CardMode) == 1 ? 1 : 0) + 18 + 3;
        if (d.S16(T.Ware) != 3)
        {
            int need = d.S32(T.Dword(T.Need, p));
            short high = (short)(need >> 16);
            n += 7 + (high < 0 ? 0 : high > 0 ? 1 : 3);
            if (need > 0) n += 18 + LongMath.DivCost(need, 10) + 8 + 1;
        }
        return n + 23 + 1 + 20 + 3;
    }

    /// <summary>Instructions of 0C29:109F (the stock of player DS:37AA) with 0B60 or 134D.</summary>
    // [ORIGINAL] 0C29:109F instruction count: 5 to the picture test; picture A 2, per stock picture 15 for the test and 9 with
    // the calls of 0A96:001B, 1163, 0A96:06A8, the last test 15, 3 with 0B60, 2; picture B 2 with 134D, 1; 3 for the return
    public static long Stock(Dgroup d)
    {
        if (d.U8(T.Variant) != 0) return 5 + 2 + StockBars(d) + 1 + 3;
        short pictures = Math.Min(Int16Math.Div(d.S16(T.Stock(d, P(d))), 10), (short)100); // a full tank (#546)
        return 5 + 2 + Math.Max(0, (int)pictures) * (15 + 9) + 15 + 3 + Need(d) + 2 + 3;
    }

    /// <summary>Instructions of 0C29:1108(<paramref name="direction"/>) (the stock after a deal) with 0B60 or 134D.</summary>
    // [ORIGINAL] 0C29:1108 instruction count: 5 to the picture test; picture A 17, 7 (bought) or 8 with the call of 1163, 2
    // with 0B60, 1; picture B 1 with 134D; 3 for the return
    public static long StockChange(Dgroup d, short direction)
    {
        if (d.U8(T.Variant) != 0) return 5 + 1 + StockBars(d) + 3;
        return 5 + 17 + (direction == 1 ? 7 : 8) + 2 + Need(d) + 1 + 3;
    }

    /// <summary>Instructions of 0B9F:080C (the transition) without its waits, per line <paramref name="line"/> up to its first wait.</summary>
    // [ORIGINAL] 0B9F:080C instruction count: 6 with the call of 21FD:0590, 2 after its waits (xor si, jmp); per line 23 with the calls of 0A96:001B and 0A69:000B
    // (twice), from line 49 6 for the seventh test and on it 7 with the call of 21FD:03EB and 2; 2 for the card test, on card 1
    // 5 with the call of 21FD:0185(1) and 2; 2 with the call of 0A96:06A8 and the increment; 101 loop tests of 2; 5 with the calls
    // of 21FD:04DA and 21FD:051F, 4 for the return after the flip's waits
    public const long TransitionEntry = 6, TransitionShown = 2, TransitionExit = 5, TransitionReturn = 4;

    /// <summary>Instructions of a line of 0B9F:080C up to the palette step (or the card test), with the loop test before it.</summary>
    public static long TransitionLine(short line) => 2 + 23 + (line >= 0x31 ? 6 + (line % 7 == 0 ? 7 : 0) : 0);
}
