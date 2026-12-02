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
    public static void DropTarget(Dgroup d, short target)
    {
        for (sbyte i = 0; i <= 3; i++)
        {
            if (d.U8(At(DgroupLayout.IsComputer + i)) != 1) continue;
            if (d.U8(At(AttackTarget + i)) != unchecked((byte)target)) continue;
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
    public static void React(Dgroup d, OriginalRandom random, short p, short mayIgnore)
    {
        short q = unchecked((sbyte)p);
        if (d.U8(At(DgroupLayout.IsComputer + q)) == 0) return;
        short c = Current(d);
        byte cByte = d.U8(DgroupLayout.ActivePlayer);
        if (d.U8(At(Threat + q)) == cByte)
        {
            d.Set(At(DgroupLayout.Robot4BBA + q), None);
            return;
        }
        bool stronger = d.S8(At(BattleLevelOf(c))) > d.S8(At(BattleLevelOf(q))) + 1;
        bool flee = stronger && d.U16(At(DgroupLayout.Robot376E + Int16Math.S(q << 2))) == 0;
        if (d.U8(At(Goal + q)) != 0)
        {
            if (flee) return;
        }
        else
        {
            if (d.U8(At(DgroupLayout.IsComputer + c)) == 1 && d.U8(At(Goal + c)) == 0) return;
            if (d.U8(At(AttackTarget + q)) == cByte && stronger)
            {
                if (flee)
                {
                    d.Set(At(AttackTarget + q), None);
                    return;
                }
            }
            else
            {
                if (unchecked((byte)mayIgnore) == 0) return;
                if (random.Next(3) != 0) return;
            }
        }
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
    public static void ChooseTarget(Dgroup d, OriginalRandom random)
    {
        short c = Current(d);
        d.Set(At(Goal + c), (byte)2);
        if (d.U8(At(DgroupLayout.Rank + c)) > 1)
        {
            ChooseAttackTarget(d, random);
            if (d.U8(At(AttackTarget + Current(d))) == None) ChooseThreat(d);
        }
        else
        {
            ChooseThreat(d);
            if (d.U8(At(Threat + Current(d))) == None) ChooseAttackTarget(d, random);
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
    public static void ChooseAttackTarget(Dgroup d, OriginalRandom random)
    {
        short c = Current(d);
        d.Set(At(AttackTarget + c), None);
        if (d.U16(At(DgroupLayout.Robot376C + Int16Math.S(c << 2))) < 0x14) return;
        if (d.U8(At(DgroupLayout.Rank + c)) == 0 && d.U8(At(BattleFieldLayout.RobotFrame + c)) == 0 && Strength(d, c) < 3)
            return;
        byte common = d.U8(CommonTarget);
        if (common != None)
        {
            if (common == d.U8(DgroupLayout.ActivePlayer)) return;
            if (CanReach(d, unchecked((sbyte)common)) == 1)
            {
                d.Set(At(AttackTarget + c), common);
                d.Set(At(Goal + c), (byte)0);
            }
            return;
        }
        int c6 = Int16Math.S(c * 6);
        int parts = d.U8(At(DgroupLayout.RobotParts + c6)) / 10 + d.U8(At(DgroupLayout.RobotParts + 1 + c6)) / 10;
        if (parts < 4) return;
        short q = random.Next(3);
        for (int n = 0; n <= 3; n++)
        {
            q = Int16Math.S(q + 1);
            if (q > 3) q = 0;
            if (c == q) continue;
            if (d.U8(At(DgroupLayout.IsComputer + q)) == 1
                && LongMath.Mod(d.S32(At(DgroupLayout.Cash + Int16Math.S(c << 2))), 2) != 0) continue;
            short strength = Strength(d, q);
            if (d.S8(At(BattleLevelOf(c))) < strength) continue;
            if (d.S8(At(DgroupLayout.RobotIndex + q)) == q && d.S8(At(BattleLevelOf(q))) > d.S8(At(BattleLevelOf(c)))) continue;
            if (CanReach(d, q) == 0) continue;
            d.Set(At(AttackTarget + c), unchecked((byte)q));
            d.Set(At(Goal + c), (byte)0);
        }
    }

    /// <summary>
    /// 150F:1A8E(q) – whether the current player c can reach q: 0 if RobotFrame[q] = 1, else by Reach[4c + q] (signed byte):
    /// 0 → 0, 1 → Robot377C[c] ≠ 0, anything else → 1. Returns AL.
    /// </summary>
    // [ORIGINAL] 150F:1A8E
    public static byte CanReach(Dgroup d, short q)
    {
        if (d.U8(At(BattleFieldLayout.RobotFrame + q)) == 1) return 0;
        int bx = Int16Math.U(Current(d) << 2);
        sbyte pass = d.S8(At(bx + q + RobotBattlePreparation.Reach));
        if (pass == 0) return 0;
        if (pass == 1 && d.U8(At(DgroupLayout.Robot377C + Current(d))) == 0) return 0;
        return 1;
    }

    /// <summary>
    /// 150F:1AD8(q) – strength of player q: n = markers of q in use (MarkerX[7q + i] ≠ FFh, i = 0…6); if the word
    /// Robot2EF8[q] is below 10·n (signed) n = Robot2EF8[q] / 10 (unsigned); then n / 5 without a robot type
    /// (RobotType[q] = FFh), else (type + 1)·n / 4 (16-bit product, signed division). Returns AX.
    /// </summary>
    // [ORIGINAL] 150F:1AD8
    public static short Strength(Dgroup d, short q)
    {
        int q7 = Int16Math.S(q * 7);
        short n = 0;
        for (int i = 0; i < LineupLayout.MarkerSlots; i++)
            if (d.U8(At(q7 + i + LineupLayout.MarkerX)) != None) n++;
        int at = At(DgroupLayout.Robot2EF8 + Int16Math.S(q << 1));
        if (d.S16(at) < Int16Math.S(n * 10)) n = Int16Math.S(d.U16(at) / 10);
        short type = d.S8(At(DgroupLayout.RobotType + q));
        if (type == -1) return Int16Math.Div(n, 5);
        return Int16Math.Div(Int16Math.S((type + 1) * n), 4);
    }

    /// <summary>
    /// 150F:1BFE – threat of the current player c: nothing if RobotFrame[c] = 1; else the first other player i (0…3) aimed at c
    /// (RobotIndex[i] = c) with BattleLevel[i] ≤ BattleLevel[c] + 1 or with Robot376E[c·4] ≠ 0 becomes Threat[c], Goal[c] = 1.
    /// </summary>
    // [ORIGINAL] 150F:1BFE
    public static void ChooseThreat(Dgroup d)
    {
        short c = Current(d);
        byte cByte = d.U8(DgroupLayout.ActivePlayer);
        if (d.U8(At(BattleFieldLayout.RobotFrame + c)) == 1) return;
        for (sbyte i = 0; i <= 3; i++)
        {
            if (unchecked((byte)i) == cByte) continue;
            if (d.U8(At(DgroupLayout.RobotIndex + i)) != cByte) continue;
            if (d.S8(At(BattleLevelOf(i))) > d.S8(At(BattleLevelOf(c))) + 1
                && d.U16(At(DgroupLayout.Robot376E + Int16Math.S(c << 2))) == 0) continue;
            d.Set(At(Threat + c), unchecked((byte)i));
            d.Set(At(Goal + c), (byte)1);
            return;
        }
    }
}
