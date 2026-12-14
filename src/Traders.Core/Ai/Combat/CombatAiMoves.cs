using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Menus;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Rules;
using Traders.Core.State;
using Traders.Core.Trade;
using static Traders.Core.Ai.Combat.CombatAiLayout;

namespace Traders.Core.Ai.Combat;

/// <summary>
/// Battle AI 150F, part 2 of lane kampf-ki (finding docs/routines/150F_0000_kampf_ki.md): the battle start 004C (common target
/// DS:2DD4) and the move choice 06E4 with the dispatcher 07C2 and its callees. No frame, no drawing; random numbers only in
/// 004C (random(4), random(3)), 0C7E (random(2)) and 11E9 (random(4), random(2)). The current player is DS:37AA
/// (sign-extended); every array index is 16-bit as in the original, every byte value keeps the original's byte arithmetic.
/// </summary>
public static partial class CombatAi
{
    private static byte Byte(Dgroup d, int offset, int index) => d.U8(At(offset + index));

    private static void SetByte(Dgroup d, int offset, int index, byte value) => d.Set(At(offset + index), value);

    private static short Word(Dgroup d, int offset, short player) => d.S16(At(offset + Int16Math.S(player << 1)));

    private static uint Dword(Dgroup d, int offset, short player) => d.U32(At(offset + Int16Math.S(player << 2)));

    private static void OrControl(Dgroup d, short c, byte bits) => SetByte(d, ControlReader.Bits, c, (byte)(Byte(d, ControlReader.Bits, c) | bits));

    /// <summary>Grid value at field cell (x, y) as 48F4[26·x + y] with byte coordinates sign-extended.</summary>
    private static byte GridAt(Dgroup d, byte x, byte y) =>
        d.U8(At(BattleFieldLayout.Grid + Int16Math.S(unchecked((sbyte)x) * BattleFieldLayout.Stride) + unchecked((sbyte)y)));

