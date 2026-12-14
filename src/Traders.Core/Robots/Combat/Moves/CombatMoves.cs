using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Purchase;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Traders.Core.Trade;
using L = Traders.Core.State.DgroupLayout;
using M = Traders.Core.Robots.Combat.Moves.CombatMovesLayout;

namespace Traders.Core.Robots.Combat.Moves;

/// <summary>
/// The move of one player in the robot battle, segment 0EDE plus 1E7E:09FD (R11 lane zug, part 2; finding
/// docs/routines/0EDE_016D_zug.md): 0224 for a robot waiting at the start (mode 0Fh), 016D for a robot in the field (mode 10h)
/// with damage (16D2), turning (0623/06B0), stepping (073E/091F), firing (1CD1/0548/0A37) and the field action (09EA,
/// 1E7E:09FD). All work on the current player p = DS:37AA (signed byte, read anew at every access as in the original: 0EDE:1851
/// with p = 4 overwrites it), draw nothing themselves and show no frame: drawing and sound requests go to the command list in
/// the original's order. Random draws only through 0EDE:16D2 (one) and the sparks 0EDE:1FC3 (two each). Index arithmetic is
/// 16-bit as in the original.
/// </summary>
public static class CombatMoves
{
    /// <summary>Hold counter values of 1CD1 at which the robot shows pose 1 (rocket ready) and pose 2 (field action ready).</summary>
    private const uint PoseRocket = M.RocketHold, PoseAction = M.ActionHold;

    private static short P(Dgroup d) => d.S8(L.ActivePlayer);

    private static int At(int table, int offset) => Int16Math.U(table + Int16Math.S(offset));

    private static int Word(int table, short p) => At(table, Int16Math.S(p << 1));

    private static int Dword(int table, short p) => At(table, Int16Math.S(p << 2));

    /// <summary>Part byte <paramref name="k"/> of player p: DS:43CE + 6p + k (imul and sums 16-bit).</summary>
    private static int Part(short p, int k) => At(L.RobotParts, Int16Math.S(Int16Math.S(p * L.RobotPartCount) + k));

    private static int Object(short obj, int field) => At(L.ObjectRecords + field, Int16Math.S(obj * L.ObjectStride));

    private static void Sound(IList<CombatCommand> commands, ushort a, ushort effect) =>
        commands.Add(new CombatCommand(CombatCommandKind.Sound, a, effect));

    /// <summary>A sound call 21A7:0054 with its body (#429; the arguments and the stack fix-up are the caller's).</summary>
    private static void Sound(Dgroup d, IList<CombatCommand> commands, ushort a, ushort effect, LogicCost? k)
    {
        k?.ChargeSound(Traders.Core.Sound.SoundCost.Effect(d));
        Sound(commands, a, effect);
    }

    /// <summary>
    /// 0EDE:016D – move of a robot in the field (mode 10h): the panel countdown <c>Robot2C26[p]</c> (word, unsigned) is
    /// counted down while not 0 and the panel redrawn (1DB2) when it reaches 0; pending damage (<c>Robot37A6[p]</c> &gt; 0,
    /// signed) is applied (16D2); right before left turns (06B0/0623), up before down steps (073E(1)/073E(−1)); with the fire
    /// key held the hold counter runs (1CD1), else the fire key's release is handled (0548).
    /// </summary>
    // [ORIGINAL] 0EDE:016D
    // [ORIGINAL] 0EDE:016D instruction count: 8 for the panel countdown, 15 to count it down, 1 with the call of 1DB2 at 0; 5 for
    // the damage (+ 1 with the call of 16D2); 5 for right, 1 with the call of 06B0 and 1, else 5 for left (+ 1 with the call of
    // 0623); 5 for up, 3 with the call of 073E(1) and 2, else 5 for down (+ 3 with the call of 073E(−1) and 1); 5 for fire, 1
    // with the call of 1CD1 and 1, else 1 with the call of 0548; 2 for the return
    public static void FieldMove(Dgroup d, OriginalRandom random, IList<CombatCommand> commands, LogicCost? k = null)
    {
        int panel = Word(L.Robot2C26, P(d));
        k?.Charge(8 + 5 + 5 + 5 + 5 + 2);
        if (d.U16(panel) != 0)
        {
            ushort left = Int16Math.U(d.U16(panel) - 1);
            d.Set(Word(L.Robot2C26, P(d)), left);
            k?.Charge(15);
            if (left == 0)
            {
                k?.Charge(1);
                CombatHelpers.DrawPanel(d, commands, k);
            }
        }
        if (d.S8(At(L.Robot37A6, P(d))) > 0)
        {
            k?.Charge(1);
            Damage(d, random, commands, k);
        }
        if (d.U8(At(ControlReader.FlagRight, P(d))) != 0)
        {
            k?.Charge(1 + 1);
            TurnRight(d, random, commands, k);
        }
        else
        {
            k?.Charge(5);
            if (d.U8(At(ControlReader.FlagLeft, P(d))) != 0)
            {
                k?.Charge(1);
                TurnLeft(d, random, commands, k);
            }
        }
        if (d.U8(At(ControlReader.FlagUp, P(d))) != 0)
        {
            k?.Charge(3 + 2);
            Step(d, random, 1, commands, k);
        }
        else
        {
            k?.Charge(5);
            if (d.U8(At(ControlReader.FlagDown, P(d))) != 0)
            {
                k?.Charge(3 + 1);
                Step(d, random, -1, commands, k);
            }
        }
        if (d.U8(At(ControlReader.FlagFire, P(d))) != 0)
        {
            k?.Charge(1 + 1);
            HoldFire(d, k);
        }
        else
        {
            k?.Charge(1);
            ReleaseFire(d, commands, k);
        }
    }

