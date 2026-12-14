using Traders.Core.Phases;
using Traders.Core.Ai.Combat;
using Traders.Core.Field;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Rules;
using Traders.Core.State;
using static Traders.Core.Robots.Combat.Hits.HitsLayout;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Robots.Combat.Hits;

/// <summary>
/// Shots, hits and explosions of the robot battle, segment 0EDE plus 1E7E:08B5 (R11 lane treffer, part 2; finding
/// docs/routines/0EDE_0BEF_treffer.md). The battle step 0EDE:00F1 calls per player p = DS:37AA (signed byte) after the move:
/// <see cref="Fly"/> while ShotState[p] = 1, <see cref="FadeExplosion"/> while it is 2, <see cref="CountDownCooldown"/> while
/// LaserCooldown[p] ≠ 0 and <see cref="Mines"/> always. No routine shows a frame; sound and drawing requests go to
/// <paramref name="commands"/> lists in the original's order. Random numbers: <see cref="Explode"/> (1 or 3 draws) and the
/// called 150F:1774 and 1E7E:0E21. The routines of other lanes are called, not rebuilt (<see cref="CombatHelpers"/>,
/// <see cref="CombatAi"/>, <see cref="FieldCells"/>, <see cref="Lineup.Lineup.ClearPanel"/>). Every value is re-read from
/// the data segment where the original re-reads it; index arithmetic is 16-bit.
/// </summary>
public static class CombatHits
{
    private static short P(Dgroup d) => d.S8(L.ActivePlayer);

    private static int At(int table, int offset) => Int16Math.U(table + Int16Math.S(offset));

    private static int Word(int table, short i) => At(table, Int16Math.S(i << 1));

    private static int Cell(short x, short y) => At(BattleFieldLayout.Grid, Int16Math.S(Int16Math.S(x * Rows) + y));

    private static int Marker(int table, short p, sbyte slot) => At(table, Int16Math.S(Int16Math.S(p * Markers) + slot));

    private static void Sound(IList<HitCommand> commands, ushort channel, ushort effect) =>
        commands.Add(new HitCommand(HitCommandKind.Sound, channel, effect));

    private static void AddWord(Dgroup d, int at, int delta) => d.Set(at, Int16Math.S(d.S16(at) + delta));

    /// <summary>0EDE:0BEF – the shot of p flies: ShotWeapon[p] = 0 → <see cref="StraightShot"/>, else <see cref="Rocket"/>.</summary>
    // [ORIGINAL] 0EDE:0BEF
    public static void Fly(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        if (d.U8(At(L.ShotWeapon, P(d))) == 0) StraightShot(d, random, commands);
        else Rocket(d, random, commands);
    }

    /// <summary>
    /// 0EDE:0C0D – straight shot: one step by direction (low byte of ShotDirection[p]) from <see cref="HitsLayout.StepX"/>/
    /// <see cref="HitsLayout.StepY"/>; cell x = (ShotX10/10 − 50)/8, y = (ShotY10/10 + 9)/8 (signed, kept as bytes); shot
    /// object placed (235F), ShotRange −1, ShotSteps +1, proximity 1039 (result unused). In the cell checked last only the reach
    /// end 12E8 counts; otherwise it ends outside the field (1007), on a hit cell (11DA), at the reach end (12E8) or when the shot
    /// is spent (RocketFlying[p] = 0), else the cell is remembered. End: ShotRange = 0, ExplosionFrame = 0, ShotState = 2,
    /// LastCellX = FFh, and without ammunition (Robot376C[p] = 0) the robot goes back to the start (1851).
    /// </summary>
    // [ORIGINAL] 0EDE:0C0D
    public static void StraightShot(Dgroup d, OriginalRandom random, IList<HitCommand> commands)
    {
        sbyte direction = d.S8(Word(L.ShotDirection, P(d)));
        AddWord(d, Word(L.ShotX10, P(d)), d.S8(At(StepX, direction)));
        AddWord(d, Word(L.ShotY10, P(d)), d.S8(At(StepY, direction)));
        sbyte x = unchecked((sbyte)Int16Math.Div(Int16Math.S(Int16Math.Div(d.S16(Word(L.ShotX10, P(d))), 10) - 50), 8));
        sbyte y = unchecked((sbyte)Int16Math.Div(Int16Math.S(Int16Math.Div(d.S16(Word(L.ShotY10, P(d))), 10) + 9), 8));
        CombatHelpers.PlaceShotObject(d);
        AddWord(d, Word(L.ShotRange, P(d)), -1);
        AddWord(d, Word(L.ShotSteps, P(d)), 1);
        Proximity(d, random, commands);
        bool end;
        if (d.S8(At(LastCellX, P(d))) == x && d.S8(At(LastCellY, P(d))) == y)
            end = Reach(d, random, x, y, commands) == 1;
        else if (Bounds(d, x, y) == 0 || CellHit(d, x, y, commands) == 1 || Reach(d, random, x, y, commands) == 1
                 || d.U8(At(L.RocketFlying, P(d))) == 0)
            end = true;
        else
        {
            d.Set(At(LastCellX, P(d)), x);
            d.Set(At(LastCellY, P(d)), y);
            end = false;
        }
        if (!end) return;
        d.Set(Word(L.ShotRange, P(d)), (short)0);
        d.Set(Word(ExplosionFrame, P(d)), (short)0);
        d.Set(Word(L.ShotState, P(d)), (short)2);
        d.Set(At(LastCellX, P(d)), (byte)0xFF);
        if (d.U16(At(L.Robot376C, Int16Math.S(P(d) << 2))) == 0) CombatHelpers.ResetRobot(d);
    }

