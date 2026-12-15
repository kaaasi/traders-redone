using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Shared;
using Traders.Core.Rules;
using Traders.Core.State;
using static Traders.Core.Ai.RobotPurchaseLayout;

namespace Traders.Core.Ai;

/// <summary>
/// The robot purchase AI 16D6 (R10 lane kauf-ki, part 2; finding docs/routines/16D6_000E_roboterkauf_ki.md). Two entries:
/// <see cref="Plan"/> (16D6:000E, called once from the purchase 1C68:00A5 at 1C68:00CB) plans what every computer buys and
/// writes its shopping list; <see cref="Control"/> (16D6:06F6, called every frame of the shop loop 1C68:00FC at 1C68:0127)
/// turns that list into the control bits DS:37C3 of the computers. Both work on the data segment like the original, draw
/// nothing and use the loop variable DS:37AA as the current player. Only 16D6:0067 draws a random number (at most once per
/// computer). Index arithmetic is 16-bit as in the original.
/// </summary>
public static class RobotPurchase
{
    private static short P(Dgroup d) => d.S8(DgroupLayout.ActivePlayer);

    private static int At(int offset) => Int16Math.U(offset);

    /// <summary>Offset of the word [player][item] of a stride-16 table (shl ax,4 + item*2 in 16 bit).</summary>
    private static int Cell(int table, short p, short item) => At(table + Int16Math.S((p << 4) + Int16Math.S(item << 1)));

    private static int Money(Dgroup d) => d.S32(PlanMoney);

    private static void SetMoney(Dgroup d, int value) => d.Set(PlanMoney, value);

    /// <summary>16D6:000E – ranking 0825:06CB, then for every computer player the plan 0067, the list 05DB, ListIndex 0 and TargetItem = ShoppingList[0].</summary>
    // [ORIGINAL] 16D6:000E
    // [ORIGINAL] 16D6:000E instruction count: 3 with the call of 0825:06CB, 2 to the loop, 2 per player test, per player 5 + 1
    // (+ 18 with the calls of 0067 and 05DB for a computer), 2 for the return
    public static void Plan(Dgroup d, OriginalRandom random, LogicCost? c = null)
    {
        c?.Charge(3 + 2 + 2 + 2);
        Ranking.Apply(d, c); // 0825:06CB
        for (sbyte p = 0; p < DgroupLayout.PlayerCount; p = (sbyte)(d.S8(DgroupLayout.ActivePlayer) + 1))
        {
            d.Set(DgroupLayout.ActivePlayer, p);
            c?.Charge(2 + 5 + 1);
            if (d.U8(At(DgroupLayout.IsComputer + p)) != 1) continue;
            c?.Charge(18);
            PlanPlayer(d, random, c);
            BuildList(d, c);
            d.Set(At(ListIndex + p), (byte)0);
            d.Set(At(TargetItem + p), d.U8(At(ShoppingList + Int16Math.S(p * 12))));
        }
        d.Set(DgroupLayout.ActivePlayer, (sbyte)DgroupLayout.PlayerCount);
    }