    /// <summary>
    /// 0EDE:0224 – a robot waiting at the start (mode 0Fh), every player: the option frame blinks (0535:0AE1(3Ch)). While
    /// the robot's bit <c>PlayerBits[p]</c> is set in <c>BattleAlive</c>: fire with <c>RobotFights[p]</c> = 1 lights the frame
    /// (0535:0B3F(0)), sets mode 10h, places and shows the robot (225F) and, for a human only, sets the fire delay
    /// <c>FireDelay[p]</c> (dword) to 3E8h; otherwise up clears the panel (0535:095C), writes the text at DS:382C into it
    /// (0A69:0090) and clears the bit. Without the bit, down redraws the panel (1DB2) and sets the bit again.
    /// </summary>
    // [ORIGINAL] 0EDE:0224
    // [ORIGINAL] 0EDE:0224 instruction count: 5 with the call of 0535:0AE1, 7 to the bit test, 2 for the return; with the bit 5
    // for fire, 5 for RobotFights, then 3 with the call of 0535:0B3F(0), 6 with the call of 225F, 5 for the human test (+ 7),
    // 1 + 1; else 5 for up, with up 1 with the call of 0535:095C, 23 with the call of 0A69:0090, 9 after it; 1; without the bit
    // 1 + 5 for down, with down 1 with the call of 1DB2 and 5
    public static void WaitMove(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        var panel = new PanelCommands(commands, k);
        k?.Charge(5 + 7 + 2);
        Lineup.Lineup.BlinkStep(d, panel, 0x3C);
        if ((d.U8(At(TradeLayout.PlayerBits, P(d))) & d.U8(L.BattleAlive)) != 0)
        {
            k?.Charge(5);
            bool fire = d.U8(At(ControlReader.FlagFire, P(d))) != 0;
            if (fire) k?.Charge(5);
            if (fire && d.U8(At(L.RobotFights, P(d))) == 1)
            {
                k?.Charge(3 + Lineup.Lineup.OptionFrameCost(0) + 6 + 5 + 1 + 1);
                Lineup.Lineup.OptionFrame(d, panel, 0);
                d.Set(At(L.RobotPhaseMode, P(d)), (byte)0x10);
                ShowRobot(d, commands, k);
                if (d.U8(At(L.IsComputer, P(d))) == 0)
                {
                    k?.Charge(7);
                    d.Set(Dword(L.FireDelay, P(d)), (ushort)0x03E8);
                    d.Set(Dword(L.FireDelay + 2, P(d)), (ushort)0);
                }
            }
            else
            {
                k?.Charge(5 + 1);
                if (d.U8(At(ControlReader.FlagUp, P(d))) != 0)
                {
                    k?.Charge(1 + Lineup.Lineup.ClearPanelCost + 23 + 9);
                    Lineup.Lineup.ClearPanel(d, panel);
                    short p = P(d);
                    ushort x = Int16Math.U(d.S16(Word(LineupLayout.PanelX, p)) + 8);
                    ushort y = Int16Math.U(d.S16(Word(LineupLayout.PanelY, p)) + 0x27);
                    commands.Add(new CombatCommand(CombatCommandKind.Text, x, y, 0x2C, d.U16(M.LeaveText), d.U16(M.LeaveText + 2), 1,
                        0x0B));
                    byte keep = unchecked((byte)(0xFF - d.U8(At(TradeLayout.PlayerBits, P(d)))));
                    d.Set(L.BattleAlive, (byte)(d.U8(L.BattleAlive) & keep));
                }
            }
        }
        else
        {
            k?.Charge(1 + 5);
            if (d.U8(At(ControlReader.FlagDown, P(d))) != 0)
            {
                k?.Charge(1 + 5);
                CombatHelpers.DrawPanel(d, commands, k);
                d.Set(L.BattleAlive, (byte)(d.U8(L.BattleAlive) | d.U8(At(TradeLayout.PlayerBits, P(d)))));
            }
        }
    }

