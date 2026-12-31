using Traders.Core.Phases;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Rules;

/// <summary>
/// Total wealth of the player in DS:37AA and its parts (docs/routines/0825_0813_vermoegen.md): cash + land + wares +
/// gems + rockets/oil. The original sign-extends only the low word of several products (cwd after imul); the parts that
/// could wrap with high amounts are 32 bit here (#541).
/// </summary>
public static class Wealth
{
    private static int Player(Dgroup d) => d.S8(L.ActivePlayer);

    // [ORIGINAL] 0825:0813
    public static int Total(Dgroup d)
    {
        int p = Player(d);
        int sum = unchecked(Land(d) + d.S32(L.Cash + 4 * p));
        sum = unchecked(sum + Wares(d));
        sum = unchecked(sum + Gems(d));
        return unchecked(sum + Other(d));
    }

    /// <summary>Instructions of 0825:0813 for the player in DS:37AA (computing time, #429).</summary>
    // [ORIGINAL] 0825:0813 instruction count: 44 with the four calls (086F, 088D, 08EB, 096D)
    public static long TotalCost(Dgroup d) => 44 + LandCost + WaresCost + GemsCost(d) + OtherCost(d);

    /// <summary>Instructions of 0825:086F (no branch).</summary>
    // [ORIGINAL] 0825:086F instruction count: 15
    public const long LandCost = 15;

    /// <summary>Instructions of 0825:088D (four wares, no branch).</summary>
    // [ORIGINAL] 0825:088D instruction count: 7 + 4 * 20 + 5 * 2 + 6
    public const long WaresCost = 7 + 4 * 20 + 5 * 2 + 6;

    /// <summary>Instructions of 0825:08EB for the player in DS:37AA.</summary>
    // [ORIGINAL] 0825:08EB instruction count: without gem trading 9, else 4 + 52 + 2 with LXMUL 0000:4F4E three times and LDIV
    // 0000:4F89 twice
    public static long GemsCost(Dgroup d)
    {
        if (d.U8(L.GemTrading) == 0) return 9;
        int p = Player(d), unit = d.S32(L.BaseUnit), factor = d.S32(L.GemPriceFactor);
        int stone = LongMath.Div(LongMath.Mul(unit, factor), 100);
        int credit = d.S16(L.GemCredit + 2 * p);
        return 4 + 52 + 2 + LongMath.MulCost(factor, unit) + LongMath.DivCost(LongMath.Mul(unit, factor), 100)
               + LongMath.MulCost(d.S8(L.Gems + p), stone) + LongMath.MulCost(unit, credit)
               + LongMath.DivCost(LongMath.Mul(unit, credit), 100);
    }

    /// <summary>Instructions of 0825:096D.</summary>
    // [ORIGINAL] 0825:096D instruction count: 25, with oil consumption 1 9 more, 6
    public static long OtherCost(Dgroup d) => 25 + (d.U8(L.OilConsumption) == 1 ? 9 : 0) + 6;

    /// <summary>Land: fields owned * land price (low word; at most 54 * 550 = 29,700, no wrap) / 3.</summary>
    // [ORIGINAL] 0825:086F
    public static int Land(Dgroup d)
    {
        int p = Player(d);
        short product = Int16Math.S(d.U8(L.FieldCount + p) * d.S16(L.LandPrice));
        return Int16Math.Div(product, 3);
    }

    /// <summary>Wares: sum of (stock / 10 * price) per ware, each product cut to 16 bit (at most 99 * 300 = 29,700, no wrap); loop variable DS:45D0 ends at 4.</summary>
    // [ORIGINAL] 0825:088D
    public static int Wares(Dgroup d)
    {
        int p = Player(d), sum = 0;
        for (short w = 0; w <= 3; w++)
        {
            d.Set(L.LoopWare, w);
            short tenth = Int16Math.Div(d.S16(L.Stock + 8 * p + 2 * w), 10);
            sum = unchecked(sum + Int16Math.S(tenth * d.S16(L.WarePrice + 2 * w)));
        }
        d.Set(L.LoopWare, (short)4);
        return sum;
    }

    /// <summary>Gems (only with gem trading on): gems * (base * factor / 100) + credit * base / 100, 32 bit.</summary>
    // [ORIGINAL] 0825:08EB
    public static int Gems(Dgroup d)
    {
        if (d.U8(L.GemTrading) == 0) return 0;
        int p = Player(d), unit = d.S32(L.BaseUnit);
        int stone = LongMath.Div(LongMath.Mul(unit, d.S32(L.GemPriceFactor)), 100);
        int stones = LongMath.Mul(d.S8(L.Gems + p), stone);
        // [APPROX] 0825:08EB – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original keeps 32 bits of
        // unit · credit, which wraps from a cash sum of about 170 million on.
        int credit = MoneyMath.MulDiv(unit, d.S16(L.GemCredit + 2 * p), 100);
        return unchecked(stones + credit);
    }

