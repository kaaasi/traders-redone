using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Rules;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;
using T = Traders.Core.Ai.TradeAiLayout;

namespace Traders.Core.Ai;

/// <summary>
/// Trade AI of the computer players, module 141D (docs/routines/141D_0008_handelski.md). The trade 0B9F/0C29 calls seven
/// entries; each works on the data segment like the original, including the global loop variables DS:37AA (player) and
/// DS:45D0 (ware), and sets the joystick action DS:3308[p] the trade then reads (2 = up, 3 = down, -1 = none). Addresses
/// are computed in 16 bits as in the original, so out-of-range indices (shop 10 as buyer or seller) read the same bytes.
/// Only <see cref="ChooseSide"/> (random(3) twice) and <see cref="Act"/> (random(400) once) draw.
/// </summary>
public static class TradeAi
{
    /// <summary>
    /// 141D:0008 – budgets of all four players for the current ware: 0029 and 008C for DS:37AA = 0..3. Leaves DS:37AA = 4 and
    /// DS:45D0 = 4. Called by 0B9F:0002 at the start of every ware.
    /// </summary>
    // [ORIGINAL] 141D:0008
    // [ORIGINAL] 141D:0008 instruction count: 4 to the loop, 2 per loop test, per player 1 with the call of 0029, 1 with the call of
    // 008C and 1; 2 for the return
    public static void Budgets(Dgroup d) => Budgets(d, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="c"/> (#429).</summary>
    public static void Budgets(Dgroup d, LogicCost? c)
    {
        c?.Charge(4 + 2 + 2);
        for (SetPlayer(d, 0); Player(d) < 4; SetPlayer(d, Player(d) + 1))
        {
            c?.Charge(2 + 1 + 1 + 1);
            Budget(d, c);
            WareBudgets(d, c);
        }
    }

    /// <summary>
    /// 141D:0397 – side choice of computer player DS:37AA in 0B9F:00FE: DS:3308[p] = 2 (become seller), 3 (become buyer) or
    /// -1 (nothing). In one branch (countdown &gt; 4, both random(3) not 0) the original leaves its local variable unset and
    /// stores the stack word it finds, so that a chance leftover 2 or 3 makes the computer seller or buyer; the port corrects
    /// this fault: the computer does nothing there. Both draws and the instruction count are the original's (finding, section
    /// "Uninitialisierte lokale Variable").
    /// </summary>
    // [ORIGINAL] 141D:0397
    // [ORIGINAL] 141D:0397 instruction count: 7 to the countdown test, unequal 2; 6 for the fourth test, not a fourth 2; 2 for
    // the test above 4; above: twice 3 with the call of random(3), 3 and 1 on 0, then 1; else 6, 2 (surplus ≥ 10) or 1, 2 for
    // the ware test; ware 3: 5, 2 (+1 at 8 fields) when 4BBE is 1, 3 (+1 for the target player), 5, 1 at rank ≤ 1, else 6 and 1
    // when 2C74 is 0; 8 for the return
    // [APPROX] 141D:0397 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#537): with the countdown above 4 and both
    // random(3) not 0 the action is −1; the original stores a leftover stack word. Compared with the original corrected in
    // this one place (tests: CorrectedOriginal).
    public static void ChooseSide(Dgroup d, OriginalRandom random, LogicCost? c = null)
    {
        int p = Player(d);
        short v = -1;
        c?.Charge(7 + 8);
        if (d.S16(T.CountdownB) != d.S16(T.CountdownA) || Int16Math.Mod(d.S16(T.Countdown), 4) != 0)
        {
            c?.Charge((d.S16(T.CountdownB) != d.S16(T.CountdownA) ? 0 : 6) + 2);
        }
        else if (d.S16(T.Countdown) > 4)
        {
            c?.Charge(6 + 2 + 3);
            if (c is not null) c.Charge(OriginalRandom.Cost(random.Seed, 3));
            short r = random.Next(3);
            c?.Charge(3 + (r == 0 ? 1 : 0) + 3);
            if (r == 0) v = 3;
            if (c is not null) c.Charge(OriginalRandom.Cost(random.Seed, 3));
            r = random.Next(3);
            c?.Charge(3 + (r == 0 ? 1 : 0) + 1);
            if (r == 0) v = 2;
        }
        else
        {
            v = d.S16(W(T.Surplus, 2 * p)) >= 10 ? (short)2 : (short)3;
            c?.Charge(6 + 2 + 6 + (v == 2 ? 2 : 1) + 2);
            if (d.S16(L.LoopWare) == 3)
            {
                c?.Charge(5 + 3 + 5);
                if (d.U8(B(T.NoFieldFound, p)) == 1)
                {
                    c?.Charge(2 + (d.S8(L.FieldTotal) >= 8 ? 1 : 0));
                    if (d.S8(L.FieldTotal) >= 8) v = 3;
                }
                if (d.S8(L.ActivePlayer) == d.S8(T.TargetPlayer))
                {
                    c?.Charge(1);
                    v = 3;
                }
                if (d.U8(B(L.Rank, p)) <= 1) c?.Charge(1);
                else c?.Charge(6 + (d.S16(W(T.Ware3Rank, 2 * p)) == 0 ? 1 : 0));
                if (d.U8(B(L.Rank, p)) <= 1 || d.S16(W(T.Ware3Rank, 2 * p)) == 0) v = 3;
            }
        }
        d.Set(B(ControlReader.Action, p), unchecked((byte)v));
    }

    /// <summary>
    /// 141D:021A – need, reserve and surplus of player DS:37AA for ware DS:45D0. Computers take the planned need and price
    /// limit of 11A3:104B; humans are estimated (ware 3: average ware-3 stock, otherwise fields of the next kind times
    /// DS:2F26) with reserve 30. Called by 0C29:0086, 008C and 0464.
    /// </summary>
    // [ORIGINAL] 141D:021A
    // [ORIGINAL] 141D:021A instruction count: 9 to the computer test; computer 47; human 2 for the ware test, ware 3 11, otherwise
    // 21 (+1 when the next kind wraps to 0), then 21; 20 for the surplus, 6 for the need test and 5 when it is negative, 6 for
    // the surplus test, 6 (negative) or 5, 4 for the return
    public static void Demand(Dgroup d, LogicCost? c = null)
    {
        int p = Player(d);
        short w = d.S16(L.LoopWare);
        int row = Int16Math.S((p << 3) + (w << 1));
        c?.Charge(9 + 20 + 6 + 6 + 4);
        if (d.U8(B(L.IsComputer, p)) == 1) c?.Charge(47);
        else c?.Charge(2 + (w == 3 ? 11 : 21 + (Int16Math.S(w + 1) == 3 ? 1 : 0)) + 21);
        if (d.U8(B(L.IsComputer, p)) == 1)
        {
            d.Set(W(T.Need, 2 * p), Int16Math.S(d.S16(W(T.WareNeed, row)) - d.S16(W(L.Stock, row))));
            d.Set(W(T.Reserve, 2 * p), d.S16(W(T.PriceLimit, row)));
        }
        else
        {
            short estimate;
            if (w == 3)
            {
                short sum = Int16Math.S(d.S16(L.Stock + 6) + d.S16(L.Stock + 14) + d.S16(L.Stock + 22) + d.S16(L.Stock + 30));
                estimate = Int16Math.Div(sum, 4);
            }
            else
            {
                int next = Int16Math.S(w + 1);
                if (next == 3) next = 0;
                estimate = Int16Math.S(d.S8(B(L.FieldsByKind, (p << 2) + next)) * d.S8(L.LimitLow));
            }
            d.Set(W(T.Need, 2 * p), Int16Math.S(estimate - d.S16(W(L.Stock, row))));
            d.Set(W(T.Reserve, 2 * p), (short)30);
        }
        // [APPROX] 141D:021A – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original adds in 16 bits; the
        // high reserve of a very rich computer wrapped, and it offered goods it does not have.
        d.Set(W(T.Surplus, 2 * p), MoneyMath.Word(-(d.S16(W(T.Need, 2 * p)) + d.S16(W(T.Reserve, 2 * p)))));
        c?.Charge((d.S16(W(T.Need, 2 * p)) < 0 ? 5 : 0) + (d.S16(W(T.Surplus, 2 * p)) < 0 ? 6 : 5));
        if (d.S16(W(T.Need, 2 * p)) < 0) d.Set(W(T.Need, 2 * p), (short)0);
        if (d.S16(W(T.Surplus, 2 * p)) < 0) d.Set(W(T.Surplus, 2 * p), (short)0);
        else d.Set(W(T.Reserve, 2 * p), (short)0);
    }

    /// <summary>
    /// 141D:0464 – bid plan of all buyers for ware DS:45D0 at the start of the trade (0C29:0046): Demand for every player,
    /// bid levels (04A5) and units per level (05A3) for every buyer, then the highest bid (0E09), the sorted bids (0806)
    /// and the sellers' surplus (0F01). Leaves DS:37AA = 4.
    /// </summary>
    // [ORIGINAL] 141D:0464
    // [ORIGINAL] 141D:0464 instruction count: 4 to the loop, 2 per loop test, per player 2 with the call of 021A, 5 for the side,
    // a buyer 1 with the call of 04A5 and 1 with the call of 05A3, 1; 1 with the call of 0E09, 1 with the call of 0806, 1 with
    // the call of 0F01, 2 for the return
    public static void PlanBids(Dgroup d) => PlanBids(d, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="c"/> (#429).</summary>
    public static void PlanBids(Dgroup d, LogicCost? c)
    {
        c?.Charge(4 + 2 + 1 + 1 + 1 + 2);
        for (SetPlayer(d, 0); Player(d) < 4; SetPlayer(d, Player(d) + 1))
        {
            c?.Charge(2 + 2 + 5 + 1);
            Demand(d, c);
            if (d.U8(B(T.Side, Player(d))) != 0) continue;
            c?.Charge(1 + 1);
            BidLevels(d, c);
            BidUnits(d, c);
        }
        c?.Charge(HighestBidCost(d));
        UpdateHighestBid(d);
        SortBids(d, c);
        c?.Charge(SellerSurplusCost(d));
        UpdateSellerSurplus(d);
    }

    /// <summary>
    /// 141D:09F3 – action of computer player DS:37AA during the trade (0C29:01B7, once per frame): buyers 0A1D, sellers
    /// 0BFD (at most one random(400)); other sides do nothing.
    /// </summary>
    // [ORIGINAL] 141D:09F3
    // [ORIGINAL] 141D:09F3 instruction count: 9 to the side test; buyer 2 with the call of 0A1D, seller 2 + 2 with 0BFD, other
    // 2 + 1; 2 for the return
    public static void Act(Dgroup d, OriginalRandom random, LogicCost? c = null)
    {
        byte side = d.U8(B(T.Side, Player(d)));
        c?.Charge(9 + (side == 0 ? 2 : side == 1 ? 4 : 3) + 2);
        switch (side)
        {
            case 0:
                c?.Charge(BuyerActionCost(d));
                BuyerAction(d);
                break;
            case 1: SellerAction(d, random, c); break;
        }
    }

    /// <summary>
    /// Instructions of a signed dword comparison of the original: high words first with a jump taken on
    /// <paramref name="first"/> (2 instructions with the compare), else the opposite jump (1), equal high words compare the low
    /// words (2).
    /// </summary>
    private static long CompareCost(int a, int b, bool firstOnGreater)
    {
        short ha = (short)(a >> 16), hb = (short)(b >> 16);
        if (firstOnGreater ? ha > hb : ha < hb) return 0;
        return ha != hb ? 1 : 3;
    }

    /// <summary>Instructions of 141D:0A1D for the data segment at its entry.</summary>
    // [ORIGINAL] 141D:0A1D instruction count: 29 to the position's sign, 16 either way; 7 to the test against DS:3D1C; below:
    // 16, 3 (more surplus per seller than the need) or 2, 1; else 17, 3 (more than need + 50); else 2, 2 (flag ≠ 1), else 4
    // with the compare of the bid against DS:2DC8 and 5 (higher) or 2; 2 + 1 below the bid, 2 + 1 below the market price, 6,
    // 5 either way; 13 with the compare of the ware budget against the cap and 13 when lower; 4 with the compare against the
    // cap and 1 when higher; 4 with the compare against the own price, higher 5, else 4 with the compare and 4 when lower; 5
    // for the return
    public static long BuyerActionCost(Dgroup d)
    {
        int p = Player(d);
        short market = d.S16(T.MarketPrice);
        short di = Int16Math.S(Int16Math.Div(d.S16(T.Spread), 2) + market);
        short bid = d.S16(W(T.CurrentBid, p << 2));
        short position = d.S16(W(T.Position, p << 1));
        int own = position >= 0
            ? Int16Math.S(market + Int16Math.Div(position, 2))
            : Int16Math.S(market + Int16Math.Div(Int16Math.S(position - 1), 2));
        long n = 29 + 16 + 7;
        short si;
        if (position < d.S16(T.Spread))
        {
            short perSeller = Int16Math.Div(d.S16(T.SellerSurplus), Int16Math.S(d.S8(T.Sellers) + 1));
            bool more = perSeller > d.S16(W(T.Need, p << 1));
            n += 16 + (more ? 3 : 2) + 1;
            si = more ? Int16Math.S(di - 2) : di;
        }
        else
        {
            short perSeller = Int16Math.Div(d.S16(T.SellerSurplus), d.S8(T.Sellers));
            n += 17;
            if (perSeller > Int16Math.S(d.S16(W(T.Need, p << 1)) + 50))
            {
                n += 3;
                si = Int16Math.S(di - 2);
            }
            else
            {
                n += 2;
                if (d.U8(T.BuyerFlag) != 1) n += 2;
                else
                {
                    long k = 4 + CompareCost(di, d.S32(T.HighestBid), false);
                    bool higher = di > d.S32(T.HighestBid);
                    n += k + (higher ? 5 : 2);
                }
                si = d.U8(T.BuyerFlag) == 1 && di > d.S32(T.HighestBid) ? Int16Math.S(di - 1) : di;
            }
        }
        n += 2 + (si < bid ? 1 : 0);
        if (si < bid) si = bid;
        n += 2 + (si < market ? 1 : 0);
        if (si < market) si = market;
        n += 6 + 5;
        int cap = d.S16(W(T.CurrentLevel, p << 1)) == 3 ? bid : Int16Math.S(bid + 60);
        int wareBudget = d.S32(W(T.WareBudget, (p << 4) + (d.S16(L.LoopWare) << 2)));
        n += 13 + CompareCost(wareBudget, cap, true) + (wareBudget < cap ? 13 : 0);
        if (wareBudget < cap) cap = wareBudget;
        n += 4 + CompareCost(si, cap, false) + (si > cap ? 1 : 0);
        if (si > cap) si = Int16Math.S(cap);
        n += 4 + CompareCost(si, own, false);
        if (si > own) n += 5;
        else n += 4 + CompareCost(si, own, true) + (si < own ? 4 : 0);
        return n + 5;
    }

    /// <summary>
    /// 141D:0CCA – bookkeeping after buyer DS:4106 took ten units at <paramref name="price"/> (0C29:03B2): need and units of
    /// the current level drop by 10, the ware budget by the price; an exhausted level moves to the next one with units and
    /// then the highest bid is recomputed. Nothing for a human buyer.
    /// </summary>
    // [ORIGINAL] 141D:0CCA
    // [ORIGINAL] 141D:0CCA instruction count: 6 to the computer test, a human 1; 9, 3 below 0, 40, units left 1; per level step
    // 10, past the last 15, else 9 and 15 (units) or 1; 1 with the call of 0E09; 3 for the return
    public static void Bought(Dgroup d, short price, LogicCost? c = null)
    {
        int b = d.S16(T.Buyer);
        c?.Charge(6 + 3);
        if (d.U8(B(L.IsComputer, b)) == 0)
        {
            c?.Charge(1);
            return;
        }
        short need = Int16Math.S(d.S16(W(T.Need, b << 1)) - 10);
        d.Set(W(T.Need, b << 1), need);
        c?.Charge(9 + (need < 0 ? 3 : 0) + 40);
        if (need < 0) d.Set(W(T.Need, b << 1), (short)0);
        int si = d.S16(W(T.CurrentLevel, b << 1));
        int units = W(T.BidUnits, (b << 3) + (si << 1));
        d.Set(units, Int16Math.S(d.S16(units) - 10));
        int budget = W(T.WareBudget, (b << 4) + (d.S16(L.LoopWare) << 2));
        d.Set(budget, Int16Math.L((long)d.S32(budget) - price));
        if (d.S16(W(T.BidUnits, (b << 3) + (si << 1))) > 0)
        {
            c?.Charge(1);
            return;
        }
        while (true)
        {
            si = Int16Math.S(si + 1);
            short level = Int16Math.S(d.S16(W(T.CurrentLevel, b << 1)) + 1);
            d.Set(W(T.CurrentLevel, b << 1), level);
            c?.Charge(10);
            if (level > 3)
            {
                c?.Charge(15);
                d.Set(W(T.CurrentBid, b << 2), 0);
                d.Set(W(T.WareBudget, (b << 4) + (d.S16(L.LoopWare) << 2)), 0);
                break;
            }
            c?.Charge(9);
            if (d.S16(W(T.BidUnits, (b << 3) + (si << 1))) > 0)
            {
                c?.Charge(15);
                d.Set(W(T.CurrentBid, b << 2), d.S32(W(T.BidLevel, (b << 4) + (si << 2))));
                break;
            }
            c?.Charge(1);
        }
        c?.Charge(1 + HighestBidCost(d));
        UpdateHighestBid(d);
    }

    /// <summary>
    /// 141D:0E67 – bookkeeping after seller DS:44F2 sold ten units (0C29:03B2): surplus drops by 10, seller surplus is
    /// recomputed, the units of the current sorted bid drop by 10 and the index moves to the next entry with units (0ED7).
    /// </summary>
    // [ORIGINAL] 141D:0E67
    // [ORIGINAL] 141D:0E67 instruction count: 11, 3 below 0, 1 with the call of 0F01, 2 for the index test, above 15 1; else
    // 8, per index test 4, no units 2 and 1 for the increment; 1 with the call of 0ED7; 2 for the return
    public static void Sold(Dgroup d, LogicCost? c = null)
    {
        int s = d.S16(T.Seller);
        short surplus = Int16Math.S(d.S16(W(T.Surplus, s << 1)) - 10);
        d.Set(W(T.Surplus, s << 1), surplus);
        c?.Charge(11 + (surplus < 0 ? 3 : 0) + 1 + 2 + 2);
        if (surplus < 0) d.Set(W(T.Surplus, s << 1), (short)0);
        if (c is not null) c.Charge(SellerSurplusCost(d));
        UpdateSellerSurplus(d);
        if (d.S16(T.SortedIndex) > 15)
        {
            c?.Charge(1);
            return;
        }
        int units = W(T.SortedUnits, d.S16(T.SortedIndex) << 1);
        d.Set(units, Int16Math.S(d.S16(units) - 10));
        c?.Charge(8);
        while (true)
        {
            c?.Charge(4);
            if (d.S16(W(T.SortedUnits, d.S16(T.SortedIndex) << 1)) > 0) break;
            c?.Charge(2);
            if (d.S16(T.SortedIndex) > 15) break;
            c?.Charge(1);
            d.Set(T.SortedIndex, Int16Math.S(d.S16(T.SortedIndex) + 1));
        }
        c?.Charge(1 + AskFloorCost(d, 0));
        UpdateAskFloor(d);
    }

    /// <summary>Instructions of 141D:0E09 for the data segment at its entry.</summary>
    // [ORIGINAL] 141D:0E09 instruction count: 7, five loop tests of 2; per player 2, a buyer 2, a human 1, a computer 7 with the
    // compare against the running maximum and 7 when higher; the increment 1; 3 for the return
    private static long HighestBidCost(Dgroup d)
    {
        long n = 7 + 5 * 2 + 3;
        int highest = 0;
        for (int i = 0; i <= 3; i++)
        {
            n += 2 + 1;
            if (d.U8(T.Side + i) != 0) continue;
            n += 2;
            if (d.U8(L.IsComputer + i) == 0)
            {
                n += 1;
                continue;
            }
            int bid = d.S32(T.CurrentBid + 4 * i);
            n += 7 + CompareCost(bid, highest, false);
            if (bid > highest) (n, highest) = (n + 7, bid);
        }
        return n;
    }

    /// <summary>Instructions of 141D:0F01.</summary>
    // [ORIGINAL] 141D:0F01 instruction count: 6, five loop tests of 2; per player 2, a seller 4, the increment 1; 3 for the return
    private static long SellerSurplusCost(Dgroup d)
    {
        long n = 6 + 5 * 2 + 3;
        for (int i = 0; i <= 3; i++) n += 3 + (d.U8(T.Side + i) == 1 ? 4 : 0);
        return n;
    }

    // ------------------------------------------------------------------ internal routines

    /// <summary>141D:0029 – DS:2D3E[p] = cash / (150 - (10000 - cash) / 83), long divisions; 0 for the divisor 0.</summary>
    // [ORIGINAL] 141D:0029
    // [APPROX] 141D:0029 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#537): a cash of −2532 … −2450 gives the divisor 0 and the
    // original ends in the divide error. Here the budget is 0: a player in debt has nothing to bid with (008C makes no ware
    // budget above 0 of a negative cash).
    // [ORIGINAL] 141D:0029 instruction count: 19 with the call of LDIV 0000:4F89, 15 with the second, 12 for the return
    private static void Budget(Dgroup d, LogicCost? c)
    {
        int p = Player(d);
        int cash = d.S32(W(L.Cash, p << 2));
        int dividend = Int16Math.L(10000L - cash);
        // [APPROX] 141D:0029 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original keeps the low word of
        // the divisor, which wraps from about 2.7 million on and gave a rich computer a negative budget.
        int divisor = 150 - (int)((10_000L - cash) / 83);
        if (c is not null) c.Charge(19 + LongMath.DivCost(dividend, 83) + 15 + (divisor == 0 ? 0 : LongMath.DivCost(cash, divisor)) + 12);
        d.Set(W(T.Budget, p << 2), divisor == 0 ? 0 : LongMath.Div(cash, divisor));
    }

    /// <summary>
    /// 141D:008C – cash share per ware of player DS:37AA: weight[w] = budget * (need / 10) + (reserve / 30) * price[w]
    /// (Demand for every ware, DS:45D0 = 0..3), then DS:2D88[p][w] = cash * (100 * weight[w] / sum) / 100, or 0 when the
    /// weights add up to 0. Leaves DS:45D0 = 4.
    /// </summary>
    // [ORIGINAL] 141D:008C
    // [ORIGINAL] 141D:008C instruction count: 7 to the first loop, 2 per loop test (+ 1 for the jump back), per ware 1 with the
    // call of 021A, 21 with the call of LXMUL 0000:4F4E, 36 after it; 2 to the second loop, per ware 3 for the sum, 12 for a zero
    // sum, else 12 with the call of LXMUL, 3 with the call of LDIV 0000:4F89, 27 with the second LXMUL, 3 with the second LDIV,
    // 13; 1 for the next ware; 3 for the return
    private static void WareBudgets(Dgroup d, LogicCost? c)
    {
        int p = Player(d);
        var weight = new int[4];
        int sum = 0;
        c?.Charge(7 + 2 + 2 + 2 + 3);
        for (d.Set(L.LoopWare, (short)0); d.S16(L.LoopWare) <= 3; d.Set(L.LoopWare, Int16Math.S(d.S16(L.LoopWare) + 1)))
        {
            c?.Charge(2 + 1 + 1 + 21 + 36);
            Demand(d, c);
            int w = d.S16(L.LoopWare);
            short tenth = Int16Math.Div(d.S16(W(T.Need, p << 1)), 10);
            if (c is not null) c.Charge(LongMath.MulCost(d.S32(W(T.Budget, p << 2)), tenth));
            int value = LongMath.Mul(d.S32(W(T.Budget, p << 2)), tenth);
            // [APPROX] 141D:008C – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original sign-extends the
            // low word of reserve / 30 · price and keeps 32 bits of cash · percent; both wrap for a computer with millions.
            int extra = Int16Math.Div(d.S16(W(T.Reserve, p << 1)), 30) * d.S16(W(L.WarePrice, w << 1));
            weight[w] = Int16Math.L((long)value + extra);
            sum = Int16Math.L((long)sum + weight[w]);
        }
        for (d.Set(L.LoopWare, (short)0); d.S16(L.LoopWare) <= 3; d.Set(L.LoopWare, Int16Math.S(d.S16(L.LoopWare) + 1)))
        {
            c?.Charge(2 + 1 + 3 + 1);
            int w = d.S16(L.LoopWare);
            int target = W(T.WareBudget, (p << 4) + (w << 2));
            if (sum == 0)
            {
                c?.Charge(12);
                d.Set(target, 0);
                continue;
            }
            int product = LongMath.Mul(100, weight[w]);
            short percent = Int16Math.S(LongMath.Div(product, sum));
            int share = LongMath.Mul(d.S32(W(L.Cash, p << 2)), percent); // for the instruction count
            if (c is not null)
                c.Charge(12 + LongMath.MulCost(100, weight[w]) + 3 + LongMath.DivCost(product, sum) + 27
                    + LongMath.MulCost(d.S32(W(L.Cash, p << 2)), percent) + 3 + LongMath.DivCost(share, 100) + 13);
            d.Set(target, MoneyMath.MulDiv(d.S32(W(L.Cash, p << 2)), percent, 100));
        }
    }

    /// <summary>
    /// 141D:04A5 – bid levels of buyer DS:37AA: base = low word of DS:2D3E[p], step = clamp(base / 10, 2, 20); levels
    /// base + step, base, base - step (16-bit) and the ware price; the first three at least the ware price.
    /// </summary>
    // [ORIGINAL] 141D:04A5
    // [ORIGINAL] 141D:04A5 instruction count: 20 for the lower step bound (+ 1), 2 for the upper (+ 1), 50 to the loop, 2 per loop
    // test, per level 16 with the compare against the price and its rest, 16 to raise it, 1; 5 for the return
    private static void BidLevels(Dgroup d, LogicCost? c)
    {
        int p = Player(d);
        short basis = d.S16(W(T.Budget, p << 2));
        short step = Int16Math.Div(basis, 10);
        c?.Charge(20 + 2 + 50 + 4 * 2 + 5);
        if (step < 2)
        {
            c?.Charge(1);
            step = 2;
        }
        if (step > 20)
        {
            c?.Charge(1);
            step = 20;
        }
        short price = d.S16(W(L.WarePrice, d.S16(L.LoopWare) << 1));
        d.Set(Level(p, 0), (int)Int16Math.S(basis + step));
        d.Set(Level(p, 1), (int)basis);
        d.Set(Level(p, 2), (int)Int16Math.S(basis - step));
        d.Set(Level(p, 3), (int)price);
        for (int i = 0; i <= 2; i++)
        {
            int level = d.S32(Level(p, i));
            short wp = d.S16(W(L.WarePrice, d.S16(L.LoopWare) << 1));
            c?.Charge(16 + CompareCost(level, wp, true) + 1);
            if (level < wp)
            {
                c?.Charge(16);
                d.Set(Level(p, i), (int)d.S16(W(L.WarePrice, d.S16(L.LoopWare) << 1)));
            }
        }
    }

    /// <summary>
    /// 141D:05A3 – units per bid level of buyer DS:37AA from its ware budget: rounds over the first three levels add ten
    /// units to every level that is still cheaper than the remaining budget, until the need is covered or no level is
    /// affordable; the rest of the need goes to the reserve, which buys at the ware price while affordable. Sets the
    /// current level (first with units, 4 = none) and its bid; with no units the ware budget is cleared.
    /// </summary>
    // [ORIGINAL] 141D:05A3
    // [ORIGINAL] 141D:05A3 instruction count: 20 to the first loop (2 per test, 11 per unit count), 14 to the second (2 per test,
    // 6 per flag), 1; per test of the flags 2 + 1 for a flag not set, 2 each set; per round 2 for the need (+ 1 to leave), 2,
    // per level 2 + 1 for its test, 13 with the compare against the budget and its rest, 6 when not affordable, else 39, 1;
    // 2 after the levels; 2 for the rest of the need (+ 2), 1; per test of the reserve level 9 with the compare and its rest,
    // per pass 2 for the reserve (+ 1 to leave), 29; 2 to the search, 2 per test, 11 per level (+ 1); 7 for the level 4, 19 or
    // 20; 5 for the return
    private static void BidUnits(Dgroup d, LogicCost? c)
    {
        int p = Player(d);
        int budget = d.S32(W(T.WareBudget, (p << 4) + (d.S16(L.LoopWare) << 2)));
        c?.Charge(20 + 5 * 2 + 4 * 11 + 14 + 4 * 2 + 3 * 6 + 1 + 5 + 2 + 1 + 2 + 7);
        for (int i = 0; i <= 3; i++) d.Set(Units(p, i), (short)0);
        short need = d.S16(W(T.Need, p << 1));
        short reserve = d.S16(W(T.Reserve, p << 1));
        var full = new bool[3];
        while (true)
        {
            c?.Charge(full[0] ? (full[1] ? (full[2] ? 6 : 6 + 1) : 4 + 1) : 2 + 1);
            if (full[0] && full[1] && full[2]) break;
            c?.Charge(2);
            if (need <= 0)
            {
                c?.Charge(1);
                break;
            }
            c?.Charge(2 + 2);
            for (int i = 0; i <= 2; i++)
            {
                int level = d.S32(Level(p, i));
                c?.Charge(2 + 1 + 13 + CompareCost(level, budget, false) + 1);
                if (level >= budget)
                {
                    c?.Charge(6);
                    full[i] = true;
                    continue;
                }
                c?.Charge(39);
                d.Set(Units(p, i), Int16Math.S(d.S16(Units(p, i)) + 10));
                need = Int16Math.S(need - 10);
                budget = Int16Math.L((long)budget - d.S32(Level(p, i)));
            }
        }
        if (need > 0)
        {
            c?.Charge(2);
            reserve = (short)Math.Min(reserve + need, WeekPlanning.MostUnits); // the original wraps (#541, see Demand)
        }
        while (true)
        {
            int level = d.S32(Level(p, 3));
            c?.Charge(9 + CompareCost(level, budget, false));
            if (level > budget) break;
            c?.Charge(2);
            if (reserve <= 0)
            {
                c?.Charge(1);
                break;
            }
            c?.Charge(29);
            d.Set(Units(p, 3), Int16Math.S(d.S16(Units(p, 3)) + 10));
            reserve = Int16Math.S(reserve - 10);
            budget = Int16Math.L((long)budget - d.S32(Level(p, 3)));
        }
        int first = 0;
        while (first <= 3)
        {
            c?.Charge(2 + 11 + 1);
            if (d.S16(Units(p, first)) > 0) break;
            first++;
        }
        if (first == 4) c?.Charge(2);
        d.Set(W(T.CurrentLevel, p << 1), (short)first);
        if (first == 4)
        {
            c?.Charge(19);
            d.Set(W(T.CurrentBid, p << 2), 0);
            d.Set(W(T.WareBudget, (p << 4) + (d.S16(L.LoopWare) << 2)), 0);
        }
        else
        {
            c?.Charge(20);
            d.Set(W(T.CurrentBid, p << 2), d.S32(Level(p, first)));
        }
    }

    /// <summary>
    /// 141D:0806 – ranks the 16 bid levels of all players (count of levels lower than or tied with a later one) and writes
    /// them in rank order to DS:2CBE / DS:2D1E (buyers only, sellers' entries 0; a later level with the same rank
    /// overwrites); DS:2D74 = first entry with units, then 0ED7.
    /// </summary>
    // [ORIGINAL] 141D:0806
    // [ORIGINAL] 141D:0806 instruction count: 7 to the clearing loop, 2 per test, 11 per entry; 2 to the ranking, per level 2 + 1
    // for its test, 4, per later level 2 + 1, 38 with the first compare and its rest (+ 5), 38 with the second (+ 5), 1; 2 + 1
    // after the later levels; 2 after the levels; 2 to the ordering, per rank 2 + 1, 2, per level 2 + 1, 6 for the rank, 1 when
    // another, else 7 for the side, 42 for a buyer or 9; 1; 2 + 1 after the levels; 2; 2 to the search, per entry 2 + 4 + 1, 2
    // when none has units; 2 with the call of 0ED7, 5 for the return
    private static void SortBids(Dgroup d, LogicCost? c = null)
    {
        var rank = new short[16];
        c?.Charge(7 + 17 * 2 + 16 * 11 + 2 + 2 + 2 + 2 + 2 + 2 + 5);
        for (int i = 0; i <= 15; i++) d.Set(W(T.SortedBid, i << 2), 0);
        for (int i = 0; i <= 15; i++)
        {
            c?.Charge(2 + 1 + 4 + 2 + 1);
            for (int j = i + 1; j <= 15; j++)
            {
                int a = d.S32(Level(i / 4, i % 4)), b = d.S32(Level(j / 4, j % 4));
                c?.Charge(2 + 1 + 38 + CompareCost(a, b, false) + (a > b ? 5 : 0) + 38 + CompareCost(b, a, false) + (b >= a ? 5 : 0) + 1);
                if (a > b) rank[j]++;
                if (b >= a) rank[i]++;
            }
        }
        for (int r = 0; r <= 15; r++)
        {
            c?.Charge(2 + 1 + 2 + 2 + 1);
            for (int j = 0; j <= 15; j++)
            {
                c?.Charge(2 + 1 + 6 + 1);
                if (rank[j] != r)
                {
                    c?.Charge(1);
                    continue;
                }
                c?.Charge(7);
                if (d.U8(B(T.Side, j / 4)) == 0)
                {
                    c?.Charge(42);
                    d.Set(W(T.SortedBid, r << 2), d.S32(Level(j / 4, j % 4)));
                    d.Set(W(T.SortedUnits, r << 1), d.S16(Units(j / 4, j % 4)));
                }
                else
                {
                    c?.Charge(9);
                    d.Set(W(T.SortedBid, r << 2), 0);
                    d.Set(W(T.SortedUnits, r << 1), (short)0);
                }
            }
        }
        short first = 0;
        while (first <= 15)
        {
            c?.Charge(2 + 4 + 1);
            if (d.S16(W(T.SortedUnits, first << 1)) > 0) break;
            first++;
        }
        if (first > 15) c?.Charge(2);
        d.Set(T.SortedIndex, first);
        c?.Charge(AskFloorCost(d, 0));
        UpdateAskFloor(d);
    }

    /// <summary>
    /// 141D:0A1D – buyer move of computer DS:37AA: target = market price + spread / 2, two (or one) steps lower when the
    /// sellers' surplus per seller exceeds the need (or the highest bid rule applies), at least the current bid and the
    /// market price, at most the current bid + 60 (exactly the bid on level 3) and the ware budget; DS:3308[p] = 2 when
    /// the target is above the own position, 3 when below, otherwise -1. Divides by DS:2BB8 + 1 or DS:2BB8 (0 faults).
    /// </summary>
    // [ORIGINAL] 141D:0A1D
    private static void BuyerAction(Dgroup d)
    {
        int p = Player(d);
        short market = d.S16(T.MarketPrice);
        short di = Int16Math.S(Int16Math.Div(d.S16(T.Spread), 2) + market);
        short bid = d.S16(W(T.CurrentBid, p << 2));
        d.Set(B(ControlReader.Action, p), (byte)0xFF);
        short position = d.S16(W(T.Position, p << 1));
        int own = position >= 0
            ? Int16Math.S(market + Int16Math.Div(position, 2))
            : Int16Math.S(market + Int16Math.Div(Int16Math.S(position - 1), 2));
        short si;
        if (position < d.S16(T.Spread))
        {
            short perSeller = Int16Math.Div(d.S16(T.SellerSurplus), Int16Math.S(d.S8(T.Sellers) + 1));
            si = perSeller > d.S16(W(T.Need, p << 1)) ? Int16Math.S(di - 2) : di;
        }
        else
        {
            short perSeller = Int16Math.Div(d.S16(T.SellerSurplus), d.S8(T.Sellers));
            if (perSeller > Int16Math.S(d.S16(W(T.Need, p << 1)) + 50)) si = Int16Math.S(di - 2);
            else if (d.U8(T.BuyerFlag) == 1 && di > d.S32(T.HighestBid)) si = Int16Math.S(di - 1);
            else si = di;
        }
        if (si < bid) si = bid;
        if (si < market) si = market;
        int cap = d.S16(W(T.CurrentLevel, p << 1)) == 3 ? bid : Int16Math.S(bid + 60);
        int wareBudget = d.S32(W(T.WareBudget, (p << 4) + (d.S16(L.LoopWare) << 2)));
        if (wareBudget < cap) cap = wareBudget;
        if (si > cap) si = Int16Math.S(cap);
        if (si > own) d.Set(B(ControlReader.Action, p), (byte)2);
        else if (si < own) d.Set(B(ControlReader.Action, p), (byte)3);
    }

    /// <summary>
    /// 141D:0BFD – seller move of computer DS:37AA: no surplus below 10 or 12 countdown steps since the last forced sale →
    /// 10 (fire); from 3 steps on a seller with surplus 600 or more, or after random(400) = 0, moves to the next sorted bid
    /// (0ED7) and resets DS:2BBA (-1); otherwise 3 above the ask floor, 2 below, -1 on it.
    /// </summary>
    // [ORIGINAL] 141D:0BFD
    // [ORIGINAL] 141D:0BFD instruction count: 26 to the surplus test, below 10 2; 2, since ≥ 12 2; 2, since < 3 none; 6, below 600
    // 3 with the call of random(400) and 3; on a forced step 2 with 0ED7 and 4; else 4 with the compare against DS:2D60 and 2
    // (higher), else 4 with the compare and 2 (lower) or 1; 10 for the return
    private static void SellerAction(Dgroup d, OriginalRandom random, LogicCost? c = null)
    {
        int p = Player(d);
        short di = Int16Math.S(Int16Math.Div(d.S16(W(T.Position, p << 1)), 2) + d.S16(T.MarketPrice));
        short since = Int16Math.S(d.S16(T.LastSale) - d.S16(T.Countdown));
        short surplus = d.S16(W(T.Surplus, p << 1));
        short v;
        c?.Charge(26 + 10);
        bool forced = false;
        if (surplus < 10 || since >= 12)
        {
            c?.Charge(surplus < 10 ? 2 : 2 + 2);
            v = 10;
            d.Set(B(ControlReader.Action, p), unchecked((byte)v));
            return;
        }
        c?.Charge(2 + 2);
        if (since >= 3)
        {
            c?.Charge(6);
            if (surplus >= 600) forced = true;
            else
            {
                c?.Charge(3);
                if (c is not null) c.Charge(OriginalRandom.Cost(random.Seed, 400));
                forced = random.Next(400) == 0;
                c?.Charge(3);
            }
        }
        if (forced)
        {
            c?.Charge(2 + AskFloorCost(d, 1) + 4);
            d.Set(T.SortedIndex, Int16Math.S(d.S16(T.SortedIndex) + 1));
            UpdateAskFloor(d);
            d.Set(T.LastSale, d.S16(T.Countdown));
            v = -1;
        }
        else
        {
            int floor = d.S32(T.AskFloor);
            c?.Charge(4 + CompareCost(di, floor, false));
            if (di > floor)
            {
                c?.Charge(2);
                v = 3;
            }
            else
            {
                c?.Charge(4 + CompareCost(di, floor, true) + (di < floor ? 2 : 1));
                v = di < floor ? (short)2 : (short)-1;
            }
        }
        d.Set(B(ControlReader.Action, p), unchecked((byte)v));
    }

    /// <summary>Instructions of 141D:0ED7 with the index DS:2D74 raised by <paramref name="step"/> first.</summary>
    // [ORIGINAL] 141D:0ED7 instruction count: 4, above 15 3, else 5; 4 for the return
    private static long AskFloorCost(Dgroup d, int step) => 4 + (d.S16(T.SortedIndex) + step > 15 ? 3 : 5) + 4;

    /// <summary>141D:0E09 – DS:2DC8 = highest current bid of a computer buyer (0 if none).</summary>
    // [ORIGINAL] 141D:0E09
    private static void UpdateHighestBid(Dgroup d)
    {
        d.Set(T.HighestBid, 0);
        for (int i = 0; i <= 3; i++)
        {
            if (d.U8(T.Side + i) != 0 || d.U8(L.IsComputer + i) == 0) continue;
            if (d.S32(T.CurrentBid + 4 * i) > d.S32(T.HighestBid)) d.Set(T.HighestBid, d.S32(T.CurrentBid + 4 * i));
        }
    }

    /// <summary>141D:0ED7 – DS:2D60 = sorted bid at DS:2D74, or 1 when the index is past the last entry.</summary>
    // [ORIGINAL] 141D:0ED7
    private static void UpdateAskFloor(Dgroup d)
    {
        short i = d.S16(T.SortedIndex);
        d.Set(T.AskFloor, i > 15 ? 1 : d.S32(W(T.SortedBid, i << 2)));
    }

    /// <summary>141D:0F01 – DS:2D76 = sum of the surplus of all sellers (16-bit).</summary>
    // [ORIGINAL] 141D:0F01
    private static void UpdateSellerSurplus(Dgroup d)
    {
        d.Set(T.SellerSurplus, (short)0);
        for (int i = 0; i <= 3; i++)
            if (d.U8(T.Side + i) == 1)
                d.Set(T.SellerSurplus, Int16Math.S(d.S16(T.SellerSurplus) + d.S16(T.Surplus + 2 * i)));
    }

    // ------------------------------------------------------------------ helpers

    private static int Level(int p, int i) => W(T.BidLevel, (p << 4) + (i << 2));

    private static int Units(int p, int i) => W(T.BidUnits, (p << 3) + (i << 1));

    /// <summary>Address base + index in 16 bits, as the original's [bx+disp] (word/dword access).</summary>
    private static int W(int basis, int index) => Int16Math.U(basis + index);

    private static int B(int basis, int index) => Int16Math.U(basis + index);

    private static int Player(Dgroup d) => d.S8(L.ActivePlayer);

    private static void SetPlayer(Dgroup d, int p) => d.Set(L.ActivePlayer, unchecked((sbyte)p));
}