    /// <summary>
    /// 0EDE:16D2 – pending damage, only when <c>BattleCountdown</c> mod 6 = 0 (signed idiv): <c>HitFlash[p]</c> − 1; while
    /// that is not 0 only the frame (22CF). Otherwise one draw <c>random(5)</c> picks the part before the first one looked
    /// at; up to six parts in turn (k + 1, 5 → 0): a part of 10 or more takes min(<c>Robot37A6[p]</c> (signed), part) off
    /// both; if the pair's level (1C68:0B02) changed and <c>Robot2C26[p]</c> = 0 its bar is drawn (1DCF), then the part's
    /// mark (1DFF); the loop ends when <c>Robot37A6[p]</c> ≤ 0 (signed). Then the battle level (150F:1B56); without any part
    /// left (0EDE:1826) the wreck (1F78) and back to the start (1851), else the frame (22CF).
    /// </summary>
    // [ORIGINAL] 0EDE:16D2
    // [ORIGINAL] 0EDE:16D2 instruction count: 11 to the countdown test (+ 1 to leave), 13 for the flash, 1 with the call of 22CF
    // and 1 while it lasts; 3 + random(5) + 3; per pass 5 (+ 1 for the wrap) and 5 for the counter (+ 1 to leave after six),
    // 10 for the part (+ 1 below 10), else 6 with the call of 1C68:0B02 (38), 9, 1 or 6 for the amount, 27 with the second
    // call, 3, 6 for the panel countdown when the level changed, 6 with the call of 1DCF and 1, 2 with the call of 1DFF and 1;
    // 5 for the pending damage (+ 1 to go on); 1 with the call of 150F:1B56, 1 with the call of 1826, 2; without parts 1 with
    // the call of 1F78, 1 with the call of 1851 and 1, else 1 with the call of 22CF; 5 for the return
    public static void Damage(Dgroup d, OriginalRandom random, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(11 + 5);
        if (Int16Math.Mod(d.S16(L.BattleCountdown), 6) != 0)
        {
            k?.Charge(1);
            return;
        }
        byte flash = unchecked((byte)(d.U8(At(L.HitFlash, P(d))) + 0xFF));
        d.Set(At(L.HitFlash, P(d)), flash);
        k?.Charge(13);
        if (flash != 0)
        {
            k?.Charge(1 + 1);
            CombatHelpers.UpdateRobotFrame(d, k);
            return;
        }
        if (k is not null) k.Charge(3 + OriginalRandom.Cost(random.Seed, 5) + 3);
        short si = random.Next(5);
        short di;
        for (di = 1; di <= 6; di++)
        {
            si = Int16Math.S(si + 1);
            k?.Charge(5 + 5 + 10 + 5);
            if (si > 5)
            {
                k?.Charge(1);
                si = 0;
            }
            short part = d.U8(Part(P(d), si));
            if (part >= 10)
            {
                short pair = Int16Math.Div(si, 2);
                short level = RobotHelpers.PartPairAverage(d, pair);
                short pending = d.S8(At(L.Robot37A6, P(d)));
                k?.Charge(6 + RobotHelpers.PartPairAverageCost + 9 + (pending > part ? 1 : 6) + 27 + RobotHelpers.PartPairAverageCost + 3
                    + 2 + 1);
                short taken = pending > part ? part : pending;
                part = Int16Math.S(part - taken);
                d.Set(At(L.Robot37A6, P(d)), unchecked((byte)(d.U8(At(L.Robot37A6, P(d))) - (byte)taken)));
                d.Set(Part(P(d), si), unchecked((byte)part));
                if (RobotHelpers.PartPairAverage(d, pair) != level)
                {
                    k?.Charge(6);
                    if (d.U16(Word(L.Robot2C26, P(d))) == 0)
                    {
                        k?.Charge(6 + 1);
                        CombatHelpers.DrawPartBar(d, pair, commands, k);
                    }
                }
                CombatHelpers.DrawPartMark(d, si, commands, k);
            }
            else k?.Charge(1);
            if (d.S8(At(L.Robot37A6, P(d))) <= 0) break;
            k?.Charge(1);
        }
        if (di > 6) k?.Charge(5 + (si + 1 > 5 ? 1 : 0) + 5 + 1);
        k?.Charge(1 + CombatHelpers.BattleLevelCost(d) + 1 + CombatHelpers.HasNoPartsCost(d) + 2);
        RobotHelpers.UpdateBattleLevel(d);
        if (RobotReadiness.HasNoParts(d))
        {
            k?.Charge(1 + 1 + 1);
            Wreck(d, commands, k);
            CombatHelpers.ResetRobot(d, k);
        }
        else
        {
            k?.Charge(1);
            CombatHelpers.UpdateRobotFrame(d, k);
        }
    }

    /// <summary>
    /// 0EDE:0623 – turn left: <c>BattleMoved</c> = 1; <c>TurnLeftTimer[p]</c> − 1; at 0 the direction − 1 (below 0 → 0Fh),
    /// frame (22CF), sparks (1FC3) and the timer reloaded from <c>TurnDelays[part 4 / 10]</c>.
    /// </summary>
    // [ORIGINAL] 0EDE:0623
    public static void TurnLeft(Dgroup d, OriginalRandom random, IList<CombatCommand> commands, LogicCost? k = null) =>
        Turn(d, random, commands, M.TurnLeftTimer, -1, k);

    /// <summary>0EDE:06B0 – turn right: as 0623 with <c>TurnRightTimer</c>, direction + 1 (above 0Fh → 0).</summary>
    // [ORIGINAL] 0EDE:06B0
    public static void TurnRight(Dgroup d, OriginalRandom random, IList<CombatCommand> commands, LogicCost? k = null) =>
        Turn(d, random, commands, M.TurnRightTimer, 1, k);

    // [ORIGINAL] 0EDE:0623 instruction count (06B0 the same): 18 for the timer, 2 for the return; at 0 15 for the direction (+ 5
    // for the wrap), 1 with the call of 22CF, 1 with the call of 1FC3, 20 to reload the timer
    private static void Turn(Dgroup d, OriginalRandom random, IList<CombatCommand> commands, int timer, short way, LogicCost? k)
    {
        k?.Charge(18 + 2);
        d.Set(L.BattleMoved, (byte)1);
        short left = Int16Math.S(d.S16(Word(timer, P(d))) - 1);
        d.Set(Word(timer, P(d)), left);
        if (left != 0) return;
        short dir = Int16Math.S(d.S16(Word(L.RobotDirection, P(d))) + way);
        d.Set(Word(L.RobotDirection, P(d)), dir);
        k?.Charge(15 + 1 + 1 + 20);
        if (way < 0 ? dir < 0 : dir > 0x0F)
        {
            k?.Charge(5);
            d.Set(Word(L.RobotDirection, P(d)), (short)(way < 0 ? 0x0F : 0));
        }
        CombatHelpers.UpdateRobotFrame(d, k);
        CombatHelpers.Sparks(d, random, commands, k);
        short tenth = Int16Math.Div(d.U8(Part(P(d), 4)), 10);
        d.Set(Word(timer, P(d)), d.S16(At(M.TurnDelays, Int16Math.S(tenth << 1))));
    }