    /// <summary>
    /// 0EDE:0DC7 – rocket: moves only when RocketStep[p] counts down to 0. Towards the robot of q = RocketTarget[p] the speed
    /// (ShotDirX/ShotDirY) grows by 1 up to 10 where the robot lies further (signed), else shrinks by 1 down to −10; the shot moves
    /// by speed·10/10 (235F places the object). RocketImageTimer counts down; at 0 the image toggles (object frame 4 + image) and
    /// the timer is 10 again. A hit (1039 = 1) or 400 steps end the rocket: RocketsInFlight −1 (sound (2, 0) when none is left),
    /// ExplosionFrame = 0, ShotState = 2. RocketStep = 2 at last.
    /// </summary>
    // [ORIGINAL] 0EDE:0DC7
    public static void Rocket(Dgroup d, OriginalRandom random, IList<HitCommand> commands)
    {
        byte step = unchecked((byte)(d.U8(At(RocketStep, P(d))) - 1));
        d.Set(At(RocketStep, P(d)), step);
        if (step != 0) return;
        sbyte q = d.S8(At(L.RocketTarget, P(d)));
        short vx = d.S16(Word(L.ShotDirX, P(d))), vy = d.S16(Word(L.ShotDirY, P(d)));
        if (d.S16(Word(L.RobotX10, q)) > d.S16(Word(L.ShotX10, P(d)))) { if (vx < 10) vx++; }
        else if (vx > -10) vx--;
        if (d.S16(Word(L.RobotY10, q)) > d.S16(Word(L.ShotY10, P(d)))) { if (vy < 10) vy++; }
        else if (vy > -10) vy--;
        d.Set(Word(L.ShotDirX, P(d)), vx);
        d.Set(Word(L.ShotDirY, P(d)), vy);
        AddWord(d, Word(L.ShotX10, P(d)), Int16Math.Div(Int16Math.S(vx * 10), 10));
        AddWord(d, Word(L.ShotY10, P(d)), Int16Math.Div(Int16Math.S(vy * 10), 10));
        CombatHelpers.PlaceShotObject(d);
        byte timer = unchecked((byte)(d.U8(At(RocketImageTimer, P(d))) - 1));
        d.Set(At(RocketImageTimer, P(d)), timer);
        if (timer == 0)
        {
            d.Set(At(RocketImage, P(d)), (byte)(d.U8(At(RocketImage, P(d))) ^ 1));
            int frame = At(L.ObjectFrame, Int16Math.S(P(d) * L.ObjectStride));
            d.Set(frame, Int16Math.S(d.S8(At(RocketImage, P(d))) + 4));
            d.Set(At(RocketImageTimer, P(d)), (byte)10);
        }
        bool end = Proximity(d, random, commands) == 1;
        if (!end)
        {
            short steps = Int16Math.S(d.S16(Word(L.ShotSteps, P(d))) + 1);
            d.Set(Word(L.ShotSteps, P(d)), steps);
            end = steps == 400;
        }
        if (end)
        {
            byte left = unchecked((byte)(d.U8(L.RocketsInFlight) - 1));
            d.Set(L.RocketsInFlight, left);
            if (left == 0) Sound(commands, 2, 0);
            d.Set(Word(ExplosionFrame, P(d)), (short)0);
            d.Set(Word(L.ShotState, P(d)), (short)2);
        }
        d.Set(At(RocketStep, P(d)), (byte)2);
    }