    /// <summary>
    /// 16D6:0067 – plan of the current player: clears PlanCount, PlanPartLevel and PlanType, copies the robot fields 19..25
    /// into PlanCredit[1..7] and the prices of items 0..7 into PlanPrice, updates the battle level 150F:1B56 and splits the
    /// budget: a reserve (all of it, half from battle level 2 on, nothing if level 4+ and random(Rank + 1) is 0) for 01ED, the
    /// rest for 037C, whose leftover goes to 01ED too.
    /// </summary>
    // [ORIGINAL] 16D6:0067
    // [ORIGINAL] 16D6:0067 instruction count: 6, the counts 9 · 2 + 8 · 10, 2, the levels 4 · 2 + 3 · 7, 50 for the credits, the
    // prices 9 · 2 + 8 · (7 + 1C68:0A28); 10 with the call of 150F:1B56, 5 (+ 9 + LDIV from level 2), 5 (+ 11 + random from level
    // 4, + 2 when it is 0), 16 with the call of 037C, 7 with the call of 01ED, 4 for the return
    public static void PlanPlayer(Dgroup d, OriginalRandom random, LogicCost? c = null)
    {
        short p = P(d);
        if (c is not null)
        {
            long n = 6 + 9 * 2 + 8 * 10 + 2 + 4 * 2 + 3 * 7 + 50 + 9 * 2;
            for (short i = 0; i <= 7; i++) n += 7 + RobotHelpers.ItemPriceCost(d, i);
            c.Charge(n + 10 + Robots.Combat.Helpers.CombatHelpers.BattleLevelCost(d) + 5 + 5 + 16 + 7 + 4);
        }
        for (short i = 0; i <= 7; i++) d.Set(Cell(PlanCount, p, i), (short)0);
        for (int i = 0; i <= 2; i++) d.Set(At(PlanPartLevel + Int16Math.S(p * 3) + i), (byte)0);
        d.Set(At(PlanType + p), (byte)0xFF);
        int p4 = Int16Math.S(p << 2), p2 = Int16Math.S(p << 1);
        d.Set(PlanCredit + 2, d.U16(At(DgroupLayout.Robot376C + p4)));
        d.Set(PlanCredit + 4, d.U16(At(DgroupLayout.Robot376E + p4)));
        d.Set(PlanCredit + 6, d.U16(At(DgroupLayout.Robot2EF8 + p2)));
        d.Set(PlanCredit + 8, (ushort)d.U8(At(DgroupLayout.Robot377C + p)));
        d.Set(PlanCredit + 10, d.U16(At(DgroupLayout.Robot40EC + p2)));
        d.Set(PlanCredit + 12, d.U16(At(DgroupLayout.Robot33DC + p2)));
        d.Set(PlanCredit + 14, d.U16(At(DgroupLayout.Robot3016 + p2)));
        for (short i = 0; i <= 7; i++) d.Set(PlanPrice + 2 * i, RobotHelpers.ItemPrice(d, i));

        int reserve = d.S32(At(RobotBudget + p4));
        RobotHelpers.UpdateBattleLevel(d); // 150F:1B56
        if (d.S8(At(RobotSharedLayout.BattleLevel + p)) > 1)
        {
            c?.Charge(9 + LongMath.DivCost(reserve, 2));
            reserve = LongMath.Div(reserve, 2);
        }
        if (d.S8(At(RobotSharedLayout.BattleLevel + p)) > 3)
        {
            short n = Int16Math.S(d.U8(At(DgroupLayout.Rank + p)) + 1);
            c?.Charge(11 + OriginalRandom.Cost(random.Seed, n));
            if (random.Next(n) == 0)
            {
                c?.Charge(2);
                reserve = 0;
            }
        }
        int rest = unchecked(d.S32(At(RobotBudget + p4)) - reserve);
        reserve = unchecked(reserve + BuyStock(d, rest, c));
        BuyParts(d, reserve, c);
    }

    /// <summary>
    /// Instructions of the price comparison of 16D6:02F7 and 057C from the long compare on (hiLess 0, hiGreater 1, equal 3), and
    /// the routine's result: price ≤ money + credit as the original compares it (high words signed, low words unsigned).
    /// </summary>
    private static (long Instructions, bool Affordable) Compare(short price, int sum)
    {
        short hi = (short)(sum >> 16), priceHi = (short)(price < 0 ? -1 : 0);
        if (priceHi < hi) return (0, true);
        if (priceHi > hi) return (1, false);
        return (3, (ushort)price <= (ushort)sum);
    }

