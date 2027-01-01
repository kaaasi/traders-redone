using Traders.Core.Phases;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Rules;
using Traders.Core.State;
using static Traders.Core.Ai.Combat.CombatAiLayout;

namespace Traders.Core.Ai.Combat;

/// <summary>
/// Battle AI 150F, entries used by other lanes (R11 lane kampf-ki, part 1; finding docs/routines/150F_0000_kampf_ki.md):
/// reset of a player's orders 000B, target choice 18A0 with 18F1/1A8E/1AD8/1BFE, and the reactions 1736/1774. No frame, no
/// drawing; only 18F1 and 1774 draw random numbers (one draw each at most). The current player is DS:37AA (sign-extended);
/// every array index is 16-bit (bx + displacement wraps at 64 KiB) as in the original.
/// </summary>
public static partial class CombatAi
{
    private const byte None = 0xFF;

    private static int At(int offset) => Int16Math.U(offset);

    private static short Current(Dgroup d) => d.S8(DgroupLayout.ActivePlayer);

    /// <summary>
    /// 150F:000B(p) – clears the orders of player <paramref name="p"/> (word argument, used unchanged as index): the slots
    /// 4BBA, 3480, 3DC7, 3CE2, 48E4, 43C6, 37C8 become FFh, 3CCD, 4BA4 and 37AB become 0, 45C0 becomes 1.
    /// </summary>
    // [ORIGINAL] 150F:000B
    public static void ResetOrders(Dgroup d, short p)
    {
        d.Set(At(DgroupLayout.Robot4BBA + p), None);
        d.Set(At(Order3480 + p), None);
        d.Set(At(Order3CCD + p), (byte)0);
        d.Set(At(Threat + p), None);
        d.Set(At(AttackTarget + p), None);
        d.Set(At(Order48E4 + p), None);
        d.Set(At(Order4BA4 + p), (byte)0);
        d.Set(At(DgroupLayout.Robot43C6 + p), None);
        d.Set(At(DgroupLayout.Robot45C0 + p), (byte)1);
        d.Set(At(Order37AB + p), (byte)0);
        d.Set(At(Order37C8 + p), None);
    }

    /// <summary>
    /// 150F:1736(target) – every computer player i (0…3, <c>IsComputer[i]</c> = 1) whose <see cref="CombatAiLayout.AttackTarget"/>
    /// equals the low byte of <paramref name="target"/> gets <see cref="ResetOrders"/>(i). Called by 0EDE:136C.
    /// </summary>
    // [ORIGINAL] 150F:1736
    // [ORIGINAL] 150F:1736 instruction count: 6 to the loop, 2 per loop test, 3 for the return; per player 5 for the computer
    // test, 6 for the target, 5 with the call of 000B (18) and 1, 1 for the next
    public static void DropTarget(Dgroup d, short target, LogicCost? k = null)
    {
        k?.Charge(6 + 2 + 3);
        for (sbyte i = 0; i <= 3; i++)
        {
            k?.Charge(2 + 5 + 1);
            if (d.U8(At(DgroupLayout.IsComputer + i)) != 1) continue;
            k?.Charge(6);
            if (d.U8(At(AttackTarget + i)) != unchecked((byte)target)) continue;
            k?.Charge(5 + 18 + 1);
            ResetOrders(d, i);
        }
    }