    /// <summary>
    /// 0EDE:0FA1 – explosion of the shot dies away: only when BattleCountdown mod 6 = 0 (signed remainder) ExplosionFrame[p] +1;
    /// below 4 it becomes the frame of shot object p, else the object is hidden (23AA) and ShotState[p] = 0.
    /// </summary>
    // [ORIGINAL] 0EDE:0FA1
    public static void FadeExplosion(Dgroup d, LogicCost? k = null)
    {
        if (Int16Math.Mod(d.S16(L.BattleCountdown), 6) != 0) return;
        short frame = Int16Math.S(d.S16(Word(ExplosionFrame, P(d))) + 1);
        d.Set(Word(ExplosionFrame, P(d)), frame);
        if (frame < 4)
            d.Set(At(L.ObjectFrame, Int16Math.S(P(d) * L.ObjectStride)), d.S16(Word(ExplosionFrame, P(d))));
        else
        {
            CombatHelpers.HideShot(d);
            d.Set(Word(L.ShotState, P(d)), (short)0);
        }
    }

    /// <summary>
    /// 0EDE:1007(x, y) – 1 when 0 ≤ x ≤ 25 and 1 ≤ y ≤ 24 (signed words); else Robot4BBA[p] = 0 and 0.
    /// </summary>
    // [ORIGINAL] 0EDE:1007
    public static byte Bounds(Dgroup d, short x, short y)
    {
        if (x >= 0 && x <= 0x19 && y >= 1 && y <= 0x18) return 1;
        d.Set(At(L.Robot4BBA, P(d)), (byte)0);
        return 0;
    }

    /// <summary>
    /// 0EDE:1039 – the shot of p near another robot: the first q = 0..3 (q ≠ p, mode 10h) whose RobotX10/RobotY10 lie within ±40
    /// of the shot (signed). Straight shot: spent (RocketFlying[p] = 0) → 0; else damage Robot37A6[q] += (part 2 of p / 10 + 1)·2
    /// (bytes), reach limit ReachFactor[ShotDirection mod 4] · (part 3 of q / 10 + 1), 150F:1774(q, ShotSteps ≤ limit),
    /// RocketFlying[p] = 0, sound (0, 3Fh). Rocket: Robot37A6[q] += 28h, sound (0, 40h). Both: HitFlash[q] = 4,
    /// Robot4BBA[p] = 1, result 1. No robot → 0.
    /// </summary>
    // [ORIGINAL] 0EDE:1039
    public static byte Proximity(Dgroup d, OriginalRandom random, IList<HitCommand> commands)
    {
        short sx = d.S16(Word(L.ShotX10, P(d))), sy = d.S16(Word(L.ShotY10, P(d)));
        for (short q = 0; q <= 3; q++)
        {
            if (P(d) == q || d.U8(At(L.RobotPhaseMode, q)) != 0x10) continue;
            short rx = d.S16(Word(L.RobotX10, q));
            if (rx < Int16Math.S(sx - 0x28) || rx > Int16Math.S(sx + 0x28)) continue;
            short ry = d.S16(Word(L.RobotY10, q));
            if (ry < Int16Math.S(sy - 0x28) || ry > Int16Math.S(sy + 0x28)) continue;
            if (d.U8(At(L.ShotWeapon, P(d))) == 0)
            {
                if (d.U8(At(L.RocketFlying, P(d))) == 0) return 0;
                byte part = d.U8(At(L.RobotParts + 2, Int16Math.S(P(d) * 6)));
                byte damage = unchecked((byte)((byte)(Int16Math.Div(part, 10) + 1) << 1));
                d.Set(At(L.Robot37A6, q), unchecked((byte)(d.U8(At(L.Robot37A6, q)) + damage)));
                short remainder = Int16Math.Mod(d.S16(Word(L.ShotDirection, P(d))), 4);
                short factor = Int16Math.S(Int16Math.Div(d.U8(At(L.RobotParts + 3, Int16Math.S(q * 6))), 10) + 1);
                short limit = Int16Math.S(d.U8(At(ReachFactor, remainder)) * factor);
                CombatAi.React(d, random, q, (short)(d.S16(Word(L.ShotSteps, P(d))) > limit ? 0 : 1));
                d.Set(At(L.RocketFlying, P(d)), (byte)0);
                Sound(commands, 0, 0x3F);
            }
            else
            {
                d.Set(At(L.Robot37A6, q), unchecked((byte)(d.U8(At(L.Robot37A6, q)) + 0x28)));
                Sound(commands, 0, 0x40);
            }
            d.Set(At(L.HitFlash, q), (byte)4);
            d.Set(At(L.Robot4BBA, P(d)), (byte)1);
            return 1;
        }
        return 0;
    }

