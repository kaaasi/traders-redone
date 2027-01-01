using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Rules;

/// <summary>
/// Ware prices around the auction (docs/routines/0B9F_06A0_warenpreise.md). No random numbers despite the plan's
/// assumption; both routines are pure arithmetic.
/// </summary>
public static class WarePrices
{
    public const short Ceiling = 300, Floor = 3;

    /// <summary>Raises the price of every ware to its minimum (lowest cash based, ware 3: week / 2 + 3), at most 300.</summary>
    // [ORIGINAL] 0B9F:06A0
    public static void RaiseToMinimum(Dgroup d)
    {
        int minCash = WeeklyPrices.CashMinimumStart;
        for (sbyte p = 0; p < L.PlayerCount; p++)
        {
            d.Set(L.ActivePlayer, p);
            int cash = d.S32(L.Cash + 4 * p);
            if (cash < minCash) minCash = cash;
        }
        d.Set(L.ActivePlayer, (sbyte)L.PlayerCount);

        int divisor = Divisor(minCash);
        for (short w = 0; w <= 3; w++)
        {
            d.Set(L.LoopWare, w);
            short minimum = w == 3
                ? Int16Math.S(Int16Math.Div(d.S16(L.Week), 2) + 3)
                : Minimum(minCash, divisor);
            int at = L.WarePrice + 2 * w;
            if (d.S16(at) < minimum) d.Set(at, minimum);
            if (d.S16(at) > Ceiling) d.Set(at, Ceiling);
        }
        d.Set(L.LoopWare, (short)4);
    }

    /// <summary>Minimum price of the wares 0..2: lowest cash / divisor (LDIV, low word).</summary>
    // [APPROX] 0B9F:06A0 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#537): a lowest cash of −7457 … −7400 gives the divisor
    // 0 and the original ends in the divide error. Here a player that deep in debt demands no minimum (0): the prices stay as they
    // are, as for every smaller debt.
    private static short Minimum(int minCash, int divisor) => divisor == 0 ? (short)0 : Int16Math.S(LongMath.Div(minCash, divisor));

    /// <summary>Divisor of the minimum prices: 300 − (10000 − lowest cash) / 58.</summary>
    // [APPROX] 0B9F:06A0 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original keeps the low word of
    // the divisor, which wraps from a debt of about 1.9 million on and made any minimum price out of it.
    private static int Divisor(int minCash) => Ceiling - (int)((10_000L - minCash) / 58);

    /// <summary>
    /// New price of the ware in DS:45D0 after its auction: no bid → 7/10 of the start price, bid = start → 9/10,
    /// otherwise start + (bid - start) / 3, clamped to 3..300; ware 3 gets week / 2 + 3 without clamping.
    /// </summary>
    /// <summary>Instructions of 0B9F:06A0 for the data segment at its entry, with LDIV 0000:4F89.</summary>
    // [ORIGINAL] 0B9F:06A0 instruction count: 9, five loop tests of 2; per player 9, cash high word above the minimum's 0, below
    // 1 + 9, equal 1 + 2 and 9 below the minimum's low word; the increment 1; 16 with LDIV(10000 − minimum, 58); five ware tests
    // of 2, per ware 2, ware 3 6, else 7 with LDIV(minimum, divisor), 5, 3 below the minimum, 4, 3 above 300, 1; 5 for the return
    public static long RaiseToMinimumCost(Dgroup d)
    {
        int minCash = WeeklyPrices.CashMinimumStart;
        long n = 9 + 5 * 2 + 16 + 5 * 2 + 5;
        for (int p = 0; p < L.PlayerCount; p++)
        {
            int cash = d.S32(L.Cash + 4 * p);
            short hi = (short)(cash >> 16), mhi = (short)(minCash >> 16);
            n += 9 + 1;
            if (hi > mhi) continue;
            if (hi < mhi) n += 1 + 9;
            else n += 1 + 2 + ((ushort)cash < (ushort)minCash ? 9 : 0);
            if (cash < minCash) minCash = cash;
        }
        n += LongMath.DivCost(unchecked(10_000 - minCash), 58);
        int divisor = Divisor(minCash);
        for (short w = 0; w <= 3; w++)
        {
            short price = d.S16(L.WarePrice + 2 * w), minimum;
            n += 2 + 1;
            if (w == 3)
            {
                n += 6;
                minimum = Int16Math.S(Int16Math.Div(d.S16(L.Week), 2) + 3);
            }
            else
            {
                n += 7 + (divisor == 0 ? 0 : LongMath.DivCost(minCash, divisor)); // no division where the original's faults (#537)
                minimum = Minimum(minCash, divisor);
            }
            n += 5 + 4;
            if (price < minimum) (n, price) = (n + 3, minimum);
            if (price > Ceiling) n += 3;
        }
        return n;
    }

    /// <summary>Instructions of 0B9F:078A for the data segment at its entry.</summary>
    // [ORIGINAL] 0B9F:078A instruction count: 5 to the ware test; ware 3 7; else 2, no bid 8, else 3 + 8 (bid = start) or 3 + 8,
    // 2 + 1 below 3, 2 + 1 above 300; 6 for the return
    public static long AfterAuctionCost(Dgroup d)
    {
        short ware = d.S16(L.LoopWare);
        if (ware == 3) return 5 + 7 + 6;
        short bid = d.S16(L.AuctionBestBid), start = d.S16(L.AuctionStartPrice), price;
        long n = 5 + 2 + (bid == 0 ? 8 : 3 + 8) + 2 + 2 + 6;
        if (bid == 0) price = Int16Math.Div(Int16Math.S(start * 7), 10);
        else if (bid == start) price = Int16Math.Div(Int16Math.S(start * 9), 10);
        else price = Int16Math.S(start + Int16Math.Div(Int16Math.S(bid - start), 3));
        if (price < Floor) (n, price) = (n + 1, Floor);
        if (price > Ceiling) n += 1;
        return n;
    }

    // [ORIGINAL] 0B9F:078A
    public static void AfterAuction(Dgroup d)
    {
        short ware = d.S16(L.LoopWare), price;
        if (ware == 3)
        {
            price = Int16Math.S(Int16Math.Div(d.S16(L.Week), 2) + 3);
        }
        else
        {
            short bid = d.S16(L.AuctionBestBid), start = d.S16(L.AuctionStartPrice);
            if (bid == 0) price = Int16Math.Div(Int16Math.S(start * 7), 10);
            else if (bid == start) price = Int16Math.Div(Int16Math.S(start * 9), 10);
            else price = Int16Math.S(start + Int16Math.Div(Int16Math.S(bid - start), 3));
            if (price < Floor) price = Floor;
            if (price > Ceiling) price = Ceiling;
        }
        d.Set(Int16Math.U(L.WarePrice + Int16Math.S(ware << 1)), price);
    }
}