    /// <summary>
    /// 0EDE:073E(way) – step forward (way = 1) or back (way = FFh, as signed byte −1): <c>BattleMoved</c> = 1;
    /// <c>MoveTimer[p]</c> − 1, nothing more unless it reaches 0. Then the timer = <c>MoveFactor[dir mod 4]</c> ·
    /// <c>MoveSpeed[part 5 / 10]</c> (doubled backwards); the new position (tenths) = position + <c>StepX/StepY[dir]</c> · way,
    /// its cell ((x/10 − 32h)/8, (y/10 + 9)/8, signed idiv). A new cell is entered only if 091F allows it (with its quadrant
    /// 09C3): then cell, <c>RobotIndex[p]</c> = quadrant, <c>Robot45C0[p]</c> = 0, <c>Robot4BBA[p]</c> = FFh; if refused, the cell
    /// goes to <c>Robot43C6/Robot43CA[p]</c> (bytes) and the robot stays. Else the position is taken, sparks (1FC3) and the
    /// object placed (2284).
    /// </summary>
    // [ORIGINAL] 0EDE:073E
    // [ORIGINAL] 0EDE:073E instruction count: 21 for the timer, 1 to leave, 5 for the return; 38 for the new timer (+ 13 backwards),
    // 59 to the x cell test, 7 for the y cell, 1 for the jump on the same cell; a new cell 3 with the call of 09C3, 10 with the
    // call of 091F, 3 after it, refused 11, else 25; 12 with the call of 1FC3, 1 with the call of 2284
    public static void Step(Dgroup d, OriginalRandom random, sbyte way, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(21 + 5);
        d.Set(L.BattleMoved, (byte)1);
        short left = Int16Math.S(d.S16(Word(M.MoveTimer, P(d))) - 1);
        d.Set(Word(M.MoveTimer, P(d)), left);
        if (left != 0)
        {
            k?.Charge(1);
            return;
        }
        short si = d.S16(Word(L.RobotDirection, P(d)));
        short factor = d.U8(At(M.MoveFactor, Int16Math.Mod(si, 4)));
        short speed = d.U8(At(M.MoveSpeed, Int16Math.Div(d.U8(Part(P(d), 5)), 10)));
        d.Set(Word(M.MoveTimer, P(d)), Int16Math.S(factor * speed));
        k?.Charge(38 + 59);
        if (way == -1)
        {
            k?.Charge(13);
            d.Set(Word(M.MoveTimer, P(d)), Int16Math.S(d.S16(Word(M.MoveTimer, P(d))) << 1));
        }
        short x = Int16Math.S(d.S16(Word(L.RobotX10, P(d))) + Int16Math.S(d.S8(At(M.StepX, si)) * way));
        short y = Int16Math.S(d.S16(Word(L.RobotY10, P(d))) + Int16Math.S(d.S8(At(M.StepY, si)) * way));
        short cellX = Int16Math.Div(Int16Math.S(Int16Math.Div(x, 10) - 0x32), 8);
        short cellY = Int16Math.Div(Int16Math.S(Int16Math.Div(y, 10) + 9), 8);
        bool moved = d.S16(Word(L.RobotCellX, P(d))) != cellX;
        if (!moved)
        {
            k?.Charge(7);
            moved = d.S16(Word(L.RobotCellY, P(d))) != cellY;
            if (!moved) k?.Charge(1);
        }
        if (moved)
        {
            byte quadrant = CombatHelpers.Quadrant(cellX, cellY);
            k?.Charge(3 + CombatHelpers.QuadrantCost(cellX, cellY) + 10 + 3);
            if (!Enter(d, unchecked((sbyte)cellX), unchecked((sbyte)cellY), quadrant, commands, k))
            {
                k?.Charge(11);
                d.Set(At(L.Robot43C6, P(d)), unchecked((byte)cellX));
                d.Set(At(M.Robot43CA, P(d)), unchecked((byte)cellY));
                return;
            }
            k?.Charge(25);
            d.Set(Word(L.RobotCellX, P(d)), cellX);
            d.Set(Word(L.RobotCellY, P(d)), cellY);
            d.Set(At(L.RobotIndex, P(d)), quadrant);
            d.Set(At(L.Robot45C0, P(d)), (byte)0);
            d.Set(At(L.Robot4BBA, P(d)), (byte)0xFF);
        }
        k?.Charge(12 + 1);
        d.Set(Word(L.RobotX10, P(d)), x);
        d.Set(Word(L.RobotY10, P(d)), y);
        CombatHelpers.Sparks(d, random, commands, k);
        CombatHelpers.PlaceRobotObject(d, k);
    }