    /// <summary>
    /// 16D6:01ED(money) – parts and stock items 1, 2 and 4: item 1 ×20; for level 0..8 the pair 0 (level − 2, from level 2 on,
    /// only if Rank ≠ 0) with item 1 ×3, the pairs 1 and 2 (levels 0..6), item 2 ×1 and at level 4 item 4 ×1; then item 2 and
    /// item 1 ×10 until 1 runs out, item 3 ×1000 and, for Rank 0, pair 0 at levels 1..6. Leaves its money in PlanMoney.
    /// </summary>
    // [ORIGINAL] 16D6:01ED
    // [ORIGINAL] 16D6:01ED instruction count: 9, the credits 4 · 2 + 3 · 4, 7 with each call of 0499 or 02F7 with its pushes and
    // pops (6 for 02F7(1/2, level), 8 for 02F7(0, level − 2)), 2; per level test 2, per level 2 (+ 5 from level 2), 2, 2 + 1 (inc);
    // the loop 2 + 1 per round; 5 for the rank test, for rank 0 2 + 7 · 2 + 6 · 7; 3 for the return
    public static void BuyParts(Dgroup d, int money, LogicCost? c = null)
    {
        c?.Charge(9 + 4 * 2 + 3 * 4 + 7 + 2 + 10 * 2 + 7 + 5 + 3);
        SetMoney(d, money);
        for (int i = 0; i <= 2; i++) d.Set(PartCredit + 2 * i, (short)0);
        BuyItem(d, 1, 20, c);
        for (short level = 0; level <= 8; level++)
        {
            c?.Charge(2 + 2 + 7 + 2 + 1);
            if (level >= 2)
            {
                c?.Charge(5);
                if (d.U8(At(DgroupLayout.Rank + P(d))) != 0)
                {
                    c?.Charge(8 + 7);
                    BuyPart(d, 0, Int16Math.S(level - 2), c);
                    BuyItem(d, 1, 3, c);
                }
            }
            if (level <= 6)
            {
                c?.Charge(6 + 6);
                BuyPart(d, 1, level, c);
                BuyPart(d, 2, level, c);
            }
            BuyItem(d, 2, 1, c);
            if (level == 4)
            {
                c?.Charge(7);
                BuyItem(d, 4, 1, c);
            }
        }
        do
        {
            c?.Charge(7 + 7 + 2 + 1);
            BuyItem(d, 2, 1, c);
        }
        while (BuyItem(d, 1, 10, c) != 0);
        BuyItem(d, 3, 1000, c);
        if (d.U8(At(DgroupLayout.Rank + P(d))) == 0)
        {
            c?.Charge(2 + 2);
            for (short level = 1; level <= 6; level++)
            {
                c?.Charge(2 + 7);
                BuyPart(d, 0, level, c);
            }
        }
    }

    /// <summary>
    /// 16D6:02F7(slot, level) – buys level <paramref name="level"/> of part pair <paramref name="slot"/> (item slot·7 + level + 12)
    /// if its price is not above PlanMoney + PartCredit[slot]: books the difference to the credit and sets PlanPartLevel.
    /// Returns 1 if bought or the price is not positive, 0 if too expensive.
    /// </summary>
    // [ORIGINAL] 16D6:02F7
    // [ORIGINAL] 16D6:02F7 instruction count: 12 with the call of 1C68:0A28, 4; 2 for a price ≤ 0; else 16, the compare (0, 1 or 3)
    // and 19 when bought, 2 when not; 4 for the return
    public static byte BuyPart(Dgroup d, short slot, short level, LogicCost? c = null)
    {
        short item = Int16Math.S(Int16Math.S(slot * 7) + level + 12);
        c?.Charge(12 + RobotHelpers.ItemPriceCost(d, item) + 4 + 4);
        short price = RobotHelpers.ItemPrice(d, item);
        if (price <= 0)
        {
            c?.Charge(2);
            return 1;
        }
        int credit = At(PartCredit + Int16Math.S(slot << 1));
        var (compare, affordable) = Compare(price, unchecked(Money(d) + d.S16(credit)));
        c?.Charge(16 + compare + (affordable ? 19 : 2));
        if (!affordable) return 0;
        short p = P(d);
        d.Set(At(PlanPartLevel + Int16Math.S(p * 3) + slot), unchecked((byte)level));
        SetMoney(d, unchecked(Money(d) - Int16Math.S(price - d.S16(credit))));
        d.Set(credit, price);
        return 1;
    }