    /// <summary>
    /// Rockets (bought and rocket fields, kind 3) * rocket price, plus oil * oil price when oil consumption is exactly 1;
    /// both products with 32 bit.
    /// </summary>
    // [ORIGINAL] 0825:096D
    public static int Other(Dgroup d)
    {
        int p = Player(d);
        short rockets = Int16Math.S(d.S16(L.Rockets + 2 * p) + d.S8(L.FieldsByKind + 4 * p + 3));
        // [APPROX] 0825:096D – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original sign-extends the low
        // word of both products (cwd), so a few rockets at a high price counted as a debt.
        int sum = rockets * d.S16(L.RocketPrice);
        if (d.U8(L.OilConsumption) == 1)
            sum = unchecked(sum + d.S16(L.Oil + 2 * p) * d.S16(L.OilPrice));
        return sum;
    }
}

/// <summary>Ranking of the players by wealth (docs/routines/0825_0813_vermoegen.md, section 0825:06CB).</summary>
public static class Ranking
{
    // [ORIGINAL] 0825:06CB
    public static void Apply(Dgroup d) => Apply(d, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0825:06CB instruction count: 6, per player 2 + 19 + 0813, 2 + 2; per player p 2 + 1 + 4, per q above p 2 + 1,
    // 13 to the first compare (high word above: 1, equal: 3), 9 (p not below q) or 4, 16 to the second compare (likewise),
    // 4 when q is not below p, 1; 2 for the last q test and 1; 2 for the last p test and 3 for the return
    public static void Apply(Dgroup d, LogicCost? c)
    {
        c?.Charge(6 + 2 + 2 + 2 + 3);
        // First loop: both ranks start at 3, wealth of every player into DS:2F06 (loop variable DS:37AA).
        for (sbyte p = 0; p < L.PlayerCount; p++)
        {
            d.Set(L.ActivePlayer, p);
            d.Set(L.Rank + p, (byte)3);
            d.Set(L.RankUnique + p, (byte)3);
            if (c is not null) c.Charge(2 + 19 + Wealth.TotalCost(d));
            d.Set(L.CurrentWealth + 4 * p, Wealth.Total(d));
        }
        // Pairs p < q: Rank drops for everyone not below the other (ties lower both); RankUnique drops for exactly one,
        // the lower player number on a tie.
        for (sbyte p = 0; p < L.PlayerCount; p++)
        {
            d.Set(L.ActivePlayer, p);
            c?.Charge(2 + 1 + 4 + 2 + 1);
            for (int q = p + 1; q <= 3; q++)
            {
                int wp = d.S32(L.CurrentWealth + 4 * p), wq = d.S32(L.CurrentWealth + 4 * q);
                if (c is not null)
                {
                    static long Compare(int a, int b) => (short)(a >> 16) < (short)(b >> 16) ? 0 : (short)(a >> 16) > (short)(b >> 16) ? 1 : 3;
                    c.Charge(2 + 1 + 13 + Compare(wp, wq) + (wp >= wq ? 9 : 4) + 16 + Compare(wq, wp) + (wq >= wp ? 4 : 0) + 1);
                }
                if (wp >= wq)
                {
                    Decrement(d, L.Rank + p);
                    Decrement(d, L.RankUnique + p);
                }
                else
                {
                    Decrement(d, L.RankUnique + q);
                }
                if (wq >= wp) Decrement(d, L.Rank + q);
            }
        }
        d.Set(L.ActivePlayer, (sbyte)L.PlayerCount);
    }

    private static void Decrement(Dgroup d, int offset) => d.Set(offset, unchecked((byte)(d.U8(offset) - 1)));
}

/// <summary>Weekly entry of every player's wealth in the 40-week history (docs/routines/0825_0813_vermoegen.md).</summary>
public static class WealthHistoryRecord
{
    // [ORIGINAL] 0825:07C4
    public static void Apply(Dgroup d) => Apply(d, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0825:07C4 instruction count: 5, per reduction of the slot 3 and per test 2; 2 + 2 to the player loop, per player
    // 1 + 0813 + 16 and the loop test 2; 3 for the return
    public static void Apply(Dgroup d, LogicCost? c)
    {
        // Slot = week reduced by 40 while above 39 (a negative week stays negative, 16-bit offsets).
        short slot = d.S16(L.Week);
        c?.Charge(5 + 2 + 2 + 2 + 3);
        while (slot > 39)
        {
            slot = Int16Math.S(slot - 40);
            c?.Charge(3 + 2);
        }
        for (sbyte p = 0; p < L.PlayerCount; p++)
        {
            d.Set(L.ActivePlayer, p);
            if (c is not null) c.Charge(1 + Wealth.TotalCost(d) + 16 + 2);
            int wealth = Wealth.Total(d);
            ushort offset = Int16Math.U(L.WealthHistory + Int16Math.S(p * 0xA0) + Int16Math.S(slot << 2));
            // [APPROX] offsets behind the data segment image (from week -4168, #74 R3R-2) throw instead of writing
            // memory beyond DGROUP as the original does; unreachable in a game because the week counts up from 0.
            d.Set(offset, wealth);
        }
        d.Set(L.ActivePlayer, (sbyte)L.PlayerCount);
    }
}