    /// <summary>
    /// 0EDE:091F(x, y, quadrant) – may the robot enter field cell (x, y) (signed bytes)? Cell value v = Grid[26x + y]: free
    /// (true) when v/8 &lt; 2; true when the quadrant is the player's own (byte compare with DS:37AA) and bit 1 of v is set;
    /// when v/8 = 3 the robot collects 10 damage (<c>Robot37A6[p]</c> + 0Ah), flashes (<c>HitFlash[p]</c> = 4), the cell is
    /// cleared (1E7E:08D3) and effect 3Bh sounds (21A7:0054(0, 3Bh)) – true; else false.
    /// </summary>
    // [ORIGINAL] 0EDE:091F
    // [ORIGINAL] 0EDE:091F instruction count: 22 to the free test, 2 when free; 3 for the quadrant, 2 for bit 1 and 2 when set;
    // 7 for the block test, 2 when refused; 22 with the call of 1E7E:08D3, 7 with the call of 21A7:0054, 4 after it; 3 for the
    // return
    public static bool Enter(Dgroup d, sbyte x, sbyte y, byte quadrant, IList<CombatCommand> commands, LogicCost? k = null)
    {
        byte v = d.U8(At(BattleFieldLayout.Grid, Int16Math.S(Int16Math.S(x * BattleFieldLayout.Size) + y)));
        k?.Charge(22 + 3 + 2);
        if (v / 8 < 2) return true;
        k?.Charge(3);
        if (quadrant == d.U8(L.ActivePlayer))
        {
            k?.Charge(2);
            if ((v & 2) != 0) return true;
        }
        k?.Charge(7);
        if (v / 8 != 3) return false;
        k?.Charge(22 + 7 + 4 - 2);
        d.Set(At(L.Robot37A6, P(d)), unchecked((byte)(d.U8(At(L.Robot37A6, P(d))) + 0x0A)));
        d.Set(At(L.HitFlash, P(d)), (byte)4);
        CombatHelpers.ClearCell(d, Int16Math.U(x), Int16Math.U(y), commands, k);
        Sound(d, commands, 0, 0x3B, k);
        return true;
    }

    /// <summary>
    /// 0EDE:1CD1 – fire key held: the hold counter <c>Robot3C98[p]</c> (dword) + 1; at exactly 19h pose 1 (1D67(1)), at
    /// exactly 32h pose 2 (1D67(2)).
    /// </summary>
    // [ORIGINAL] 0EDE:1CD1
    // [ORIGINAL] 0EDE:1CD1 instruction count: 16 for the count, 2 for 19h, 3 with the call of 1D67(1) and 2; else 2 for the high
    // word, 2 for 32h, 3 with the call of 1D67(2) and 1; 3 for the return
    public static void HoldFire(Dgroup d, LogicCost? k = null)
    {
        int at = Dword(L.Robot3C98, P(d));
        uint held = unchecked(d.U32(at) + 1);
        d.Set(at, held);
        k?.Charge(16 + 3);
        if (held >> 16 == 0)
        {
            k?.Charge(2);
            if (held == PoseRocket)
            {
                k?.Charge(3 + 2);
                CombatHelpers.SetTurn(d, 1, k);
                return;
            }
        }
        k?.Charge(2);
        if (held >> 16 != 0) return;
        k?.Charge(2);
        if (held == PoseAction)
        {
            k?.Charge(3 + 1);
            CombatHelpers.SetTurn(d, 2, k);
        }
    }

    /// <summary>
    /// 0EDE:0548 – fire key released: nothing while the hold counter <c>Robot3C98[p]</c> (dword, unsigned) is 0. Below 19h
    /// the laser (0A37(0)), below 32h the rocket (0A37(1)); held longer, on the start cell (<c>RobotCellX/Y[p]</c> = byte
    /// <c>StartX/StartY[p]</c>) the robot leaves the field (2333, mode 0Fh), elsewhere the field action (09EA). Then pose 0
    /// (1D67(0)) and the counter cleared.
    /// </summary>
    // [ORIGINAL] 0EDE:0548
    // [ORIGINAL] 0EDE:0548 instruction count: 10 for the high word of the hold counter, 1 + 2 for the low word, 1 to leave at 0,
    // 3 for the return; 11 for the laser test (+ 1 + 2), 3 with the call of 0A37(0) and 2; 2 for the rocket test (+ 1 + 2), 3
    // with the call of 0A37(1) and 2; 12 for the start x (+ 12 for y), 1 with the call of 2333 and 5, else 1 with the call of
    // 09EA; 3 with the call of 1D67(0), 8 after it
    public static void ReleaseFire(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        uint held = d.U32(Dword(L.Robot3C98, P(d)));
        bool high = held >> 16 != 0;
        k?.Charge(10 + 3 + (high ? 0 : 1 + 2));
        if (held == 0)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(11 + (high ? 0 : 1 + 2) + 3 + 8);
        if (held < PoseRocket)
        {
            k?.Charge(3 + 2);
            Fire(d, 0, commands, k);
        }
        else
        {
            k?.Charge(2 + (high ? 0 : 1 + 2));
            if (held < PoseAction)
            {
                k?.Charge(3 + 2);
                Fire(d, 1, commands, k);
            }
            else
            {
                k?.Charge(12);
                bool start = d.U16(Word(L.RobotCellX, P(d))) == d.U8(At(BattleFieldLayout.StartX, P(d)));
                if (start)
                {
                    k?.Charge(12);
                    start = d.U16(Word(L.RobotCellY, P(d))) == d.U8(At(BattleFieldLayout.StartY, P(d)));
                }
                if (start)
                {
                    k?.Charge(1 + 5);
                    CombatHelpers.HideRobot(d, k);
                    d.Set(At(L.RobotPhaseMode, P(d)), (byte)0x0F);
                }
                else
                {
                    k?.Charge(1);
                    FieldAction(d, commands, k);
                }
            }
        }
        CombatHelpers.SetTurn(d, 0, k);
        d.Set(Dword(L.Robot3C98, P(d)), 0u);
    }