    /// <summary>
    /// 16D6:037C(money) – stock and robot type: item 6 ×27; seven rounds of item 7, 3 ×20, 5 ×16 (stop at the first that runs
    /// out), in rounds 2..5 the type round − 2; if PlanCount[7] is 7, four rounds of up to seven times 3 ×6 and 5 ×8; then
    /// item 6 ×108 and 3 ×6 / 5 ×8 until one runs out. Returns PlanMoney.
    /// </summary>
    // [ORIGINAL] 16D6:037C
    // [ORIGINAL] 16D6:037C instruction count: 9, 7 with each call of 0499 and 2 for its result test (+ 1 to leave or to loop),
    // 2 to the rounds; per round test 2, per round three calls, 2 + 2 (+ 5 with the call of 057C) for rounds 2…5 (2 for rounds 0
    // and 1), 1; 7 for the count test, with 7: 2, per outer test 2, per outer round 2 + inner tests of 2 and 1 (inc), per inner
    // round two calls + 1; 7 for the return
    public static int BuyStock(Dgroup d, int money, LogicCost? c = null)
    {
        c?.Charge(9 + 7 + 2 + 7 + 7 + 7);
        SetMoney(d, money);
        d.Set(TypeCredit, (short)0);
        BuyItem(d, 6, 27, c);
        bool Call(short item, short n)
        {
            c?.Charge(7 + 2);
            if (BuyItem(d, item, n, c) == 1) return true;
            c?.Charge(1);
            return false;
        }
        for (short i = 0; ; i++)
        {
            c?.Charge(2);
            if (i >= 7) break;
            if (!Call(7, 1)) break;
            if (!Call(3, 20)) break;
            if (!Call(5, 16)) break;
            c?.Charge(2 + (i >= 2 ? 2 : 0) + 1);
            if (i >= 2 && i <= 5)
            {
                c?.Charge(5);
                BuyType(d, Int16Math.S(i - 2), c);
            }
        }
        if (d.S16(Cell(PlanCount, P(d), 7)) == 7)
        {
            c?.Charge(2 + 2);
            for (int i = 0; i < 4; i++)
            {
                c?.Charge(2 + 2 + 1);
                for (int j = 0; ; j++)
                {
                    c?.Charge(2);
                    if (j > 6) break;
                    if (!Call(3, 6)) break;
                    if (!Call(5, 8)) break;
                    c?.Charge(1);
                }
            }
        }
        BuyItem(d, 6, 108, c);
        while (Call(3, 6) && Call(5, 8)) c?.Charge(1);
        return Money(d);
    }

    /// <summary>
    /// 16D6:0499(item, n) – adds up to <paramref name="n"/> units of stock item <paramref name="item"/> to PlanCount: no more
    /// than PlanCredit[item] + PlanMoney / PlanPrice[item] (low word) and than RobotItemLimit[item] − PlanCount (unsigned
    /// compare). Units come from PlanCredit first, the rest is paid (16-bit product, sign-extended). Returns 0 if the units
    /// reached that bound, else 1.
    /// </summary>
    // [ORIGINAL] 16D6:0499
    // [ORIGINAL] 16D6:0499 instruction count: 20 with the call of LDIV 0000:4F89, 17 (+ 11 above the limit), 2 (+ 1 to clamp),
    // 5, 5 (from the credit) or 14 (paid), 12, 2 and 5 for the return
    public static byte BuyItem(Dgroup d, short item, short n, LogicCost? c = null)
    {
        int item2 = Int16Math.S(item << 1);
        ushort limit = d.U16(At(RobotItemLimit + item2));
        short price = d.S16(At(PlanPrice + item2));
        int creditAt = At(PlanCredit + item2);
        c?.Charge(20 + LongMath.DivCost(Money(d), price) + 17 + 2 + 5 + 12 + 2 + 5);
        short most = Int16Math.S(d.S16(creditAt) + LongMath.Div(Money(d), price));
        int countAt = Cell(PlanCount, P(d), item);
        if (Int16Math.U(d.S16(countAt) + most) > limit)
        {
            c?.Charge(11);
            most = Int16Math.S(limit - d.U16(countAt));
        }
        if (n > most)
        {
            c?.Charge(1);
            n = most;
        }
        short credit = d.S16(creditAt);
        c?.Charge(credit >= n ? 5 : 14);
        if (credit >= n)
            d.Set(creditAt, Int16Math.S(credit - n));
        else
        {
            SetMoney(d, unchecked(Money(d) - Int16Math.S(price * Int16Math.S(n - credit))));
            d.Set(creditAt, (short)0);
        }
        d.Set(countAt, Int16Math.S(d.S16(countAt) + n));
        return n == most ? (byte)0 : (byte)1;
    }