    /// <summary>
    /// 150F:004C – battle start: CommonTarget = FFh; nothing more if IQ ≤ 1 (signed word) while not all players are computers.
    /// Otherwise ranking 0825:06CB, then DS:37AA = the first player with RankUnique 0 (4 if none); if 9·(Target / 10)
    /// (unsigned 32 bit) is above that player's wealth, random(4) ≠ 0 ends it. Then DS:37AA = random(3) and four times
    /// DS:37AA + 1 (after 3 comes 0): the first player that is not a computer (or any player when all are computers) with
    /// Rank 0 becomes the common target. Called by 0EDE:0009.
    /// </summary>
    // [ORIGINAL] 150F:004C
    public static void StartBattle(Dgroup d, OriginalRandom random) => StartBattle(d, random, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 150F:004C instruction count: 6 to the IQ test, 2 for the all-computers test, 1 + 3 to the return; 1 with the
    // ranking 0825:06CB, 2, per player test 2 (+ 5, then 1); 7 with LUDIV 0000:4F90, 7 with LXMUL 0000:4F4E, 9 to the compare of
    // the high words (above: 1, equal: 3); 3 + random(4) + 3 (+ 3 to the return); 3 + random(3) + 4, per seat test 2, per seat
    // 5 (+ 1 for the wrap) + 5, a computer 2 (+ 1 when not all are computers), else 5 (+ 1 for a rank above 0, + 3 for the
    // target), 1 for the next seat; 3 for the return
    public static void StartBattle(Dgroup d, OriginalRandom random, LogicCost? c)
    {
        d.Set(CommonTarget, None);
        c?.Charge(6);
        if (d.S16(DgroupLayout.ComputerIq) <= 1)
        {
            c?.Charge(2);
            if (d.U8(MenuLayout.AllComputers) == 0)
            {
                c?.Charge(1 + 3);
                return;
            }
        }
        c?.Charge(1);
        Ranking.Apply(d, c);
        c?.Charge(2);
        d.Set(DgroupLayout.ActivePlayer, (byte)0);
        while (true)
        {
            c?.Charge(2);
            if (d.S8(DgroupLayout.ActivePlayer) >= 4) break;
            c?.Charge(5 + 1);
            if (Byte(d, DgroupLayout.RankUnique, Current(d)) == 0) break;
            d.Set(DgroupLayout.ActivePlayer, unchecked((byte)(d.U8(DgroupLayout.ActivePlayer) + 1)));
        }
        uint target = d.U32(DgroupLayout.Target), tenth = target / 10, threshold = unchecked(tenth * 9);
        uint wealth = Dword(d, DgroupLayout.CurrentWealth, Current(d));
        if (c is not null)
        {
            c.Charge(7 + LongMath.UDivCost(target, 10) + 7 + LongMath.MulCost(9, unchecked((int)tenth)) + 9);
            ushort th = (ushort)(threshold >> 16), wh = (ushort)(wealth >> 16);
            c.Charge(th < wh ? 0 : th > wh ? 1 : 3);
        }
        if (threshold > wealth)
        {
            c?.Charge(3 + OriginalRandom.Cost(random.Seed, 4) + 3);
            if (random.Next(4) != 0)
            {
                c?.Charge(3);
                return;
            }
        }
        c?.Charge(3 + OriginalRandom.Cost(random.Seed, 3) + 4);
        d.Set(DgroupLayout.ActivePlayer, unchecked((byte)random.Next(3)));
        for (int n = 0; n <= 3; n++)
        {
            c?.Charge(2 + 5 + 5);
            byte next = unchecked((byte)(d.U8(DgroupLayout.ActivePlayer) + 1));
            d.Set(DgroupLayout.ActivePlayer, next);
            if (unchecked((sbyte)next) > 3)
            {
                c?.Charge(1);
                d.Set(DgroupLayout.ActivePlayer, (byte)0);
            }
            short p = Current(d);
            if (Byte(d, DgroupLayout.IsComputer, p) == 1)
            {
                c?.Charge(2);
                if (d.U8(MenuLayout.AllComputers) == 0)
                {
                    c?.Charge(1 + 1);
                    continue;
                }
            }
            c?.Charge(5);
            if (Byte(d, DgroupLayout.Rank, p) > 0)
            {
                c?.Charge(1 + 1);
                continue;
            }
            c?.Charge(3 + 3);
            d.Set(CommonTarget, d.U8(DgroupLayout.ActivePlayer));
            return;
        }
        c?.Charge(2 + 3);
    }

    /// <summary>
    /// 150F:06E4 – move choice of the computers for one battle frame: for DS:37AA = 0…3 each computer gets Control = 0. In
    /// mode 0Fh (waiting/boarding): without a goal (Goal = 2) Control = 4 while its robot is in the battle (BattleAlive bit),
    /// else a new target 18A0 when BattleCountdown mod 50 = 0 and the robot fights; with a goal the goal is dropped (Goal = 2) if
    /// the robot does not fight, else Control = 10h in the battle and 8 outside. In any other mode the dispatcher 07C2 runs.
    /// Leaves DS:37AA = 4. Called once per battle frame by 0EDE:0009.
    /// </summary>
    // [ORIGINAL] 150F:06E4
    public static void ChooseMoves(Dgroup d, OriginalRandom random) => ChooseMoves(d, random, null);

    /// <summary>
    /// The same, charging the instructions of the original to <paramref name="k"/> (#429): its own and those of 18A0; the
    /// dispatcher 07C2 with its orders is not counted yet (A084).
    /// </summary>
    // [ORIGINAL] 150F:06E4 instruction count: 4 to the loop, 3 per loop test that continues and 2 for the last, 2 for the return;
    // per player 5 for the computer test (+ 1 + 1 for a human), 9 to the mode test; another mode 1 + 1 with the call of 07C2 + 1;
    // mode 0Fh 5 for the goal; with a goal 5 for RobotFights, 5 to drop it, else 6 + 5 (in the battle) or 4, then 3; without
    // one 6, in the battle 5 + 2, else 6 for the countdown (+ 1 + 1), 5 for RobotFights (+ 1 + 1), 1 + 18A0 + 1 + 1
    public static void ChooseMoves(Dgroup d, OriginalRandom random, LogicCost? k)
    {
        k?.Charge(4 + 2 + 2);
        for (d.Set(DgroupLayout.ActivePlayer, (byte)0); d.S8(DgroupLayout.ActivePlayer) < 4;
             d.Set(DgroupLayout.ActivePlayer, unchecked((byte)(d.U8(DgroupLayout.ActivePlayer) + 1))))
        {
            k?.Charge(3 + 5);
            short c = Current(d);
            if (Byte(d, DgroupLayout.IsComputer, c) != 1)
            {
                k?.Charge(1 + 1);
                continue;
            }
            SetByte(d, ControlReader.Bits, c, 0);
            k?.Charge(9);
            if (Byte(d, DgroupLayout.RobotPhaseMode, c) != 0x0F)
            {
                k?.Charge(1 + 1 + 1);
                Dispatch(d, random);
                continue;
            }
            bool inBattle = (Byte(d, TradeLayout.PlayerBits, c) & d.U8(DgroupLayout.BattleAlive)) != 0;
            k?.Charge(5);
            if (Byte(d, Goal, c) != 2)
            {
                k?.Charge(5);
                if (Byte(d, DgroupLayout.RobotFights, c) == 0)
                {
                    k?.Charge(5 + 3);
                    SetByte(d, Goal, c, 2);
                }
                else
                {
                    k?.Charge(6 + (inBattle ? 5 : 4) + 3);
                    SetByte(d, ControlReader.Bits, c, inBattle ? (byte)0x10 : (byte)0x08);
                }
                continue;
            }
            k?.Charge(6);
            if (inBattle)
            {
                k?.Charge(5 + 2);
                SetByte(d, ControlReader.Bits, c, 0x04);
                continue;
            }
            k?.Charge(6);
            if (Int16Math.Mod(d.S16(DgroupLayout.BattleCountdown), 50) != 0)
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(5);
            if (Byte(d, DgroupLayout.RobotFights, c) == 0)
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(1 + 1 + 1);
            ChooseTarget(d, random, k);
        }
    }

    /// <summary>
    /// 150F:07C2 – runs the first order of the current player: 43C6 ≠ FFh → 0844, 37C8 ≠ FFh → 0964, 3480 ≠ FFh → 09CA,
    /// Threat ≠ FFh → 0C60, 48E4 ≠ FFh → 0AB4, 37AB = 1 → 0FD4, else 100B.
    /// </summary>
    // [ORIGINAL] 150F:07C2
    public static void Dispatch(Dgroup d, OriginalRandom random)
    {
        short c = Current(d);
        if (Byte(d, DgroupLayout.Robot43C6, c) != None) FollowOrder43C6(d);
        else if (Byte(d, Order37C8, c) != None) Turn(d);
        else if (Byte(d, Order3480, c) != None) FollowOrder3480(d);
        else if (Byte(d, Threat, c) != None) AnswerThreat(d, random);
        else if (Byte(d, Order48E4, c) != None) FollowOrder48E4(d);
        else if (Byte(d, Order37AB, c) == 1) WaitToFire(d);
        else NewOrder(d, random);
    }

    /// <summary>
    /// 150F:0844 – order 43C6 (x) / 43CA (y): if grid bit 0 is set there, order 3480 = (x, y) with 3CCD = 1 (15F2). Else, unless
    /// the goal is a threat (Goal = 1), from direction d = 2·(RobotDirection / 4) (byte) up to four tries the neighbour cell of
    /// the robot in direction d (DirectionX/Y); grid / 8 = 6 or ≥ 13 means d + 2 (after 7 comes 0) and the next try; the last
    /// cell tried becomes order 3480 with 3CCD = 0. In all cases 43C6 = FFh afterwards.
    /// </summary>
    // [ORIGINAL] 150F:0844
    public static void FollowOrder43C6(Dgroup d)
    {
        short c = Current(d);
        byte x = Byte(d, DgroupLayout.Robot43C6, c), y = Byte(d, Order43CA, c);
        if ((GridAt(d, x, y) & 1) != 0) SetOrder3480(d, x, y, 1);
        else if (Byte(d, Goal, c) != 1)
        {
            byte dir = unchecked((byte)(Int16Math.Div(Word(d, DgroupLayout.RobotDirection, c), 4) << 1));
            byte nx, ny;
            sbyte tries = 0;
            while (true)
            {
                nx = unchecked((byte)(d.U8(At(DgroupLayout.RobotCellX + Int16Math.S(c << 1))) + Byte(d, RobotBattlePreparation.DirectionX, unchecked((sbyte)dir))));
                ny = unchecked((byte)(d.U8(At(DgroupLayout.RobotCellY + Int16Math.S(c << 1))) + Byte(d, RobotBattlePreparation.DirectionY, unchecked((sbyte)dir))));
                byte kind = (byte)(GridAt(d, nx, ny) / 8);
                if (kind != 6 && kind < 0x0D) break;
                dir = unchecked((byte)(dir + 2));
                if (unchecked((sbyte)dir) > 7) dir = 0;
                tries++;
                if (tries > 3) break;
            }
            SetOrder3480(d, nx, ny, 0);
        }
        SetByte(d, DgroupLayout.Robot43C6, c, None);
    }

    /// <summary>
    /// 150F:0964 – order 37C8 (a direction): reached (RobotDirection = 37C8, signed) → 37C8 = FFh; else Control = 2 when the
    /// byte difference RobotDirection − 37C8 (plus 16 if negative) is below 8 (signed), else 1.
    /// </summary>
    // [ORIGINAL] 150F:0964
    public static void Turn(Dgroup d)
    {
        short c = Current(d);
        if (Word(d, DgroupLayout.RobotDirection, c) == unchecked((sbyte)Byte(d, Order37C8, c)))
        {
            SetByte(d, Order37C8, c, None);
            return;
        }
        byte diff = unchecked((byte)(d.U8(At(DgroupLayout.RobotDirection + Int16Math.S(c << 1))) - Byte(d, Order37C8, c)));
        if (unchecked((sbyte)diff) < 0) diff = unchecked((byte)(diff + 0x10));
        SetByte(d, ControlReader.Bits, c, unchecked((sbyte)diff) < 8 ? (byte)2 : (byte)1);
    }

    /// <summary>
    /// 150F:09CA – order 3480 (x) / 3484 (y): while 45C0 ≠ 1 the heading 12CF from the robot cell to it goes to 37C8. With
    /// 45C0 = 1 and 3CCD = 1: grid / 8 there ≠ 0 → 0BB6, else 1629. With 45C0 = 1 and 3CCD ≠ 1: robot not yet on the cell
    /// (word compare with the sign-extended bytes) → Control |= 4, else 1629.
    /// </summary>
    // [ORIGINAL] 150F:09CA
    public static void FollowOrder3480(Dgroup d)
    {
        short c = Current(d);
        byte x = Byte(d, Order3480, c), y = Byte(d, Order3484, c);
        if (Byte(d, DgroupLayout.Robot45C0, c) != 1)
        {
            SetByte(d, Order37C8, c, Heading(d, Word(d, DgroupLayout.RobotCellX, c), Word(d, DgroupLayout.RobotCellY, c), unchecked((sbyte)x), unchecked((sbyte)y)));
            return;
        }
        if (Byte(d, Order3CCD, c) == 1)
        {
            if (GridAt(d, x, y) / 8 != 0) FireIfReady(d);
            else ClearOrder3480(d);
        }
        else if (Word(d, DgroupLayout.RobotCellX, c) != unchecked((sbyte)x) || Word(d, DgroupLayout.RobotCellY, c) != unchecked((sbyte)y)) OrControl(d, c, 0x04);
        else ClearOrder3480(d);
    }

    /// <summary>
    /// 150F:0AB4 – order 48E4 (x) / 48E8 (y): while 45C0 ≠ 1 the heading 12CF to it goes to 37C8. With 45C0 = 1 and 4BA4 = 1:
    /// grid / 8 there ≠ 0 → Control |= 4 and 0BB6, else 15E2. With 45C0 = 1 and 4BA4 ≠ 1: robot not yet on the cell →
    /// Control |= 4, else 15E2.
    /// </summary>
    // [ORIGINAL] 150F:0AB4
    public static void FollowOrder48E4(Dgroup d)
    {
        short c = Current(d);
        byte x = Byte(d, Order48E4, c), y = Byte(d, Order48E8, c);
        if (Byte(d, DgroupLayout.Robot45C0, c) != 1)
        {
            SetByte(d, Order37C8, c, Heading(d, Word(d, DgroupLayout.RobotCellX, c), Word(d, DgroupLayout.RobotCellY, c), unchecked((sbyte)x), unchecked((sbyte)y)));
            return;
        }
        if (Byte(d, Order4BA4, c) == 1)
        {
            if (GridAt(d, x, y) / 8 != 0)
            {
                OrControl(d, c, 0x04);
                FireIfReady(d);
            }
            else ClearOrder48E4(d);
        }
        else if (Word(d, DgroupLayout.RobotCellX, c) != unchecked((sbyte)x) || Word(d, DgroupLayout.RobotCellY, c) != unchecked((sbyte)y)) OrControl(d, c, 0x04);
        else ClearOrder48E4(d);
    }

    /// <summary>150F:0BB6 – Control |= 10h when ShotState, LaserCooldown and the dword Robot3C98 are all 0.</summary>
    // [ORIGINAL] 150F:0BB6
    public static void FireIfReady(Dgroup d)
    {
        short c = Current(d);
        if (Word(d, DgroupLayout.ShotState, c) == 0 && Word(d, DgroupLayout.LaserCooldown, c) == 0 && Dword(d, DgroupLayout.Robot3C98, c) < 1) OrControl(d, c, 0x10);
    }

    /// <summary>150F:0C0B – Control |= 10h when ShotState and LaserCooldown are 0 and the dword Robot3C98 is below 25 (unsigned).</summary>
    // [ORIGINAL] 150F:0C0B
    public static void FireIfClose(Dgroup d)
    {
        short c = Current(d);
        if (Word(d, DgroupLayout.ShotState, c) == 0 && Word(d, DgroupLayout.LaserCooldown, c) == 0 && Dword(d, DgroupLayout.Robot3C98, c) < 0x19) OrControl(d, c, 0x10);
    }

    /// <summary>150F:0C60 – answer to the threat: Goal = 1 → 0DEC, else 0C7E.</summary>
    // [ORIGINAL] 150F:0C60
    public static void AnswerThreat(Dgroup d, OriginalRandom random)
    {
        if (Byte(d, Goal, Current(d)) == 1) ChaseThreat(d);
        else Retaliate(d, random);
    }

    /// <summary>
    /// 150F:0C7E – reaction to the threat t without the goal "answer": t much stronger (BattleLevel[t] &gt; BattleLevel[c] + 1)
    /// → 0C0B with ammunition (Robot376E[4c] ≠ 0), else give up (0DCC). BattleLevel[t] ≥ 4 with ammunition → 0C0B. Otherwise
    /// the counter Alerted[c] drops by 1; still positive → 0BB6. At 0 or below: 4BBA[c] is taken and set FFh; 4BBA was 0 and
    /// random(2) = 0, or t is still in mode 0Fh → give up (0DCC); else 37C8 = heading 12CF from c to t (pixel positions / 10)
    /// and Alerted = 1, or 0Ah when no turn is needed.
    /// </summary>
    // [ORIGINAL] 150F:0C7E
    public static void Retaliate(Dgroup d, OriginalRandom random)
    {
        short c = Current(d);
        byte t = Byte(d, Threat, c);
        short tq = unchecked((sbyte)t);
        ushort ammunition = d.U16(At(DgroupLayout.Robot376E + Int16Math.S(c << 2)));
        if (d.S8(At(BattleLevelOf(tq))) > d.S8(At(BattleLevelOf(c))) + 1)
        {
            if (ammunition != 0) FireIfClose(d);
            else GiveUpThreat(d);
            return;
        }
        if (d.S8(At(BattleLevelOf(tq))) >= 4 && ammunition != 0)
        {
            FireIfClose(d);
            return;
        }
        byte counter = unchecked((byte)(Byte(d, Alerted, c) - 1));
        SetByte(d, Alerted, c, counter);
        if (unchecked((sbyte)counter) > 0)
        {
            FireIfReady(d);
            return;
        }
        byte order = Byte(d, DgroupLayout.Robot4BBA, c);
        SetByte(d, DgroupLayout.Robot4BBA, c, None);
        if ((order == 0 && random.Next(2) == 0) || Byte(d, DgroupLayout.RobotPhaseMode, tq) == 0x0F)
        {
            GiveUpThreat(d);
            return;
        }
        byte heading = HeadingToPlayer(d, c, tq);
        SetByte(d, Order37C8, c, heading);
        SetByte(d, Alerted, c, heading != None ? (byte)1 : (byte)0x0A);
    }

    private static byte HeadingToPlayer(Dgroup d, short c, short t) =>
        Heading(d, Int16Math.Div(Word(d, DgroupLayout.RobotX10, c), 10), Int16Math.Div(Word(d, DgroupLayout.RobotY10, c), 10),
            Int16Math.Div(Word(d, DgroupLayout.RobotX10, t), 10), Int16Math.Div(Word(d, DgroupLayout.RobotY10, t), 10));

    /// <summary>150F:0DCC – give up the threat: 1629, then 37C8 = FFh and Threat = FFh.</summary>
    // [ORIGINAL] 150F:0DCC
    public static void GiveUpThreat(Dgroup d)
    {
        ClearOrder3480(d);
        short c = Current(d);
        SetByte(d, Order37C8, c, None);
        SetByte(d, Threat, c, None);
    }

    /// <summary>
    /// 150F:0DEC – chase of the threat t with the goal "answer": t not aimed at c (RobotIndex[t] ≠ DS:37AA) → 0FA3 first (the rest
    /// still uses t). t much stronger → 0C0B with ammunition, else 0FA3. Rank[c] = 0 with ammunition → 0C0B. Otherwise the
    /// counter Alerted[c] drops by 1; still positive: ThreatFire → 0BB6, ThreatMove → Control |= 4. At 0 or below: ThreatFire =
    /// (1644 at t's pixel position = 1 and 4BBA[c] ≠ 0), ThreatMove = not ThreatFire, 37C8 = heading 12CF from c to t, Alerted
    /// = 1, or 0Ah when no turn is needed.
    /// </summary>
    // [ORIGINAL] 150F:0DEC
    public static void ChaseThreat(Dgroup d)
    {
        short c = Current(d);
        byte t = Byte(d, Threat, c);
        short tq = unchecked((sbyte)t);
        ushort ammunition = d.U16(At(DgroupLayout.Robot376E + Int16Math.S(c << 2)));
        if (Byte(d, DgroupLayout.RobotIndex, tq) != d.U8(DgroupLayout.ActivePlayer)) DropGoal(d);
        if (d.S8(At(BattleLevelOf(tq))) > d.S8(At(BattleLevelOf(c))) + 1)
        {
            if (ammunition != 0) FireIfClose(d);
            else DropGoal(d);
            return;
        }
        if (Byte(d, DgroupLayout.Rank, c) == 0 && ammunition != 0)
        {
            FireIfClose(d);
            return;
        }
        byte counter = unchecked((byte)(Byte(d, Alerted, c) - 1));
        SetByte(d, Alerted, c, counter);
        if (unchecked((sbyte)counter) > 0)
        {
            if (Byte(d, ThreatFire, c) != 0) FireIfReady(d);
            if (Byte(d, ThreatMove, c) != 0) OrControl(d, c, 0x04);
            return;
        }
        bool fire = InRange(d, Word(d, DgroupLayout.RobotX10, tq), Word(d, DgroupLayout.RobotY10, tq)) == 1 && Byte(d, DgroupLayout.Robot4BBA, c) != 0;
        SetByte(d, ThreatFire, c, fire ? (byte)1 : (byte)0);
        SetByte(d, ThreatMove, c, Byte(d, ThreatFire, c) == 0 ? (byte)1 : (byte)0);
        SetByte(d, Order37C8, c, HeadingToPlayer(d, c, tq));
        SetByte(d, Alerted, c, Byte(d, Order37C8, c) == None ? (byte)0x0A : (byte)1);
    }

    /// <summary>150F:0FA3 – drop the goal: Goal = 0, AttackTarget, Threat and 4BBA = FFh.</summary>
    // [ORIGINAL] 150F:0FA3
    public static void DropGoal(Dgroup d)
    {
        short c = Current(d);
        SetByte(d, Goal, c, 0);
        SetByte(d, AttackTarget, c, None);
        SetByte(d, Threat, c, None);
        SetByte(d, DgroupLayout.Robot4BBA, c, None);
    }

    /// <summary>150F:0FD4 – order 37AB: dword Robot3C98 below 50 (unsigned) → Control = 10h, else 37AB = 0.</summary>
    // [ORIGINAL] 150F:0FD4
    public static void WaitToFire(Dgroup d)
    {
        short c = Current(d);
        if (Dword(d, DgroupLayout.Robot3C98, c) < 0x32) SetByte(d, ControlReader.Bits, c, 0x10);
        else SetByte(d, Order37AB, c, 0);
    }

    /// <summary>
    /// 150F:100B – new order without one pending. Plan cell (x, y) = ((RobotCellX − 1) / 3, (RobotCellY − 1) / 3) (signed, bytes),
    /// corner k = 13C6(x, y). Without an attack target: in the own corner (k = DS:37AA) with Goal = 2 the robot goes to its start
    /// cell (15AB with flag 0), or fires when it stands there and Robot3C98 &lt; 50 (Control = 10h); with another goal 000B(c)
    /// and 18A0. Outside the own corner the step s = 0406(x, y, DS:37AA). With an attack target a: in a's corner 140E ends it when
    /// it returns 1; else s = 0406(x, y, a). Then direction e = 11E9(x, y, s), (x, y) += DirectionX/Y[e]; a hole in the plan
    /// there (Plan[8x + y] = 0) gives 37C8 = 2s and 37AB = 1, else 15AB(3x + 2, 3y + 2, 0).
    /// </summary>
    // [ORIGINAL] 150F:100B
    public static void NewOrder(Dgroup d, OriginalRandom random)
    {
        short c = Current(d);
        byte x = unchecked((byte)Int16Math.Div(Int16Math.S(Word(d, DgroupLayout.RobotCellX, c) - 1), 3));
        byte y = unchecked((byte)Int16Math.Div(Int16Math.S(Word(d, DgroupLayout.RobotCellY, c) - 1), 3));
        byte corner = Corner(x, y);
        byte target = Byte(d, AttackTarget, c);
        byte steps;
        if (target == None)
        {
            if (corner == d.U8(DgroupLayout.ActivePlayer))
            {
                if (Byte(d, Goal, c) == 2)
                {
                    byte sx = Byte(d, BattleFieldLayout.StartX, c), sy = Byte(d, BattleFieldLayout.StartY, c);
                    if (Word(d, DgroupLayout.RobotCellX, c) == sx && Word(d, DgroupLayout.RobotCellY, c) == sy)
                    {
                        if (Dword(d, DgroupLayout.Robot3C98, c) < 0x32) SetByte(d, ControlReader.Bits, c, 0x10);
                    }
                    else SetOrder48E4(d, sx, sy, 0);
                }
                else
                {
                    ResetOrders(d, c);
                    ChooseTarget(d, random);
                }
                return;
            }
            steps = RobotBattlePreparation.Steps(d, x, y, d.U8(DgroupLayout.ActivePlayer));
        }
        else
        {
            if (corner == target && ApproachTarget(d) == 1) return;
            steps = RobotBattlePreparation.Steps(d, x, y, target);
        }
        byte e = Step(d, random, x, y, steps);
        x = unchecked((byte)(x + Byte(d, RobotBattlePreparation.DirectionX, unchecked((sbyte)e))));
        y = unchecked((byte)(y + Byte(d, RobotBattlePreparation.DirectionY, unchecked((sbyte)e))));
        if (d.U8(At(BattleFieldLayout.Plan + Int16Math.S(unchecked((sbyte)x) << 3) + unchecked((sbyte)y))) == 0)
        {
            SetByte(d, Order37C8, c, unchecked((byte)(steps << 1)));
            SetByte(d, Order37AB, c, 1);
        }
        else SetOrder48E4(d, unchecked((byte)(unchecked((sbyte)x) * 3 + 2)), unchecked((byte)(unchecked((sbyte)y) * 3 + 2)), 0);
    }

    /// <summary>
    /// 150F:11E9(x, y, s) – direction of the next plan step (AL). s = 8 (no way, the robot is in the start cell of the fill):
    /// k = (RobotCellX − 1) mod 3 + 3·((RobotCellY − 1) mod 3) (signed remainders, byte sum), minus 1 above 4, gives
    /// CellDirection[k]. Otherwise s, unless random(4) = 0: then k = s + random(2) − 1 (8 → 0, −1 → 7); the neighbour plan
    /// cell (x, y) + DirectionX/Y[k] inside 0…7 and solid (Plan ≠ 0) gives k, else s.
    /// </summary>
    // [ORIGINAL] 150F:11E9
    public static byte Step(Dgroup d, OriginalRandom random, byte x, byte y, byte s)
    {
        short c = Current(d);
        if (s == 8)
        {
            short rx = Int16Math.Mod(Int16Math.S(Word(d, DgroupLayout.RobotCellX, c) - 1), 3);
            short ry = Int16Math.Mod(Int16Math.S(Word(d, DgroupLayout.RobotCellY, c) - 1), 3);
            byte k = unchecked((byte)(rx + ry * 3));
            if (unchecked((sbyte)k) > 4) k--;
            return Byte(d, CellDirection, unchecked((sbyte)k));
        }
        if (random.Next(4) != 0) return s;
        byte turn = unchecked((byte)(s + random.Next(2) - 1));
        if (unchecked((sbyte)turn) > 7) turn = 0;
        else if (unchecked((sbyte)turn) < 0) turn = 7;
        sbyte nx = unchecked((sbyte)(x + Byte(d, RobotBattlePreparation.DirectionX, unchecked((sbyte)turn))));
        sbyte ny = unchecked((sbyte)(y + Byte(d, RobotBattlePreparation.DirectionY, unchecked((sbyte)turn))));
        if (nx < 0 || nx > 7 || ny < 0 || ny > 7) return s;
        if (d.U8(At(BattleFieldLayout.Plan + (nx << 3) + ny)) == 0) return s;
        return turn;
    }

    /// <summary>
    /// 150F:12CF(x0, y0, x1, y1) – heading from (x0, y0) to (x1, y1) as a direction 0…0Fh (AL), or FFh when the points are equal
    /// or the robot already faces it. Sets 45C0[c] = 1 first. Octant index: +1 for x1 &gt; x0, +2 for y1 &gt; y0, +4 when |dy| &gt;
    /// |dx|; slope q = (short)(1000·minor) / major (signed); HeadingBase of the octant, plus HeadingStep for q &gt; 250 and once
    /// more for q &gt; 750; 16 becomes 0.
    /// </summary>
    // [ORIGINAL] 150F:12CF
    public static byte Heading(Dgroup d, short x0, short y0, short x1, short y1)
    {
        short c = Current(d);
        SetByte(d, DgroupLayout.Robot45C0, c, 1);
        if (x1 == x0 && y1 == y0) return None;
        short dx, dy;
        int octant;
        if (x1 > x0) { dx = Int16Math.S(x1 - x0); octant = 1; }
        else { dx = Int16Math.S(x0 - x1); octant = 0; }
        if (y1 > y0) { dy = Int16Math.S(y1 - y0); octant += 2; }
        else dy = Int16Math.S(y0 - y1);
        short slope;
        if (dy > dx)
        {
            slope = Int16Math.Div(Int16Math.S(dx * 1000), dy);
            octant += 4;
        }
        else slope = Int16Math.Div(Int16Math.S(dy * 1000), dx);
        short dir = d.S8(At(HeadingBase + octant));
        short step = d.S8(At(HeadingStep + octant));
        if (slope > 0xFA) dir = Int16Math.S(dir + step);
        if (slope > 0x2EE) dir = Int16Math.S(dir + step);
        if (dir == 0x10) dir = 0;
        if (Word(d, DgroupLayout.RobotDirection, c) == dir) return None;
        return unchecked((byte)dir);
    }

    /// <summary>150F:13C6(x, y) – corner of plan cell (x, y) (signed bytes): x ≥ 6: y ≥ 6 → 2, y ≤ 1 → 1; x ≤ 1: y ≥ 6 → 3, y ≤ 1 → 0; else FFh.</summary>
    // [ORIGINAL] 150F:13C6
    public static byte Corner(byte x, byte y)
    {
        sbyte sx = unchecked((sbyte)x), sy = unchecked((sbyte)y);
        if (sx >= 6) return sy >= 6 ? (byte)2 : sy <= 1 ? (byte)1 : None;
        if (sx <= 1) return sy >= 6 ? (byte)3 : sy <= 1 ? (byte)0 : None;
        return None;
    }

    /// <summary>
    /// 150F:140E – in the corner of the attack target a: the nearest marker of a (MarkerX/Y[7a + i], i = 0…6, not FFh) by the
    /// byte distance |dx| + |dy| from the robot cell (low bytes; a smaller sum replaces, start 100); if a's corner cell
    /// (CornerCellX/Y[a], low bytes) is not farther, order 48E4 = corner cell with flag 1 (15AB) and 1; else order 48E4 = the
    /// marker with flag 1 and 1, or 0 when a has no marker.
    /// </summary>
    // [ORIGINAL] 150F:140E
    public static byte ApproachTarget(Dgroup d)
    {
        short c = Current(d);
        sbyte best = 100, bestMarker = -1;
        short a = unchecked((sbyte)Byte(d, AttackTarget, c));
        byte cx = d.U8(At(DgroupLayout.RobotCellX + Int16Math.S(c << 1))), cy = d.U8(At(DgroupLayout.RobotCellY + Int16Math.S(c << 1)));
        int a7 = Int16Math.S(a * 7);
        for (sbyte i = 0; i < 7; i++)
        {
            byte mx = d.U8(At(LineupLayout.MarkerX + a7 + i));
            if (mx == None) continue;
            sbyte ex = Distance(mx, cx), ey = Distance(d.U8(At(LineupLayout.MarkerY + a7 + i)), cy);
            if (ex + ey < best)
            {
                best = unchecked((sbyte)(ex + ey));
                bestMarker = i;
            }
        }
        byte kx = d.U8(At(CornerCellX + Int16Math.S(a << 1))), ky = d.U8(At(CornerCellY + Int16Math.S(a << 1)));
        if (Distance(kx, cx) + Distance(ky, cy) <= best)
        {
            SetOrder48E4(d, kx, ky, 1);
            return 1;
        }
        if (bestMarker != -1)
        {
            SetOrder48E4(d, d.U8(At(LineupLayout.MarkerX + a7 + bestMarker)), d.U8(At(LineupLayout.MarkerY + a7 + bestMarker)), 1);
            return 1;
        }
        return 0;
    }

    /// <summary>|a − b| as the original's byte: difference, negated when negative (80h stays −128).</summary>
    private static sbyte Distance(byte a, byte b)
    {
        sbyte v = unchecked((sbyte)(a - b));
        return v < 0 ? unchecked((sbyte)-v) : v;
    }

    /// <summary>150F:15AB(x, y, flag) – order 48E4 = x, 48E8 = y, 45C0 = 0, 4BA4 = flag.</summary>
    // [ORIGINAL] 150F:15AB
    public static void SetOrder48E4(Dgroup d, byte x, byte y, byte flag)
    {
        short c = Current(d);
        SetByte(d, Order48E4, c, x);
        SetByte(d, Order48E8, c, y);
        SetByte(d, DgroupLayout.Robot45C0, c, 0);
        SetByte(d, Order4BA4, c, flag);
    }

    /// <summary>150F:15E2 – 48E4 = FFh.</summary>
    // [ORIGINAL] 150F:15E2
    public static void ClearOrder48E4(Dgroup d) => SetByte(d, Order48E4, Current(d), None);

    /// <summary>150F:15F2(x, y, flag) – order 3480 = x, 3484 = y, 45C0 = 0, 3CCD = flag.</summary>
    // [ORIGINAL] 150F:15F2
    public static void SetOrder3480(Dgroup d, byte x, byte y, byte flag)
    {
        short c = Current(d);
        SetByte(d, Order3480, c, x);
        SetByte(d, Order3484, c, y);
        SetByte(d, DgroupLayout.Robot45C0, c, 0);
        SetByte(d, Order3CCD, c, flag);
    }

    /// <summary>150F:1629 – 3480 = FFh, 45C0 = 0.</summary>
    // [ORIGINAL] 150F:1629
    public static void ClearOrder3480(Dgroup d)
    {
        short c = Current(d);
        SetByte(d, Order3480, c, None);
        SetByte(d, DgroupLayout.Robot45C0, c, 0);
    }

    /// <summary>
    /// 150F:1644(x, y) – whether the pixel position (x, y) (tenths) is within the weapon reach of c (AL 1/0): with the facing f
    /// (low byte of RobotDirection), r = (byte)(RangeByDirection[f mod 4] · (part 3 of c / 10 + 1)), the end point (x0 +
    /// DirectionStepX[f]·r, y0 + DirectionStepY[f]·r) from the robot (RobotX10/Y10); x beyond x0 must be within end + 40, x not
    /// beyond x0 not below end − 40, the same for y (16-bit signed).
    /// </summary>
    // [ORIGINAL] 150F:1644
    public static byte InRange(Dgroup d, short x, short y)
    {
        short c = Current(d);
        short x0 = Word(d, DgroupLayout.RobotX10, c), y0 = Word(d, DgroupLayout.RobotY10, c);
        sbyte facing = d.S8(At(DgroupLayout.RobotDirection + Int16Math.S(c << 1)));
        short range = Byte(d, RangeByDirection, Int16Math.Mod(facing, 4));
        short part = Int16Math.S(d.U8(At(DgroupLayout.RobotParts + 3 + Int16Math.S(c * 6))) / 10 + 1);
        sbyte reach = unchecked((sbyte)(range * part));
        short ex = Int16Math.S(x0 + d.S8(At(DirectionStepX + facing)) * reach);
        short ey = Int16Math.S(y0 + d.S8(At(DirectionStepY + facing)) * reach);
        if (x > x0) { if (Int16Math.S(ex + 0x28) < x) return 0; }
        else if (Int16Math.S(ex - 0x28) > x) return 0;
        if (y > y0) { if (Int16Math.S(ey + 0x28) < y) return 0; }
        else if (Int16Math.S(ey - 0x28) > y) return 0;
        return 1;
    }
}