    /// <summary>
    /// 0EDE:0A37(weapon) – fire weapon 0 (laser) or else (rocket) if no shot of p is under way (<c>ShotState[p]</c> = 0),
    /// the laser has cooled down (<c>LaserCooldown[p]</c> ≤ 0, signed) and the ammunition word DS:376C + 4p + 2·weapon is
    /// not 0. Laser: <c>ShotDirection</c> = direction, <c>ShotRange</c> = <c>LaserRangeFactor[dir mod 4]</c> · (part 3 / 10 +
    /// 1), cooldown 50h, effect 21A7:0054(0, 3Dh). Rocket: target = nearest enemy within 3E8h (1AAC) into
    /// <c>RocketTarget[p]</c> – none (FFh) ends it; steps from <c>RocketStepX/Y[dir]</c>, <c>RocketsInFlight</c> + 1, effect
    /// 21A7:0054(2, 3Eh). Both: weapon, shot position = robot position, shot object shown (2346), steps 0, state 1,
    /// <c>RocketFlying[p]</c> = 1, ammunition − 1 and its panel value (1EA8(weapon)).
    /// </summary>
    // [ORIGINAL] 0EDE:0A37
    // [ORIGINAL] 0EDE:0A37 instruction count: 9 for the shot state, 6 for the cooldown, 12 for the ammunition, 1 to leave at each,
    // 3 for the return; 7 for the weapon; laser 44 with the call of 21A7:0054 and 3 after it; rocket 13 with the call of 1AAC, 9
    // after it (+ 1 to leave without a target), 22 with the call of 21A7:0054 and 2; 30 with the call of 2346, 28 with the call
    // of 1EA8 and 1. 2346: 3 with the call of 235F, 6 with the call of 21AF:0412 (32), 4; 1EA8: 4, 29 with the call of
    // 0A96:057A, 2 + 2 (0) or 1 + 2
    public static void Fire(Dgroup d, sbyte weapon, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(9 + 3);
        if (d.U16(Word(L.ShotState, P(d))) != 0)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(6);
        if (d.S16(Word(L.LaserCooldown, P(d))) > 0)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(12);
        if (d.U16(Ammunition(d, weapon)) == 0)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(7);
        short si = d.S16(Word(L.RobotDirection, P(d)));
        if (weapon == 0)
        {
            k?.Charge(44 + 3);
            d.Set(Word(L.ShotDirection, P(d)), si);
            short factor = d.U8(At(M.LaserRangeFactor, Int16Math.Mod(si, 4)));
            short tenth = Int16Math.S(Int16Math.Div(d.U8(Part(P(d), 3)), 10) + 1);
            d.Set(Word(L.ShotRange, P(d)), Int16Math.S(factor * tenth));
            d.Set(Word(L.LaserCooldown, P(d)), (short)0x50);
            Sound(d, commands, 0, 0x3D, k);
        }
        else
        {
            k?.Charge(13 + 9);
            short target = CombatHelpers.NearestEnemy(d, d.S16(Word(L.RobotCellX, P(d))), d.S16(Word(L.RobotCellY, P(d))), 0x3E8, k);
            d.Set(At(L.RocketTarget, P(d)), unchecked((byte)target));
            if (unchecked((byte)target) == 0xFF)
            {
                k?.Charge(1);
                return;
            }
            k?.Charge(22 + 2);
            d.Set(Word(L.ShotDirX, P(d)), (short)d.S8(At(M.RocketStepX, si)));
            d.Set(Word(L.ShotDirY, P(d)), (short)d.S8(At(M.RocketStepY, si)));
            d.Set(L.RocketsInFlight, unchecked((byte)(d.U8(L.RocketsInFlight) + 1)));
            Sound(d, commands, 2, 0x3E, k);
        }
        k?.Charge(30 + 28 + 1 + 4 + 29 + 2 + (weapon == 0 ? 2 : 1));
        d.Set(At(L.ShotWeapon, P(d)), unchecked((byte)weapon));
        d.Set(Word(L.ShotX10, P(d)), d.S16(Word(L.RobotX10, P(d))));
        d.Set(Word(L.ShotY10, P(d)), d.S16(Word(L.RobotY10, P(d))));
        ShowShot(d, commands, k);
        d.Set(Word(L.ShotSteps, P(d)), (short)0);
        d.Set(Word(L.ShotState, P(d)), (short)1);
        d.Set(At(L.RocketFlying, P(d)), (byte)1);
        int ammo = Ammunition(d, weapon);
        d.Set(ammo, Int16Math.U(d.U16(ammo) - 1));
        Lineup.Lineup.PanelValue(d, new PanelCommands(commands), unchecked((byte)weapon));
    }

    private static int Ammunition(Dgroup d, sbyte weapon) =>
        At(L.Robot376C, Int16Math.S(Int16Math.S(P(d) << 2) + Int16Math.S(weapon << 1)));