    /// <summary>
    /// 16D6:057C(type) – buys robot type <paramref name="type"/> (item type + 8) if its price is not above PlanMoney + TypeCredit:
    /// sets PlanType and books the difference. Returns 1 if bought, else 0.
    /// </summary>
    // [ORIGINAL] 16D6:057C
    // [ORIGINAL] 16D6:057C instruction count: 7 with the call of 1C68:0A28, 16, the compare (0, 1 or 3), 13 when bought, 2 when
    // not; 3 for the return
    public static byte BuyType(Dgroup d, short type, LogicCost? c = null)
    {
        short item = Int16Math.S(type + 8);
        long priceCost = RobotHelpers.ItemPriceCost(d, item);
        short price = RobotHelpers.ItemPrice(d, item);
        short credit = d.S16(TypeCredit);
        var (compare, affordable) = Compare(price, unchecked(Money(d) + credit));
        c?.Charge(7 + priceCost + 16 + compare + (affordable ? 13 : 2) + 3);
        if (!affordable) return 0;
        d.Set(At(PlanType + P(d)), unchecked((byte)type));
        SetMoney(d, unchecked(Money(d) - Int16Math.S(price - credit)));
        d.Set(TypeCredit, price);
        return 1;
    }

    /// <summary>
    /// 16D6:05DB – ShoppingList of the current player: the stock items 0..7 not yet <see cref="Done"/>, then the planned type
    /// (PlanType + 8) and the planned levels of the part pairs 0..2 (slot·7 + level + 12) if not done, ended by 0.
    /// </summary>
    // [ORIGINAL] 16D6:05DB
    // [ORIGINAL] 16D6:05DB instruction count: 6; per item test 2, per item 4 + 0823 + 3, then 1 (done) or 12, and 1; 5 for the
    // type (+ 10 + 0823 + 3, + 12 when not done); 2, per slot test 2, per slot 11, 1 for level 0, else 20 + 0823 + 3 (+ 12) and 1;
    // 13 for the end
    public static void BuildList(Dgroup d, LogicCost? c = null)
    {
        c?.Charge(6 + 2 + 5 + 2 + 2 + 13);
        sbyte count = 0;
        void Add(sbyte item)
        {
            c?.Charge(12);
            d.Set(At(ShoppingList + Int16Math.S(P(d) * 12) + count), item);
            count++;
        }
        byte Test(sbyte item, long before)
        {
            c?.Charge(before + (c is null ? 0 : DoneCost(d, item)) + 3);
            return Done(d, item);
        }
        for (sbyte item = 0; item <= 7; item++)
        {
            c?.Charge(2 + 1);
            if (Test(item, 4) != 1) Add(item);
            else c?.Charge(1);
        }
        if (d.U8(At(PlanType + P(d))) != 0xFF)
        {
            sbyte item = unchecked((sbyte)(d.U8(At(PlanType + P(d))) + 8));
            if (Test(item, 10) == 0) Add(item);
        }
        for (sbyte slot = 0; slot <= 2; slot++)
        {
            c?.Charge(2 + 11 + 1);
            byte level = d.U8(At(PlanPartLevel + Int16Math.S(P(d) * 3) + slot));
            if (level == 0)
            {
                c?.Charge(1);
                continue;
            }
            sbyte item = unchecked((sbyte)(slot * 7 + level + 12));
            if (Test(item, 20) == 0) Add(item);
        }
        d.Set(At(ShoppingList + Int16Math.S(P(d) * 12) + count), (byte)0);
    }