    /// <summary>
    /// 0EDE:11DA(x, y) – the shot meets cell (x, y): a cell without bit 0 → 0. Kind k = cell/8. More than 16 steps, or a cell in
    /// the own quadrant (09C3) that is not of kind 2, stops the shot: Robot4BBA[p] = 0, sound (0, 41h), 1. Kind 5 (robot): 136C,
    /// Robot4BBA[p] = 3, 1. Otherwise Robot4BBA[p] = 2; kind 4 (marker) is removed (167B); kinds ≥ 8 become kind k − 8 (1E7E:083F)
    /// with sound (0, 42h); all others get sound (0, 42h) and an empty cell (1E7E:08D3). Result 1.
    /// </summary>
    // [ORIGINAL] 0EDE:11DA
    public static byte CellHit(Dgroup d, short x, short y, IList<HitCommand> commands)
    {
        byte cell = d.U8(Cell(x, y));
        if ((cell & 1) == 0) return 0;
        byte kind = (byte)(cell / 8);
        if (d.S16(Word(L.ShotSteps, P(d))) > 0x10
            || (CombatHelpers.Quadrant(x, y) == d.U8(L.ActivePlayer) && kind != 2))
        {
            d.Set(At(L.Robot4BBA, P(d)), (byte)0);
            Sound(commands, 0, 0x41);
            return 1;
        }
        if (kind == 5)
        {
            RobotHit(d, x, y, commands);
            d.Set(At(L.Robot4BBA, P(d)), (byte)3);
            return 1;
        }
        d.Set(At(L.Robot4BBA, P(d)), (byte)2);
        if (kind == 4) RemoveMarker(d, x, y);
        else if (kind >= 7)
        {
            sbyte obstacle = unchecked((sbyte)(kind - 8));
            if (obstacle >= 0)
            {
                var field = new List<FieldCommand>(1);
                FieldCells.PlaceKind(d, Int16Math.U(x), Int16Math.U(y), Int16Math.U(obstacle), field);
                foreach (var c in field) commands.Add(HitCommand.From(c));
                Sound(commands, 0, 0x42);
                return 1;
            }
        }
        Sound(commands, 0, 0x42);
        var cleared = new List<CombatCommand>(1);
        CombatHelpers.ClearCell(d, Int16Math.U(x), Int16Math.U(y), cleared);
        foreach (var c in cleared) commands.Add(HitCommand.From(c));
        return 1;
    }

    /// <summary>
    /// 0EDE:12E8(x, y) – reach end: ShotRange[p] ≠ 0 → 0. Else on a free cell (cell/8 = 0) debris at (ShotX10/10 + 4,
    /// ShotY10/10) (1E7E:0E21, one draw); Robot4BBA[p] = 0, sound (0, 43h), 1.
    /// </summary>
    // [ORIGINAL] 0EDE:12E8
    public static byte Reach(Dgroup d, OriginalRandom random, short x, short y, IList<HitCommand> commands)
    {
        if (d.S16(Word(L.ShotRange, P(d))) != 0) return 0;
        if (d.U8(Cell(x, y)) / 8 == 0)
        {
            short dy = Int16Math.Div(d.S16(Word(L.ShotY10, P(d))), 10);
            short dx = Int16Math.S(Int16Math.Div(d.S16(Word(L.ShotX10, P(d))), 10) + 4);
            var debris = new List<CombatCommand>(1);
            CombatHelpers.Debris(random, Int16Math.U(dx), Int16Math.U(dy), debris);
            foreach (var c in debris) commands.Add(HitCommand.From(c));
        }
        d.Set(At(L.Robot4BBA, P(d)), (byte)0);
        Sound(commands, 0, 0x43);
        return 1;
    }