    /// <summary>
    /// 0EDE:09EA – field action of the fire key held long: only while <c>Robot377C[p]</c> ≠ 0 and if 1E7E:09FD starts a field
    /// animation (AL = 1): the counter − 1, at 0 the panel mark (1F3F), effect 21A7:0054(2, 3Ch).
    /// </summary>
    // [ORIGINAL] 0EDE:09EA
    // [ORIGINAL] 0EDE:09EA instruction count: 7 for the counter, 1 to leave at 0, 2 for the return; 1 with the call of 1E7E:09FD,
    // 2 after it; 13 for the count (+ 1 with the call of 1F3F: 23 with the call of 0A96:04D7, 3), 5 with the call of 21A7:0054,
    // 2 after it
    public static void FieldAction(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(7 + 2);
        if (d.U8(At(L.Robot377C, P(d))) == 0)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(1 + 2);
        if (!StartFieldAnimation(d, k)) return;
        k?.Charge(13 + 5 + 2);
        byte left = unchecked((byte)(d.U8(At(L.Robot377C, P(d))) + 0xFF));
        d.Set(At(L.Robot377C, P(d)), left);
        if (left == 0)
        {
            k?.Charge(1 + 23 + 3);
            Lineup.Lineup.PanelMark(d, new PanelCommands(commands));
        }
        Sound(d, commands, 2, 0x3C, k);
    }

    /// <summary>
    /// 1E7E:09FD – start of a field animation (a row of plan cells pushed in the robot's direction): false while one runs
    /// (<c>FieldAnimFrames</c> &gt; 0, signed) or the direction is not a multiple of 4 (signed idiv). Steps (sbyte) from
    /// <c>FieldAnimStepXTable/YTable[dir/4]</c> into <c>FieldAnimStepX/Y</c>; plan cell (a, b) = ((cellX − 1)/3, (cellY − 1)/3).
    /// If the robot's plan cell is 1 the start is the next cell in the direction, else the cell behind must lie within 0…7
    /// and be 1. The start must be 0; <c>FieldAnimX/Y</c> = 3·start + 1 (+ 2 for a step of −1). From the start the cells
    /// are counted while 0 – leaving 0…7 or meeting a 2 refuses (false) – then the same cells set to 2; <c>FieldAnimFrames</c> =
    /// 3·count, bit 0 of <c>BattleFlags</c> set, true.
    /// </summary>
    // [ORIGINAL] 1E7E:09FD
    // [ORIGINAL] 1E7E:09FD instruction count: 7 for a running animation, 10 for the direction, 2 to refuse, 5 for the return; 9 +
    // 33 to the plan test of the robot's cell, 7 when it is 1; else 12 to the test of the cell behind below 0, 2 per further bound
    // test (+ 1 when y is above 7), 6 for its plan; 7 for the start; 7 + 7 for the x and y start (+ 4 each for a step of −1), 4
    // to the count; per counted cell 6 + 9, 2 per further bound test, 6 for a 2; 6 + 3 to fill, per cell 6 + 11; 6 + 9 at the
    // end
    public static bool StartFieldAnimation(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(7 + 5);
        if (d.S16(L.FieldAnimFrames) > 0)
        {
            k?.Charge(2);
            return false;
        }
        short dir = d.S16(Word(L.RobotDirection, P(d)));
        k?.Charge(10);
        if (Int16Math.Mod(dir, 4) != 0)
        {
            k?.Charge(2);
            return false;
        }
        short q = Int16Math.Div(dir, 4);
        d.Set(L.FieldAnimStepX, d.U8(At(M.FieldAnimStepXTable, q)));
        d.Set(L.FieldAnimStepY, d.U8(At(M.FieldAnimStepYTable, q)));
        short a = Int16Math.Div(Int16Math.S(d.S16(Word(L.RobotCellX, P(d))) - 1), 3);
        short b = Int16Math.Div(Int16Math.S(d.S16(Word(L.RobotCellY, P(d))) - 1), 3);
        short sx = d.S8(L.FieldAnimStepX), sy = d.S8(L.FieldAnimStepY);
        k?.Charge(9 + 33);
        if (Plan(d, a, b) == 1)
        {
            k?.Charge(7);
            a = Int16Math.S(a + sx);
            b = Int16Math.S(b + sy);
        }
        else
        {
            short bx = Int16Math.S(a - sx), by = Int16Math.S(b - sy);
            k?.Charge(12);
            if (bx < 0)
            {
                k?.Charge(2);
                return false;
            }
            k?.Charge(2);
            if (bx > 7)
            {
                k?.Charge(2);
                return false;
            }
            k?.Charge(2);
            if (by < 0)
            {
                k?.Charge(2);
                return false;
            }
            k?.Charge(2);
            if (by > 7)
            {
                k?.Charge(2);
                return false;
            }
            k?.Charge(6);
            if (Plan(d, bx, by) != 1)
            {
                k?.Charge(2);
                return false;
            }
        }
        k?.Charge(7);
        if (Plan(d, a, b) != 0)
        {
            k?.Charge(2);
            return false;
        }
        k?.Charge(7 + 7 + 4 + 6);
        short ax = Int16Math.S(Int16Math.S(a * 3) + 1);
        d.Set(L.FieldAnimX, ax);
        if (d.S8(L.FieldAnimStepX) == -1)
        {
            k?.Charge(4);
            d.Set(L.FieldAnimX, Int16Math.S(d.S16(L.FieldAnimX) + 2));
        }
        short ay = Int16Math.S(Int16Math.S(b * 3) + 1);
        d.Set(L.FieldAnimY, ay);
        if (d.S8(L.FieldAnimStepY) == -1)
        {
            k?.Charge(4);
            d.Set(L.FieldAnimY, Int16Math.S(d.S16(L.FieldAnimY) + 2));
        }
        short count = 0, di = a, si = b;
        while (Plan(d, di, si) == 0)
        {
            count++;
            di = Int16Math.S(di + d.S8(L.FieldAnimStepX));
            si = Int16Math.S(si + d.S8(L.FieldAnimStepY));
            k?.Charge(9);
            if (di > 7 || di < 0 || si > 7 || si < 0)
            {
                k?.Charge((di > 7 ? 0 : di < 0 ? 2 : si > 7 ? 4 : 6) + 2);
                return false;
            }
            k?.Charge(6 + 6 + 6);
            if (Plan(d, di, si) == 2)
            {
                k?.Charge(2 - 6);
                return false;
            }
        }
        k?.Charge(3 + 6 + 9);
        di = a;
        si = b;
        while (Plan(d, di, si) == 0)
        {
            k?.Charge(11 + 6);
            d.Set(PlanCell(di, si), (byte)2);
            di = Int16Math.S(di + d.S8(L.FieldAnimStepX));
            si = Int16Math.S(si + d.S8(L.FieldAnimStepY));
        }
        d.Set(L.FieldAnimFrames, Int16Math.S(count * 3));
        d.Set(L.BattleFlags, (byte)(d.U8(L.BattleFlags) | 1));
        return true;
    }