    /// <summary>
    /// 16D6:0823(item) – 1 if the current player already has what the plan wants of <paramref name="item"/>: stock items
    /// RobotStock ≥ PlanCount (unsigned), types RobotType = PlanType, parts PartPairAverage(slot) ≥ PlanPartLevel[slot]
    /// (signed, slot = (item − 12) / 7); else 0.
    /// </summary>
    // [ORIGINAL] 16D6:0823
    /// <summary>
    /// [ORIGINAL] 16D6:0823 instruction count: 8 to the first test, then 21 + 2 + 4 (item &lt; 8), 2 + 11 + 2 + 4 (&lt; 12), or
    /// 2 + 26 + 2 + 4 with 1C68:0B02 (38).
    /// </summary>
    private static long DoneCost(Dgroup d, short item) =>
        8 + (item < 8 ? 21 + 2 + 4 : item < 12 ? 2 + 11 + 2 + 4 : 2 + 26 + RobotHelpers.PartPairAverageCost + 2 + 4);

    public static byte Done(Dgroup d, short item)
    {
        short p = P(d);
        if (item < 8)
            return d.U16(Cell(RobotStock, p, item)) >= d.U16(Cell(PlanCount, p, item)) ? (byte)1 : (byte)0;
        if (item < 12)
            return d.U8(At(RobotSharedLayout.OwnedUpgrade + p)) == d.U8(At(PlanType + p)) ? (byte)1 : (byte)0;
        sbyte slot = unchecked((sbyte)Int16Math.Div(Int16Math.S(item - 12), 7)); // only AL of the quotient is kept
        short average = RobotHelpers.PartPairAverage(d, slot);
        return average >= d.S8(At(PlanPartLevel + Int16Math.S(p * 3) + slot)) ? (byte)1 : (byte)0;
    }

    /// <summary>
    /// 16D6:06F6 – control bits of the computers in the shop: for every computer player ControlBits = 0, then by
    /// RobotPhaseMode 0Bh (walking) <see cref="Walk"/>, 0Ch (at a counter) <see cref="AtShop"/>.
    /// </summary>
    // [ORIGINAL] 16D6:06F6
    public static void Control(Dgroup d, LogicCost? cost = null)
    {
        // [ORIGINAL] 16D6:06F6 instruction count: 4 to the loop, per player 2 for the test, 5 for the computer test, 1 for the
        // increment, for a computer 11 more and 2 (mode 0Bh), 4 (0Ch) or 3 (other); 2 + 2 at the end
        cost?.Charge(4 + 2 + 2);
        for (sbyte p = 0; p < DgroupLayout.PlayerCount; p = (sbyte)(d.S8(DgroupLayout.ActivePlayer) + 1))
        {
            d.Set(DgroupLayout.ActivePlayer, p);
            cost?.Charge(2 + 5 + 1);
            if (d.U8(At(DgroupLayout.IsComputer + p)) != 1) continue;
            d.Set(At(ControlReader.Bits + p), (byte)0);
            switch (d.U8(At(RobotPhaseMode + p)))
            {
                case 0x0C:
                    cost?.Charge(11 + 4);
                    AtShop(d, cost);
                    break;
                case 0x0B:
                    cost?.Charge(11 + 2);
                    Walk(d, cost);
                    break;
                default:
                    cost?.Charge(11 + 3);
                    break;
            }
        }
        d.Set(DgroupLayout.ActivePlayer, (sbyte)DgroupLayout.PlayerCount);
    }