    /// <summary>
    /// 0EDE:136C(x, y) – the robot in cell (x, y): the first q = 0..3, q ≠ p, with RobotX[q] ∈ {x, x − 1} and RobotY[q] ∈
    /// {y, y − 1} (unsigned bytes, a robot covers 2 × 2 cells) is drawn hit (1E7E:08F1(q, 1)), BattleFlags |= 2, sounds (0, 44h)
    /// and (2, 44h), the AI forgets it as a target (150F:1736(q)) and p takes its loot (141A(q)).
    /// </summary>
    // [ORIGINAL] 0EDE:136C
    public static void RobotHit(Dgroup d, short x, short y, IList<HitCommand> commands)
    {
        for (short q = 0; q <= 3; q++)
        {
            if (P(d) == q) continue;
            int rx = d.U8(At(BattleFieldLayout.RobotX, q));
            if (rx != Int16Math.U(x) && rx + 1 != Int16Math.U(x)) continue;
            int ry = d.U8(At(BattleFieldLayout.RobotY, q));
            if (ry != Int16Math.U(y) && ry + 1 != Int16Math.U(y)) continue;
            var field = new List<FieldCommand>(5);
            FieldCells.DrawRobot(d, Int16Math.U(q), 1, field);
            foreach (var c in field) commands.Add(HitCommand.From(c));
            d.Set(L.BattleFlags, (byte)(d.U8(L.BattleFlags) | 2));
            Sound(commands, 0, 0x44);
            Sound(commands, 2, 0x44);
            CombatAi.DropTarget(d, q);
            Loot(d, q, commands);
            return;
        }
    }

    /// <summary>
    /// 0EDE:141A(q) – p takes the loot of q, shown in p's panel at (x0, y0) = (PanelX[p] + 8, PanelY[p] + 4): share
    /// a = (part 0 of p / 10 + 1)·10, at least 20; money share g = (part 1 of p / 10 + 1)·2, at least 4 (percent, 32 bit).
    /// Panel cleared (0535:095C), title text and picture; per ware w = LoopWare 0..3 (global, stays 4) m = Stock[q][w]·a/100
    /// (LXMUL, LDIV) shown, taken from q's stock and added to Robot3D22[p][w]; then G = Cash[q]·g/100 shown, taken from q's cash,
    /// its low word added to Robot4BDA[p]; Robot2C26[p] = 1000.
    /// </summary>
    // [ORIGINAL] 0EDE:141A
    public static void Loot(Dgroup d, short q, IList<HitCommand> commands)
    {
        short x0 = Int16Math.S(d.S16(Word(LineupLayout.PanelX, P(d))) + 8);
        short y0 = Int16Math.S(d.S16(Word(LineupLayout.PanelY, P(d))) + 4);
        int share = Int16Math.S((Int16Math.Div(d.U8(At(L.RobotParts, Int16Math.S(P(d) * 6))), 10) + 1) * 10);
        if (share < 0x14) share = 0x14;
        int money = Int16Math.S((Int16Math.Div(d.U8(At(L.RobotParts + 1, Int16Math.S(P(d) * 6))), 10) + 1) << 1);
        if (money < 4) money = 4;
        Lineup.Lineup.ClearPanel(d, new PanelOutput(commands));
        commands.Add(new HitCommand(HitCommandKind.Text, Int16Math.U(x0), Int16Math.U(y0 + 0x0F), 0x2C, d.U16(LootText),
            d.U16(LootText + 2), 1, 0xFFFF));
        commands.Add(new HitCommand(HitCommandKind.Blit8, 0x48, 0xA0, 0x20, Int16Math.U(x0 + 8), Int16Math.U(y0 + 0x15)));
        for (d.Set(L.LoopWare, (short)0); d.S16(L.LoopWare) <= 3; AddWord(d, L.LoopWare, 1))
        {
            short w = d.S16(L.LoopWare);
            int stock = At(L.Stock, Int16Math.S(Int16Math.S(q << 3) + Int16Math.S(w << 1)));
            int m = LongMath.Div(LongMath.Mul(share, d.S16(stock)), 100);
            commands.Add(new HitCommand(HitCommandKind.Number, Int16Math.U(x0 + 0x11), Int16Math.U(y0 + (w << 3) + 0x1A),
                Int16Math.U(m), Int16Math.U(m >> 16), 3, 0, 0xFFFF));
            d.Set(stock, Int16Math.S(d.S16(stock) - m));
            w = d.S16(L.LoopWare);
            AddWord(d, At(L.Robot3D22, Int16Math.S(Int16Math.S(P(d) << 3) + Int16Math.S(w << 1))), m);
        }
        int cash = At(L.Cash, Int16Math.S(q << 2)), cashHigh = At(L.Cash + 2, Int16Math.S(q << 2));
        int g = LongMath.Div(LongMath.Mul(money, (d.U16(cashHigh) << 16) | d.U16(cash)), 100);
        commands.Add(new HitCommand(HitCommandKind.Money, Int16Math.U(x0 + 2), Int16Math.U(y0 + 0x3A), Int16Math.U(g),
            Int16Math.U(g >> 16), 5, 0, 0xFFFF));
        int left = ((d.U16(cashHigh) << 16) | d.U16(cash)) - g;
        d.Set(cash, Int16Math.U(left));
        d.Set(cashHigh, Int16Math.U(left >> 16));
        AddWord(d, Word(L.Robot4BDA, P(d)), g);
        d.Set(Word(L.Robot2C26, P(d)), (short)1000);
    }