    /// <summary>
    /// 150F:1774(p, mayIgnore) – reaction of computer player p (low byte, sign-extended) to the current player c: nothing for a
    /// human p; if p already answers c only 4BBA[p] = FFh. Otherwise with <c>stronger</c> = BattleLevel[c] &gt; BattleLevel[p] + 1
    /// and <c>flee</c> = stronger and Robot376E[p·4] = 0: if p has a goal (≠ 0) it takes up c unless <c>flee</c>; without a goal
    /// nothing happens while c is a computer player without a goal either; if p attacks c and c is stronger, p drops c when it
    /// should flee and takes up c otherwise; in all other cases nothing happens if the low byte of <paramref name="mayIgnore"/>
    /// is 0, else p takes up c only if random(3) = 0. Taking up c: 3480[p] = FFh, 45C0[p] = 0, 37C8[p] = FFh, Threat[p] = c,
    /// Alerted[p] = 1. Called by 0EDE:1039.
    /// </summary>
    // [ORIGINAL] 150F:1774
    // [ORIGINAL] 150F:1774 instruction count: 9 for a human (+ 1 to leave), 3 for the return; 6 for the threat (+ 5); 15 for the
    // strength, 2 or 1, 3, stronger 7 + 2 (no ammunition) or 1, else 1; 6 for the goal; with a goal 2 (+ 1 to leave when
    // fleeing); without one 5 for the current computer, 5 for its goal (+ 1 to leave), 6 for the attack target, 2 for
    // stronger, 2 for flee (5 to drop c, else 1 + 1), else 2 for mayIgnore (+ 1 to leave), 3 + random(3) + 3, 1; 21 to take
    // up c
    public static void React(Dgroup d, OriginalRandom random, short p, short mayIgnore, LogicCost? k = null)
    {
        short q = unchecked((sbyte)p);
        k?.Charge(9 + 3);
        if (d.U8(At(DgroupLayout.IsComputer + q)) == 0)
        {
            k?.Charge(1);
            return;
        }
        short c = Current(d);
        byte cByte = d.U8(DgroupLayout.ActivePlayer);
        k?.Charge(6);
        if (d.U8(At(Threat + q)) == cByte)
        {
            k?.Charge(5);
            d.Set(At(DgroupLayout.Robot4BBA + q), None);
            return;
        }
        bool stronger = d.S8(At(BattleLevelOf(c))) > d.S8(At(BattleLevelOf(q))) + 1;
        bool flee = stronger && d.U16(At(DgroupLayout.Robot376E + Int16Math.S(q << 2))) == 0;
        k?.Charge(15 + (stronger ? 2 : 1) + 3 + (stronger ? 7 + (flee ? 2 : 1) : 1) + 6);
        if (d.U8(At(Goal + q)) != 0)
        {
            k?.Charge(2);
            if (flee)
            {
                k?.Charge(1);
                return;
            }
        }
        else
        {
            k?.Charge(5);
            if (d.U8(At(DgroupLayout.IsComputer + c)) == 1)
            {
                k?.Charge(5);
                if (d.U8(At(Goal + c)) == 0)
                {
                    k?.Charge(1);
                    return;
                }
            }
            k?.Charge(6);
            bool attacks = d.U8(At(AttackTarget + q)) == cByte;
            if (attacks) k?.Charge(2);
            if (attacks && stronger)
            {
                k?.Charge(2);
                if (flee)
                {
                    k?.Charge(5);
                    d.Set(At(AttackTarget + q), None);
                    return;
                }
                k?.Charge(1 + 1);
            }
            else
            {
                k?.Charge(2);
                if (unchecked((byte)mayIgnore) == 0)
                {
                    k?.Charge(1);
                    return;
                }
                if (k is not null) k.Charge(3 + OriginalRandom.Cost(random.Seed, 3) + 3 + 1);
                if (random.Next(3) != 0) return;
            }
        }
        k?.Charge(21);
        d.Set(At(Order3480 + q), None);
        d.Set(At(DgroupLayout.Robot45C0 + q), (byte)0);
        d.Set(At(Order37C8 + q), None);
        d.Set(At(Threat + q), cByte);
        d.Set(At(Alerted + q), (byte)1);
    }

    private static int BattleLevelOf(short p) => Robots.Shared.RobotSharedLayout.BattleLevel + p;