    private static int PlanCell(short x, short y) => At(BattleFieldLayout.Plan, Int16Math.S(Int16Math.S(x << 3) + y));

    private static byte Plan(Dgroup d, short x, short y) => d.U8(PlanCell(x, y));

    /// <summary>
    /// 0EDE:1F78 – wreck image at the robot: masked blit 0A96:013B(10h, 18h, 50h, 3Fh, 10h, 8, RobotX10[p]/10,
    /// RobotY10[p]/10) (signed idiv).
    /// </summary>
    // [ORIGINAL] 0EDE:1F78
    // [ORIGINAL] 0EDE:1F78 instruction count: 33 with the call of 0A96:013B, 3 after it
    public static void Wreck(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(33 + 3);
        short p = P(d);
        ushort x = Int16Math.U(Int16Math.Div(d.S16(Word(L.RobotX10, p)), 10));
        ushort y = Int16Math.U(Int16Math.Div(d.S16(Word(L.RobotY10, p)), 10));
        commands.Add(new CombatCommand(CombatCommandKind.MaskedBlit, 0x10, 0x18, 0x50, 0x3F, 0x10, 8, x, y));
    }

    /// <summary>
    /// 0EDE:225F – robot object p + 4 placed (2284) and shown with the robot's direction as frame (21AF:0412(p + 4, dir);
    /// core part: frame +18h, active +0 = 1).
    /// </summary>
    // [ORIGINAL] 0EDE:225F
    // [ORIGINAL] 0EDE:225F instruction count: 3 with the call of 2284, 10 with the call of 21AF:0412 (32), 4 after it
    public static void ShowRobot(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(3 + 10 + ShowObjectCost + 4);
        CombatHelpers.PlaceRobotObject(d, k);
        ShowObject(d, Int16Math.S(P(d) + 4), d.S16(Word(L.RobotDirection, P(d))), commands);
    }

    /// <summary>Instructions of 21AF:0412 (#429).</summary>
    // [ORIGINAL] 21AF:0412 instruction count: 32 (straight-line)
    public const long ShowObjectCost = 32;

    /// <summary>0EDE:2346 – shot object p placed (235F) and shown with frame 0 (21AF:0412(p, 0)).</summary>
    // [ORIGINAL] 0EDE:2346
    // [ORIGINAL] 0EDE:2346 instruction count: 3 with the call of 235F, 6 with the call of 21AF:0412 (32), 4 after it
    public static void ShowShot(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(3 + 6 + ShowObjectCost + 4);
        CombatHelpers.PlaceShotObject(d, k);
        ShowObject(d, P(d), 0, commands);
    }

    /// <summary>
    /// 21AF:0412(object, frame) on the data segment, in the original's order: frame (+18h), the object's two restore records
    /// (dwords DS:33E8 and DS:33E4 + 8·object) cleared, active (+0 = 1). The request goes to the scene as well, which keeps
    /// its own copy of the objects. (Unlike the R10 ports the core clears the restore records itself: they are data segment
    /// state that later frames read – in a running battle the records of players 0…3 hold the last frame's backgrounds, and
    /// without the clearing the lockstep of real battles differs at DS:33F4 (#354, review R11ZG-3, counter-test g8); for players
    /// outside 0…3 the records overlap other objects' fields, so the order matters as well.)
    /// </summary>
    // [ORIGINAL] 21AF:0412
    private static void ShowObject(Dgroup d, short obj, short frame, IList<CombatCommand> commands)
    {
        commands.Add(new CombatCommand(CombatCommandKind.ShowObject, Int16Math.U(obj), Int16Math.U(frame)));
        d.Set(Object(obj, 0x18), frame);
        int records = Int16Math.S(obj << 3);
        d.Set(At(M.ObjectRestoreRecords + 4, records), 0u);
        d.Set(At(M.ObjectRestoreRecords, records), 0u);
        d.Set(Object(obj, 0), (byte)1);
    }
}