    /// <summary>
    /// 0EDE:167B(x, y) – the first marker (players j = 0..3 outer, slots 0..6 inner) at MarkerX = x and MarkerY = y (bytes
    /// sign-extended) is removed (MarkerX = FFh).
    /// </summary>
    // [ORIGINAL] 0EDE:167B
    public static void RemoveMarker(Dgroup d, short x, short y)
    {
        for (short j = 0; j < 4; j++)
        {
            for (sbyte i = 0; i < Markers; i++)
            {
                if (d.S8(Marker(LineupLayout.MarkerX, j, i)) != x || d.S8(Marker(LineupLayout.MarkerY, j, i)) != y) continue;
                d.Set(Marker(LineupLayout.MarkerX, j, i), (byte)0xFF);
                return;
            }
        }
    }

    /// <summary>
    /// 0EDE:1D26 – LaserCooldown[p] −1; at 8 the robot's pose 2 (1D67(2)), at 0 pose 0 (1D67(0)).
    /// </summary>
    // [ORIGINAL] 0EDE:1D26
    public static void CountDownCooldown(Dgroup d, LogicCost? k = null)
    {
        short left = Int16Math.S(d.S16(Word(L.LaserCooldown, P(d))) - 1);
        d.Set(Word(L.LaserCooldown, P(d)), left);
        if (left == 8) CombatHelpers.SetTurn(d, 2);
        else if (left == 0) CombatHelpers.SetTurn(d, 0);
    }

    /// <summary>
    /// 0EDE:189C – mine clock of p (t = RobotType[p] + 1 as a byte, slot i = MineSlot[p]): MineTimer[p] −1; at MineTicks[t] − 7
    /// the mine goes off at MineTarget (1B83); at MineTicks[t] − 8 the marker of slot i is drawn again (1E7E:088D) while a target
    /// is set and the slot holds a marker; at 0 the target is cleared and, while p has mines (Robot2EF8 ≠ 0, unsigned), the next
    /// slot (wrapping at 7, signed) is taken: a marker there looks for a robot within 3 cells (1AAC); if one is found the cell
    /// becomes a mine cell (1E7E:08B5), sound (0, 45h) and one mine less. In that last branch MineTimer[p] = MineTicks[t].
    /// </summary>
    // [ORIGINAL] 0EDE:189C
    public static void Mines(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        sbyte slot = d.S8(At(MineSlot, P(d)));
        sbyte type = unchecked((sbyte)(d.U8(At(L.RobotType, P(d))) + 1));
        int ticks = Word(MineTicks, type);
        short timer = Int16Math.S(d.S16(Word(MineTimer, P(d))) - 1);
        d.Set(Word(MineTimer, P(d)), timer);
        if (timer == Int16Math.S(d.S16(ticks) - 7))
        {
            Explode(d, random, d.S16(Word(MineTarget, P(d))), commands);
            return;
        }
        if (d.S16(Word(MineTimer, P(d))) == Int16Math.S(d.S16(ticks) - 8))
        {
            if (d.S16(Word(MineTarget, P(d))) != -1 && d.U8(Marker(LineupLayout.MarkerX, P(d), slot)) != 0xFF)
            {
                short y = d.S8(Marker(LineupLayout.MarkerY, P(d), slot));
                short x = d.S8(Marker(LineupLayout.MarkerX, P(d), slot));
                var field = new List<FieldCommand>(1);
                FieldCells.PlaceMarker(d, Int16Math.U(x), Int16Math.U(y), field);
                foreach (var c in field) commands.Add(HitCommand.From(c));
            }
            return;
        }
        if (d.S16(Word(MineTimer, P(d))) != 0) return;
        d.Set(Word(MineTarget, P(d)), (short)-1);
        if (d.U16(Word(L.Robot2EF8, P(d))) != 0)
        {
            slot = unchecked((sbyte)(slot + 1));
            if (slot >= 7) slot = 0;
            d.Set(At(MineSlot, P(d)), slot);
            if (d.U8(Marker(LineupLayout.MarkerX, P(d), slot)) != 0xFF)
            {
                short y = d.S8(Marker(LineupLayout.MarkerY, P(d), slot));
                short x = d.S8(Marker(LineupLayout.MarkerX, P(d), slot));
                d.Set(Word(MineTarget, P(d)), CombatHelpers.NearestEnemy(d, x, y, 3));
                if (d.S16(Word(MineTarget, P(d))) != -1)
                {
                    y = d.S8(Marker(LineupLayout.MarkerY, P(d), slot));
                    x = d.S8(Marker(LineupLayout.MarkerX, P(d), slot));
                    MineCell(d, Int16Math.U(x), Int16Math.U(y), commands);
                    Sound(commands, 0, 0x45);
                    AddWord(d, Word(L.Robot2EF8, P(d)), -1);
                }
            }
        }
        d.Set(Word(MineTimer, P(d)), d.S16(ticks));
    }