    /// <summary>
    /// 150F:18A0 – target choice of the current player c: Goal[c] = 2; with Rank[c] &gt; 1 (unsigned) first the attack target
    /// 18F1 and, if none was found, the threat 1BFE; otherwise first 1BFE and, if no threat was found, 18F1.
    /// Called by 0EDE:0388, 150F:06E4 and 150F:100B.
    /// </summary>
    // [ORIGINAL] 150F:18A0
    public static void ChooseTarget(Dgroup d, OriginalRandom random) => ChooseTarget(d, random, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="c"/> (#429).</summary>
    // [ORIGINAL] 150F:18A0 instruction count: 11 to the rank test, 1 for the call of 18F1 or 1BFE, 5 for the test of its result,
    // 1 for the jump or the second call, 2 for the return; 1 more when the attack target came first and none was found (the call
    // of 1BFE is followed by a jump)
    public static void ChooseTarget(Dgroup d, OriginalRandom random, LogicCost? c)
    {
        short p = Current(d);
        d.Set(At(Goal + p), (byte)2);
        c?.Charge(11 + 1 + 5 + 1 + 2);
        if (d.U8(At(DgroupLayout.Rank + p)) > 1)
        {
            ChooseAttackTarget(d, random, c);
            if (d.U8(At(AttackTarget + Current(d))) == None)
            {
                c?.Charge(1);
                ChooseThreat(d, c);
            }
        }
        else
        {
            ChooseThreat(d, c);
            if (d.U8(At(Threat + Current(d))) == None) ChooseAttackTarget(d, random, c);
        }
    }

    /// <summary>
    /// 150F:18F1 – attack target of the current player c. AttackTarget[c] = FFh, then nothing more if Robot376C[c·4] &lt; 20
    /// (unsigned), or if c has rank 0, robot frame 0 and a strength 1AD8(c) below 3. With a common target (DS:2DD4 ≠ FFh)
    /// other than c that c can reach (1A8E = 1) c takes it. Without one: nothing if the part bytes 0 and 1 of c (each / 10)
    /// sum to less than 4; else q starts at random(3) and runs four times q = q + 1 (after 3 comes 0); skipped are q = c, a
    /// computer q while Cash[c] is odd (LMOD 2), a q with 1AD8(q) &gt; BattleLevel[c], a q aimed at itself whose battle level
    /// is above c's, and a q that c cannot reach (1A8E = 0); every other q becomes the target (the last one wins) with Goal[c] = 0.
    /// </summary>
    // [ORIGINAL] 150F:18F1
    public static void ChooseAttackTarget(Dgroup d, OriginalRandom random) => ChooseAttackTarget(d, random, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="k"/> (#429).</summary>
    // [ORIGINAL] 150F:18F1 instruction count: 17 to the gate test, 1 for each jump to the return and 5 for the return; 5 for the
    // rank test, 5 for the frame test, 4 + 1AD8 + 3 for the strength test; 2 for the common target test, then 1 + 3 for the
    // compare with DS:37AA, 4 + 1A8E + 3 for the reach and 9 to take it; without one 25 for the parts, 3 + random(3) + 4 to the
    // loop; per pass 2 + 1 for the loop test, 5 (+ 1 for the wrap), 4 for q = c (+ 1), 3 for the computer test, for a computer
    // 12 + LMOD 0000:4F98 + 2 (+ 1 for an odd cash), 2 + 1AD8 + 9 for the battle level (+ 1), 5 for the robot index, for q
    // aimed at itself 9 (+ 1), 2 + 1A8E + 3 for the reach (+ 1), 9 to take q, 1 for the next q; 2 + 1 after the last pass
    public static void ChooseAttackTarget(Dgroup d, OriginalRandom random, LogicCost? k)
    {
        short c = Current(d);
        d.Set(At(AttackTarget + c), None);
        k?.Charge(17);
        if (d.U16(At(DgroupLayout.Robot376C + Int16Math.S(c << 2))) < 0x14)
        {
            k?.Charge(1 + 5);
            return;
        }
        k?.Charge(5);
        if (d.U8(At(DgroupLayout.Rank + c)) == 0)
        {
            k?.Charge(5);
            if (d.U8(At(BattleFieldLayout.RobotFrame + c)) == 0)
            {
                k?.Charge(4 + 3);
                if (Strength(d, c, k) < 3)
                {
                    k?.Charge(1 + 5);
                    return;
                }
            }
        }
        byte common = d.U8(CommonTarget);
        k?.Charge(2);
        if (common != None)
        {
            k?.Charge(1 + 3);
            if (common == d.U8(DgroupLayout.ActivePlayer))
            {
                k?.Charge(5);
                return;
            }
            k?.Charge(4 + 3);
            if (CanReach(d, unchecked((sbyte)common), k) == 1)
            {
                k?.Charge(9);
                d.Set(At(AttackTarget + c), common);
                d.Set(At(Goal + c), (byte)0);
            }
            k?.Charge(5);
            return;
        }
        int c6 = Int16Math.S(c * 6);
        int parts = d.U8(At(DgroupLayout.RobotParts + c6)) / 10 + d.U8(At(DgroupLayout.RobotParts + 1 + c6)) / 10;
        k?.Charge(25);
        if (parts < 4)
        {
            k?.Charge(1 + 5);
            return;
        }
        if (k is not null) k.Charge(3 + OriginalRandom.Cost(random.Seed, 3) + 4);
        short q = random.NextUndecided(3); // without a target the start of the search has decided nothing
        for (int n = 0; n <= 3; n++)
        {
            k?.Charge(2 + 1 + 5 + 4 + 1);
            q = Int16Math.S(q + 1);
            if (q > 3)
            {
                k?.Charge(1);
                q = 0;
            }
            if (c == q)
            {
                k?.Charge(1);
                continue;
            }
            k?.Charge(3);
            if (d.U8(At(DgroupLayout.IsComputer + q)) == 1)
            {
                int cash = d.S32(At(DgroupLayout.Cash + Int16Math.S(c << 2)));
                k?.Charge(12 + LongMath.ModCost(cash, 2) + 2);
                if (LongMath.Mod(cash, 2) != 0)
                {
                    k?.Charge(1);
                    continue;
                }
            }
            k?.Charge(2 + 9);
            short strength = Strength(d, q, k);
            if (d.S8(At(BattleLevelOf(c))) < strength)
            {
                k?.Charge(1);
                continue;
            }
            k?.Charge(5);
            if (d.S8(At(DgroupLayout.RobotIndex + q)) == q)
            {
                k?.Charge(9);
                if (d.S8(At(BattleLevelOf(q))) > d.S8(At(BattleLevelOf(c))))
                {
                    k?.Charge(1);
                    continue;
                }
            }
            k?.Charge(2 + 3);
            if (CanReach(d, q, k) == 0)
            {
                k?.Charge(1);
                continue;
            }
            k?.Charge(9);
            d.Set(At(AttackTarget + c), unchecked((byte)q));
            d.Set(At(Goal + c), (byte)0);
            random.Decide();
        }
        k?.Charge(2 + 1 + 5);
    }

    /// <summary>
    /// 150F:1A8E(q) – whether the current player c can reach q: 0 if RobotFrame[q] = 1, else by Reach[4c + q] (signed byte):
    /// 0 → 0, 1 → Robot377C[c] ≠ 0, anything else → 1. Returns AL.
    /// </summary>
    // [ORIGINAL] 150F:1A8E
    public static byte CanReach(Dgroup d, short q) => CanReach(d, q, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="k"/> (#429).</summary>
    // [ORIGINAL] 150F:1A8E instruction count: 7 to the frame test, 10 to the test of the reach byte, 2 for its test against 1, 5
    // for the test of Robot377C; 2 to set AL and 4 for the return
    public static byte CanReach(Dgroup d, short q, LogicCost? k)
    {
        k?.Charge(7 + 2 + 4);
        if (d.U8(At(BattleFieldLayout.RobotFrame + q)) == 1) return 0;
        k?.Charge(10);
        int bx = Int16Math.U(Current(d) << 2);
        sbyte pass = d.S8(At(bx + q + RobotBattlePreparation.Reach));
        if (pass == 0) return 0;
        k?.Charge(2);
        if (pass != 1) return 1;
        k?.Charge(5);
        return d.U8(At(DgroupLayout.Robot377C + Current(d))) == 0 ? (byte)0 : (byte)1;
    }

    /// <summary>
    /// 150F:1AD8(q) – strength of player q: n = markers of q in use (MarkerX[7q + i] ≠ FFh, i = 0…6); if the word
    /// Robot2EF8[q] is below 10·n (signed) n = Robot2EF8[q] / 10 (unsigned); then n / 5 without a robot type
    /// (RobotType[q] = FFh), else (type + 1)·n / 4 (16-bit product, signed division). Returns AX.
    /// </summary>
    // [ORIGINAL] 150F:1AD8
    public static short Strength(Dgroup d, short q) => Strength(d, q, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="k"/> (#429).</summary>
    // [ORIGINAL] 150F:1AD8 instruction count: 9 to the loop; 7 per marker (+ 1 for one in use) and 2 per loop test (8); 7 for the
    // compare with Robot2EF8 (+ 7 for the division); 6 for the type test, 6 without a type, 7 with one; 2 + 5 for the return
    public static short Strength(Dgroup d, short q, LogicCost? k)
    {
        int q7 = Int16Math.S(q * 7);
        short n = 0;
        for (int i = 0; i < LineupLayout.MarkerSlots; i++)
            if (d.U8(At(q7 + i + LineupLayout.MarkerX)) != None) n++;
        k?.Charge(9 + 7 * LineupLayout.MarkerSlots + n + 2 * (LineupLayout.MarkerSlots + 1) + 7 + 6 + 2 + 5);
        int at = At(DgroupLayout.Robot2EF8 + Int16Math.S(q << 1));
        if (d.S16(at) < Int16Math.S(n * 10))
        {
            k?.Charge(7);
            n = Int16Math.S(d.U16(at) / 10);
        }
        short type = d.S8(At(DgroupLayout.RobotType + q));
        if (type == -1)
        {
            k?.Charge(6);
            return Int16Math.Div(n, 5);
        }
        k?.Charge(7);
        return Int16Math.Div(Int16Math.S((type + 1) * n), 4);
    }

    /// <summary>
    /// 150F:1BFE – threat of the current player c: nothing if RobotFrame[c] = 1; else the first other player i (0…3) aimed at c
    /// (RobotIndex[i] = c) with BattleLevel[i] ≤ BattleLevel[c] + 1 or with Robot376E[c·4] ≠ 0 becomes Threat[c], Goal[c] = 1.
    /// </summary>
    // [ORIGINAL] 150F:1BFE
    public static void ChooseThreat(Dgroup d) => ChooseThreat(d, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="k"/> (#429).</summary>
    // [ORIGINAL] 150F:1BFE instruction count: 7 to the frame test, 1 + 2 for the return there; 2 to the loop, 2 per loop test;
    // per i 3 for i = c (+ 1), 6 for the robot index (+ 1 + 1), 15 for the battle levels, 7 for Robot376E (+ 1 + 1), 10 to take
    // i; 2 for the return
    public static void ChooseThreat(Dgroup d, LogicCost? k)
    {
        short c = Current(d);
        byte cByte = d.U8(DgroupLayout.ActivePlayer);
        k?.Charge(7 + 2);
        if (d.U8(At(BattleFieldLayout.RobotFrame + c)) == 1)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(2);
        for (sbyte i = 0; i <= 3; i++)
        {
            k?.Charge(2 + 3);
            if (unchecked((byte)i) == cByte)
            {
                k?.Charge(1);
                continue;
            }
            k?.Charge(6);
            if (d.U8(At(DgroupLayout.RobotIndex + i)) != cByte)
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(15);
            if (d.S8(At(BattleLevelOf(i))) > d.S8(At(BattleLevelOf(c))) + 1)
            {
                k?.Charge(7);
                if (d.U16(At(DgroupLayout.Robot376E + Int16Math.S(c << 2))) == 0)
                {
                    k?.Charge(1 + 1);
                    continue;
                }
            }
            k?.Charge(10);
            d.Set(At(Threat + c), unchecked((byte)i));
            d.Set(At(Goal + c), (byte)1);
            return;
        }
        k?.Charge(2);
    }
}