    /// <summary>
    /// 16D6:074B – at a counter, only in the frame the player's panel is drawn (RobotDrawPlayer = p): bit 8 if TargetItem is
    /// not sold here, bit 1 while RobotItem ≠ TargetItem, nothing for TargetItem 0, bit 10h (buy) while not <see cref="Done"/>,
    /// else the next list entry.
    /// </summary>
    // [ORIGINAL] 16D6:074B
    public static void AtShop(Dgroup d, LogicCost? cost = null)
    {
        // [ORIGINAL] 16D6:074B instruction count: 7 to the player test (+ 1 + 3 for another player), 16 to the first edge,
        // 6 to the last, 5 + 3 for bit 8, 6 + 5 + 3 for bit 1, 2 + 1 + 3 for item 0, 7 + 0823 + 5 + 3 for bit 10h, else 28 + 3
        short p = P(d);
        if (p != d.S16(RobotDrawPlayer))
        {
            cost?.Charge(7 + 1 + 3);
            return;
        }
        sbyte target = d.S8(At(TargetItem + p));
        sbyte shop = d.S8(At(RobotShop + p));
        int bits = At(ControlReader.Bits + p);
        if (d.S8(At(ShopFirstItem + shop)) > target || d.S8(At(ShopLastItem + shop)) < target)
        {
            cost?.Charge(7 + 16 + (d.S8(At(ShopFirstItem + shop)) > target ? 0 : 6) + 5 + 3);
            d.Set(bits, (byte)0x08);
            return;
        }
        if (d.S8(At(RobotItem + p)) != target)
        {
            cost?.Charge(7 + 16 + 6 + 6 + 5 + 3);
            d.Set(bits, (byte)0x01);
            return;
        }
        if (target == 0)
        {
            cost?.Charge(7 + 16 + 6 + 6 + 2 + 1 + 3);
            return;
        }
        cost?.Charge(7 + 16 + 6 + 6 + 2 + 7 + DoneCost(d, target));
        if (Done(d, target) == 0)
        {
            cost?.Charge(5 + 3);
            d.Set(bits, (byte)0x10);
            return;
        }
        cost?.Charge(28 + 3);
        byte index = unchecked((byte)(d.U8(At(ListIndex + p)) + 1));
        d.Set(At(ListIndex + p), index);
        d.Set(At(TargetItem + p), d.U8(At(ShoppingList + Int16Math.S(p * 12) + unchecked((sbyte)index))));
    }

    /// <summary>
    /// 16D6:08D6 – walking: while RobotStep is 0, TargetShop = first counter 0..4 selling TargetItem (5 if none), TargetX =
    /// (left + (right − left) / 5 · (p + 1)) &amp; ~1 of that counter, bit 2 if the pointer x is right of it, bit 1 if left;
    /// while moving, bit 4 once the pointer x equals TargetX.
    /// </summary>
    // [ORIGINAL] 16D6:08D6
    public static void Walk(Dgroup d, LogicCost? cost = null)
    {
        // [ORIGINAL] 16D6:08D6 instruction count: 14 to the step test; moving 1 + 14 (+ 4 when at TargetX) + 3; standing 4,
        // per counter 9 (first edge fails) or 15 (last edge fails), the matching one 13, then 72 and 9 (bit 2), 22 (bit 1) or
        // 18 (none)
        short p = P(d);
        sbyte target = d.S8(At(TargetItem + p));
        int bits = At(ControlReader.Bits + p);
        int targetX = At(TargetX + Int16Math.S(p << 1));
        short x = d.S16(At(ObjectX + Int16Math.S(p * ObjectStride)));
        if (d.U8(At(RobotStep + p)) != 0)
        {
            cost?.Charge(14 + 1 + 14 + 3 + (x == d.S16(targetX) ? 4 : 0));
            if (x == d.S16(targetX)) d.Set(bits, (byte)0x04);
            return;
        }
        long n = 14 + 4 + 72;
        sbyte shop = 0;
        for (; shop <= 4; shop++)
        {
            if (d.S8(ShopFirstItem + shop) > target) n += 9;
            else if (d.S8(ShopLastItem + shop) < target) n += 15;
            else
            {
                n += 13;
                break;
            }
        }
        d.Set(At(TargetShop + p), unchecked((byte)shop));
        short left = d.S16(At(ShopLeft + (shop << 2))), right = d.S16(At(ShopRight + (shop << 2)));
        short step = Int16Math.S(Int16Math.Div(Int16Math.S(right - left), 5) * Int16Math.S(p + 1));
        d.Set(targetX, Int16Math.S(Int16Math.S(left + step) & 0xFFFE));
        short wanted = d.S16(targetX);
        cost?.Charge(n + (x > wanted ? 9 : x < wanted ? 22 : 18));
        if (x > wanted) d.Set(bits, (byte)0x02);
        else if (x < wanted) d.Set(bits, (byte)0x01);
    }
}