    /// <summary>
    /// 0EDE:1B83(q) – a mine goes off at player q: q = −1 → nothing. random(1) = 0: Robot37A6[q] += 8, HitFlash[q] = 4, sound
    /// (0, 46h). Otherwise, if the cell (RobotCellX[q], RobotCellY[q]) is free (cell/8 = 0): ry = random(6), rx = random(6),
    /// debris at (8·X + 34h + rx, 8·Y − 7 + ry) (1E7E:0E21, one more draw).
    /// </summary>
    // [ORIGINAL] 0EDE:1B83
    public static void Explode(Dgroup d, OriginalRandom random, short q, IList<HitCommand> commands)
    {
        if (q == -1) return;
        if (random.Next(1) == 0)
        {
            d.Set(At(L.Robot37A6, q), unchecked((byte)(d.U8(At(L.Robot37A6, q)) + 8)));
            d.Set(At(L.HitFlash, q), (byte)4);
            Sound(commands, 0, 0x46);
            return;
        }
        short cx = d.S16(Word(L.RobotCellX, q)), cy = d.S16(Word(L.RobotCellY, q));
        if (d.U8(Cell(cx, cy)) / 8 != 0) return;
        short y = Int16Math.S(Int16Math.S((cy << 3) - 7) + random.Next(6));
        short x = Int16Math.S(Int16Math.S((cx << 3) + 0x34) + random.Next(6));
        var debris = new List<CombatCommand>(1);
        CombatHelpers.Debris(random, Int16Math.U(x), Int16Math.U(y), debris);
        foreach (var c in debris) commands.Add(HitCommand.From(c));
    }

    /// <summary>1E7E:08B5(x, y) – mine cell: 1E7E:0DB3(40h, 30h, x, y, 21h) (kind 4 with bit 0, tile (40h, 30h)).</summary>
    // [ORIGINAL] 1E7E:08B5
    public static void MineCell(Dgroup d, ushort x, ushort y, IList<HitCommand> commands)
    {
        var field = new List<FieldCommand>(1);
        FieldCells.Cell(d, 0x40, 0x30, x, y, 0x21, field);
        foreach (var c in field) commands.Add(HitCommand.From(c));
    }

    /// <summary>Takes the rectangle of 0535:095C (R10 port) into the hit command list.</summary>
    private sealed class PanelOutput(IList<HitCommand> commands) : ILineupOutput
    {
        public void Emit(LineupEvent e) => commands.Add(HitCommand.From(e));

        public void Emit(FieldEvent e) => throw new InvalidOperationException($"0535:095C emitted {e}.");

        public void ComputerTurn(Dgroup d, short x, short y) => throw new InvalidOperationException("Not used by 0535:095C.");
    }
}
