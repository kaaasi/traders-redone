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

    /// <summary>A sound call 21A7:0054 with its body (#429; the arguments and the stack fix-up are the caller's).</summary>
    private static void Sound(Dgroup d, IList<HitCommand> commands, ushort channel, ushort effect, LogicCost? k)
    {
        k?.ChargeSound(Traders.Core.Sound.SoundCost.Effect(d));
        Sound(commands, channel, effect);
    }

    private static void AddWord(Dgroup d, int at, int delta) => d.Set(at, Int16Math.S(d.S16(at) + delta));

    /// <summary>0EDE:0BEF – the shot of p flies: ShotWeapon[p] = 0 → <see cref="StraightShot"/>, else <see cref="Rocket"/>.</summary>
    // [ORIGINAL] 0EDE:0BEF
    // [ORIGINAL] 0EDE:0BEF instruction count: 7 for the weapon, 1 with the call (+ 1 for the jump after 0C0D), 2 for the return
    public static void Fly(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(7 + 1 + 2);
        if (d.U8(At(L.ShotWeapon, P(d))) == 0)
        {
            k?.Charge(1);
            StraightShot(d, random, commands, k);
        }
        else Rocket(d, random, commands, k);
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
    // [ORIGINAL] 0EDE:0C0D instruction count: 58 with the call of 235F, 11 with the call of 1039, 6 for the last x; same x 6 for
    // the last y; same cell 1 + 7 with the call of 12E8, 4 after it, 2 (end) or 1; else 7 with the call of 1007 and 4, 7 with
    // the call of 11DA and 4, 7 with the call of 12E8 and 4, 5 for RocketFlying, 2 at the first that ends it or 11 to remember
    // the cell, 1; 2 for the end test, 26 to end (+ 1 with the call of 1851 without ammunition); 3 for the return
    public static void StraightShot(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(58 + 11 + 6 + 2 + 3);
        sbyte direction = d.S8(Word(L.ShotDirection, P(d)));
        AddWord(d, Word(L.ShotX10, P(d)), d.S8(At(StepX, direction)));
        AddWord(d, Word(L.ShotY10, P(d)), d.S8(At(StepY, direction)));
        sbyte x = unchecked((sbyte)Int16Math.Div(Int16Math.S(Int16Math.Div(d.S16(Word(L.ShotX10, P(d))), 10) - 50), 8));
        sbyte y = unchecked((sbyte)Int16Math.Div(Int16Math.S(Int16Math.Div(d.S16(Word(L.ShotY10, P(d))), 10) + 9), 8));
        CombatHelpers.PlaceShotObject(d, k);
        AddWord(d, Word(L.ShotRange, P(d)), -1);
        AddWord(d, Word(L.ShotSteps, P(d)), 1);
        Proximity(d, random, commands, k);
        bool end;
        bool same = d.S8(At(LastCellX, P(d))) == x;
        if (same)
        {
            k?.Charge(6);
            same = d.S8(At(LastCellY, P(d))) == y;
        }
        if (same)
        {
            k?.Charge(1 + 7 + 4);
            end = Reach(d, random, x, y, commands, k) == 1;
            k?.Charge(end ? 2 : 1);
        }
        else
        {
            k?.Charge(7 + 4 + 1);
            end = Bounds(d, x, y, k) == 0;
            if (!end)
            {
                k?.Charge(7 + 4);
                end = CellHit(d, x, y, commands, k) == 1;
            }
            if (!end)
            {
                k?.Charge(7 + 4);
                end = Reach(d, random, x, y, commands, k) == 1;
            }
            if (!end)
            {
                k?.Charge(5);
                end = d.U8(At(L.RocketFlying, P(d))) == 0;
            }
            if (end) k?.Charge(2);
            else
            {
                k?.Charge(11);
                d.Set(At(LastCellX, P(d)), x);
                d.Set(At(LastCellY, P(d)), y);
            }
        }
        if (!end) return;
        k?.Charge(26);
        d.Set(Word(L.ShotRange, P(d)), (short)0);
        d.Set(Word(ExplosionFrame, P(d)), (short)0);
        d.Set(Word(L.ShotState, P(d)), (short)2);
        d.Set(At(LastCellX, P(d)), (byte)0xFF);
        if (d.U16(At(L.Robot376C, Int16Math.S(P(d) << 2))) == 0)
        {
            k?.Charge(1);
            CombatHelpers.ResetRobot(d, k);
        }
    }

    /// <summary>
    /// 0EDE:0DC7 – rocket: moves only when RocketStep[p] counts down to 0. Towards the robot of q = RocketTarget[p] the speed
    /// (ShotDirX/ShotDirY) grows by 1 up to 10 where the robot lies further (signed), else shrinks by 1 down to −10; the shot moves
    /// by speed·10/10 (235F places the object). RocketImageTimer counts down; at 0 the image toggles (object frame 4 + image) and
    /// the timer is 10 again. A hit (1039 = 1) or 400 steps end the rocket: RocketsInFlight −1 (sound (2, 0) when none is left),
    /// ExplosionFrame = 0, ShotState = 2. RocketStep = 2 at last.
    /// </summary>
    // [ORIGINAL] 0EDE:0DC7
    // [ORIGINAL] 0EDE:0DC7 instruction count: 19 for the step counter, 1 to leave, 5 for the return; 28 to the x test, towards the
    // robot 2 (+ 1 to speed up) and 1, else 2 (+ 1); 13 to the y test, the same; 49 with the call of 235F, 13 for the image timer
    // (+ 28 at 0); 1 with the call of 1039, 2 after it, without a hit 15 for the steps; to end 5 for the rockets (+ 5 with the
    // call of 21A7:0054 and 2 when none is left) and 10; 4 for the step
    public static void Rocket(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(19 + 5);
        byte step = unchecked((byte)(d.U8(At(RocketStep, P(d))) - 1));
        d.Set(At(RocketStep, P(d)), step);
        if (step != 0)
        {
            k?.Charge(1);
            return;
        }
        sbyte q = d.S8(At(L.RocketTarget, P(d)));
        short vx = d.S16(Word(L.ShotDirX, P(d))), vy = d.S16(Word(L.ShotDirY, P(d)));
        k?.Charge(28 + 2 + 13 + 2 + 49 + 13 + 1 + 2 + 4);
        if (d.S16(Word(L.RobotX10, q)) > d.S16(Word(L.ShotX10, P(d))))
        {
            k?.Charge(1);
            if (vx < 10)
            {
                k?.Charge(1);
                vx++;
            }
        }
        else if (vx > -10)
        {
            k?.Charge(1);
            vx--;
        }
        if (d.S16(Word(L.RobotY10, q)) > d.S16(Word(L.ShotY10, P(d))))
        {
            k?.Charge(1);
            if (vy < 10)
            {
                k?.Charge(1);
                vy++;
            }
        }
        else if (vy > -10)
        {
            k?.Charge(1);
            vy--;
        }
        d.Set(Word(L.ShotDirX, P(d)), vx);
        d.Set(Word(L.ShotDirY, P(d)), vy);
        AddWord(d, Word(L.ShotX10, P(d)), Int16Math.Div(Int16Math.S(vx * 10), 10));
        AddWord(d, Word(L.ShotY10, P(d)), Int16Math.Div(Int16Math.S(vy * 10), 10));
        CombatHelpers.PlaceShotObject(d, k);
        byte timer = unchecked((byte)(d.U8(At(RocketImageTimer, P(d))) - 1));
        d.Set(At(RocketImageTimer, P(d)), timer);
        if (timer == 0)
        {
            k?.Charge(28);
            d.Set(At(RocketImage, P(d)), (byte)(d.U8(At(RocketImage, P(d))) ^ 1));
            int frame = At(L.ObjectFrame, Int16Math.S(P(d) * L.ObjectStride));
            d.Set(frame, Int16Math.S(d.S8(At(RocketImage, P(d))) + 4));
            d.Set(At(RocketImageTimer, P(d)), (byte)10);
        }
        bool end = Proximity(d, random, commands, k) == 1;
        if (!end)
        {
            k?.Charge(15);
            short steps = Int16Math.S(d.S16(Word(L.ShotSteps, P(d))) + 1);
            d.Set(Word(L.ShotSteps, P(d)), steps);
            end = steps == 400;
        }
        if (end)
        {
            k?.Charge(5 + 10);
            byte left = unchecked((byte)(d.U8(L.RocketsInFlight) - 1));
            d.Set(L.RocketsInFlight, left);
            if (left == 0)
            {
                k?.Charge(5 + 2);
                Sound(d, commands, 2, 0, k);
            }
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
    // [ORIGINAL] 0EDE:0FA1 instruction count: 8 for the countdown (+ 1 to leave), 15 for the frame, 14 below 4, else 1 with the
    // call of 23AA and 5; 2 for the return
    public static void FadeExplosion(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(8 + 2);
        if (Int16Math.Mod(d.S16(L.BattleCountdown), 6) != 0)
        {
            k?.Charge(1);
            return;
        }
        short frame = Int16Math.S(d.S16(Word(ExplosionFrame, P(d))) + 1);
        d.Set(Word(ExplosionFrame, P(d)), frame);
        k?.Charge(15);
        if (frame < 4)
        {
            k?.Charge(14);
            d.Set(At(L.ObjectFrame, Int16Math.S(P(d) * L.ObjectStride)), d.S16(Word(ExplosionFrame, P(d))));
        }
        else
        {
            k?.Charge(1 + 5);
            CombatHelpers.HideShot(d, k);
            d.Set(Word(L.ShotState, P(d)), (short)0);
        }
    }

    /// <summary>
    /// 0EDE:1007(x, y) – 1 when 0 ≤ x ≤ 25 and 1 ≤ y ≤ 24 (signed words); else Robot4BBA[p] = 0 and 0.
    /// </summary>
    // [ORIGINAL] 0EDE:1007
    // [ORIGINAL] 0EDE:1007 instruction count: 4 to the first test, 2 per further test, 6 to refuse or 2 to allow, 2 for the return
    public static byte Bounds(Dgroup d, short x, short y, LogicCost? k = null)
    {
        int tests = x < 0 ? 1 : x > 0x19 ? 2 : y < 1 ? 3 : 4;
        bool inside = x >= 0 && x <= 0x19 && y >= 1 && y <= 0x18;
        k?.Charge(4 + 2 * (tests - 1) + (inside ? 2 : 6) + 2);
        if (inside) return 1;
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
    // [ORIGINAL] 0EDE:1039 instruction count: 17 to the loop, 2 + 1 per loop test that continues, 2 + 2 + 5 without a robot; per
    // player 4 for p, 3 for the mode, 6 per bound test, 1 for the jump past it, 1 for the next; 5 for the weapon; straight 5 for
    // RocketFlying (2 + 5 to leave when spent), 52 to the reach test, 2 or 1, 4 with the call of 150F:1774, 11 with the call of
    // 21A7:0054, 3; rocket 1 + 10 with the call of 21A7:0054, 2; 8 + 5 to return 1
    public static byte Proximity(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        short sx = d.S16(Word(L.ShotX10, P(d))), sy = d.S16(Word(L.ShotY10, P(d)));
        k?.Charge(17 + 5);
        for (short q = 0; q <= 3; q++)
        {
            k?.Charge(2 + 1 + 4);
            if (P(d) == q)
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(3);
            if (d.U8(At(L.RobotPhaseMode, q)) != 0x10)
            {
                k?.Charge(1 + 1);
                continue;
            }
            short rx = d.S16(Word(L.RobotX10, q));
            k?.Charge(6);
            if (rx < Int16Math.S(sx - 0x28))
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(6);
            if (rx > Int16Math.S(sx + 0x28))
            {
                k?.Charge(1 + 1);
                continue;
            }
            short ry = d.S16(Word(L.RobotY10, q));
            k?.Charge(6);
            if (ry < Int16Math.S(sy - 0x28))
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(6);
            if (ry > Int16Math.S(sy + 0x28))
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(5);
            if (d.U8(At(L.ShotWeapon, P(d))) == 0)
            {
                k?.Charge(5);
                if (d.U8(At(L.RocketFlying, P(d))) == 0)
                {
                    k?.Charge(2);
                    return 0;
                }
                byte part = d.U8(At(L.RobotParts + 2, Int16Math.S(P(d) * 6)));
                byte damage = unchecked((byte)((byte)(Int16Math.Div(part, 10) + 1) << 1));
                d.Set(At(L.Robot37A6, q), unchecked((byte)(d.U8(At(L.Robot37A6, q)) + damage)));
                short remainder = Int16Math.Mod(d.S16(Word(L.ShotDirection, P(d))), 4);
                short factor = Int16Math.S(Int16Math.Div(d.U8(At(L.RobotParts + 3, Int16Math.S(q * 6))), 10) + 1);
                short limit = Int16Math.S(d.U8(At(ReachFactor, remainder)) * factor);
                bool within = d.S16(Word(L.ShotSteps, P(d))) <= limit;
                k?.Charge(52 + (within ? 2 : 1) + 4 + 11 + 3);
                CombatAi.React(d, random, q, (short)(within ? 1 : 0), k);
                d.Set(At(L.RocketFlying, P(d)), (byte)0);
                Sound(d, commands, 0, 0x3F, k);
            }
            else
            {
                k?.Charge(1 + 10 + 2);
                d.Set(At(L.Robot37A6, q), unchecked((byte)(d.U8(At(L.Robot37A6, q)) + 0x28)));
                Sound(d, commands, 0, 0x40, k);
            }
            k?.Charge(8);
            d.Set(At(L.HitFlash, q), (byte)4);
            d.Set(At(L.Robot4BBA, P(d)), (byte)1);
            return 1;
        }
        k?.Charge(2 + 2);
        return 0;
    }

    /// <summary>
    /// 0EDE:11DA(x, y) – the shot meets cell (x, y): a cell without bit 0 → 0. Kind k = cell/8. More than 16 steps, or a cell in
    /// the own quadrant (09C3) that is not of kind 2, stops the shot: Robot4BBA[p] = 0, sound (0, 41h), 1. Kind 5 (robot): 136C,
    /// Robot4BBA[p] = 3, 1. Otherwise Robot4BBA[p] = 2; kind 4 (marker) is removed (167B); kinds ≥ 8 become kind k − 8 (1E7E:083F)
    /// with sound (0, 42h); all others get sound (0, 42h) and an empty cell (1E7E:08D3). Result 1.
    /// </summary>
    // [ORIGINAL] 0EDE:11DA
    // [ORIGINAL] 0EDE:11DA instruction count: 15 for bit 0 (2 to leave), 12 for the steps, 4 with the call of 09C3 and 4 after it,
    // 2 for kind 2; to stop 9 with the call of 21A7:0054 and 4; 2 for kind 5, 3 with the call of 136C and 8; 6 for kind 4, 3
    // with the call of 167B and 3; 2 for kind 7, 8 for the obstacle, 6 with the call of 1E7E:083F, 6 with the call of 21A7:0054
    // and 4; else 5 with the call of 21A7:0054, 5 with the call of 1E7E:08D3 and 4; 5 for the return
    public static byte CellHit(Dgroup d, short x, short y, IList<HitCommand> commands, LogicCost? k = null)
    {
        byte cell = d.U8(Cell(x, y));
        k?.Charge(15 + 5);
        if ((cell & 1) == 0)
        {
            k?.Charge(2);
            return 0;
        }
        byte kind = (byte)(cell / 8);
        k?.Charge(12);
        bool stop = d.S16(Word(L.ShotSteps, P(d))) > 0x10;
        if (!stop)
        {
            k?.Charge(4 + CombatHelpers.QuadrantCost(x, y) + 4);
            if (CombatHelpers.Quadrant(x, y) == d.U8(L.ActivePlayer))
            {
                k?.Charge(2);
                stop = kind != 2;
            }
        }
        if (stop)
        {
            k?.Charge(9 + 4);
            d.Set(At(L.Robot4BBA, P(d)), (byte)0);
            Sound(d, commands, 0, 0x41, k);
            return 1;
        }
        k?.Charge(2);
        if (kind == 5)
        {
            k?.Charge(3 + 8);
            RobotHit(d, x, y, commands, k);
            d.Set(At(L.Robot4BBA, P(d)), (byte)3);
            return 1;
        }
        d.Set(At(L.Robot4BBA, P(d)), (byte)2);
        k?.Charge(6);
        if (kind == 4)
        {
            k?.Charge(3 + 3);
            RemoveMarker(d, x, y, k);
        }
        else
        {
            k?.Charge(2);
            if (kind >= 7)
            {
                k?.Charge(8);
                sbyte obstacle = unchecked((sbyte)(kind - 8));
                if (obstacle >= 0)
                {
                    k?.Charge(6 + FieldCells.PlaceKindCost(Int16Math.U(y)) + 6 + 4);
                    var field = new List<FieldCommand>(1);
                    FieldCells.PlaceKind(d, Int16Math.U(x), Int16Math.U(y), Int16Math.U(obstacle), field);
                    foreach (var c in field) commands.Add(HitCommand.From(c));
                    Sound(d, commands, 0, 0x42, k);
                    return 1;
                }
            }
        }
        k?.Charge(5 + 5 + 4);
        Sound(d, commands, 0, 0x42, k);
        var cleared = new List<CombatCommand>(1);
        CombatHelpers.ClearCell(d, Int16Math.U(x), Int16Math.U(y), cleared, k);
        foreach (var c in cleared) commands.Add(HitCommand.From(c));
        return 1;
    }

    /// <summary>
    /// 0EDE:12E8(x, y) – reach end: ShotRange[p] ≠ 0 → 0. Else on a free cell (cell/8 = 0) debris at (ShotX10/10 + 4,
    /// ShotY10/10) (1E7E:0E21, one draw); Robot4BBA[p] = 0, sound (0, 43h), 1.
    /// </summary>
    // [ORIGINAL] 0EDE:12E8
    // [ORIGINAL] 0EDE:12E8 instruction count: 8 for the range, 2 + 2 to return 0; 12 for the cell, on a free cell 20 with the call
    // of 1E7E:0E21 and 2; 9 with the call of 21A7:0054, 4 after it, 2 for the return. 1E7E:0E21: 6 + random(1) + 20 with the
    // call of 0A96:013B, 4
    public static byte Reach(Dgroup d, OriginalRandom random, short x, short y, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(8 + 2);
        if (d.S16(Word(L.ShotRange, P(d))) != 0)
        {
            k?.Charge(2);
            return 0;
        }
        k?.Charge(12 + 9 + 4);
        if (d.U8(Cell(x, y)) / 8 == 0)
        {
            k?.Charge(20 + 2);
            short dy = Int16Math.Div(d.S16(Word(L.ShotY10, P(d))), 10);
            short dx = Int16Math.S(Int16Math.Div(d.S16(Word(L.ShotX10, P(d))), 10) + 4);
            var debris = new List<CombatCommand>(1);
            CombatHelpers.Debris(random, Int16Math.U(dx), Int16Math.U(dy), debris, k);
            foreach (var c in debris) commands.Add(HitCommand.From(c));
        }
        d.Set(At(L.Robot4BBA, P(d)), (byte)0);
        Sound(d, commands, 0, 0x43, k);
        return 1;
    }

    /// <summary>
    /// 0EDE:136C(x, y) – the robot in cell (x, y): the first q = 0..3, q ≠ p, with RobotX[q] ∈ {x, x − 1} and RobotY[q] ∈
    /// {y, y − 1} (unsigned bytes, a robot covers 2 × 2 cells) is drawn hit (1E7E:08F1(q, 1)), BattleFlags |= 2, sounds (0, 44h)
    /// and (2, 44h), the AI forgets it as a target (150F:1736(q)) and p takes its loot (141A(q)).
    /// </summary>
    // [ORIGINAL] 0EDE:136C
    // [ORIGINAL] 0EDE:136C instruction count: 6 to the loop, 2 + 1 per loop test that continues, 2 + 3 at the end; per player 4 for
    // p (+ 1 for the jump), 5 for x (+ 6 for x − 1, + 1 for the jump), the same for y, 1 for the next; for the robot 4 with the
    // call of 1E7E:08F1, 10 with the first call of 21A7:0054, 7 with the second, 5 with the call of 150F:1736, 3 with the call
    // of 141A, 2 and 3
    public static void RobotHit(Dgroup d, short x, short y, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(6 + 3);
        for (short q = 0; q <= 3; q++)
        {
            k?.Charge(2 + 1 + 4);
            if (P(d) == q)
            {
                k?.Charge(1 + 1);
                continue;
            }
            int rx = d.U8(At(BattleFieldLayout.RobotX, q));
            k?.Charge(5);
            if (rx != Int16Math.U(x))
            {
                k?.Charge(6);
                if (rx + 1 != Int16Math.U(x))
                {
                    k?.Charge(1 + 1);
                    continue;
                }
            }
            int ry = d.U8(At(BattleFieldLayout.RobotY, q));
            k?.Charge(5);
            if (ry != Int16Math.U(y))
            {
                k?.Charge(6);
                if (ry + 1 != Int16Math.U(y))
                {
                    k?.Charge(1 + 1);
                    continue;
                }
            }
            k?.Charge(4 + FieldCells.DrawRobotCost(d, Int16Math.U(q), 1) + 10 + 7 + 5 + 3 + 2);
            var field = new List<FieldCommand>(5);
            FieldCells.DrawRobot(d, Int16Math.U(q), 1, field);
            foreach (var c in field) commands.Add(HitCommand.From(c));
            d.Set(L.BattleFlags, (byte)(d.U8(L.BattleFlags) | 2));
            Sound(d, commands, 0, 0x44, k);
            Sound(d, commands, 2, 0x44, k);
            CombatAi.DropTarget(d, q, k);
            Loot(d, q, commands, k);
            return;
        }
        k?.Charge(2);
    }

    /// <summary>
    /// 0EDE:141A(q) – p takes the loot of q, shown in p's panel at (x0, y0) = (PanelX[p] + 8, PanelY[p] + 4): share
    /// a = (part 0 of p / 10 + 1)·10, at least 20; money share g = (part 1 of p / 10 + 1)·2, at least 4 (percent, 32 bit).
    /// Panel cleared (0535:095C), title text and picture; per ware w = LoopWare 0..3 (global, stays 4) m = Stock[q][w]·a/100
    /// (LXMUL, LDIV) shown, taken from q's stock and added to Robot3D22[p][w]; then G = Cash[q]·g/100 shown, taken from q's cash,
    /// added to the loot of p (<see cref="Dgroup.RobotLoot"/>; the original adds the low word to Robot4BDA[p]); Robot2C26[p] = 1000.
    /// </summary>
    // [ORIGINAL] 0EDE:141A
    // [ORIGINAL] 0EDE:141A instruction count: 37 + 1 + 2 for the share (+ 2 below 20h), 17 + 1 + 2 for the money share (+ 2 below
    // 4), 1 with the call of 0535:095C, 13 with the call of 0A69:0090, 14 with the call of 0A96:0311, 3 to the loop; 2 + 1 per
    // loop test that continues and 2 for the last; per ware 20 with the call of LXMUL 0000:4F4E, 3 with the call of LDIV
    // 0000:4F89, 22 with the call of 0A96:057A, 42 after it; 12 with the call of LXMUL, 3 with the call of LDIV, 18 with the call
    // of 0A96:05FB, 31 to the return
    public static void Loot(Dgroup d, short q, IList<HitCommand> commands, LogicCost? k = null)
    {
        short x0 = Int16Math.S(d.S16(Word(LineupLayout.PanelX, P(d))) + 8);
        short y0 = Int16Math.S(d.S16(Word(LineupLayout.PanelY, P(d))) + 4);
        int share = Int16Math.S((Int16Math.Div(d.U8(At(L.RobotParts, Int16Math.S(P(d) * 6))), 10) + 1) * 10);
        k?.Charge(37 + 1 + 2 + 17 + 1 + 2 + 1 + Lineup.Lineup.ClearPanelCost + 13 + 14 + 3 + 2 + 12 + 3 + 18 + 31);
        if (share < 0x14)
        {
            k?.Charge(2);
            share = 0x14;
        }
        int money = Int16Math.S((Int16Math.Div(d.U8(At(L.RobotParts + 1, Int16Math.S(P(d) * 6))), 10) + 1) << 1);
        if (money < 4)
        {
            k?.Charge(2);
            money = 4;
        }
        Lineup.Lineup.ClearPanel(d, new PanelOutput(commands));
        commands.Add(new HitCommand(HitCommandKind.Text, Int16Math.U(x0), Int16Math.U(y0 + 0x0F), 0x2C, d.U16(LootText),
            d.U16(LootText + 2), 1, 0xFFFF));
        commands.Add(new HitCommand(HitCommandKind.Blit8, 0x48, 0xA0, 0x20, Int16Math.U(x0 + 8), Int16Math.U(y0 + 0x15)));
        for (d.Set(L.LoopWare, (short)0); d.S16(L.LoopWare) <= 3; AddWord(d, L.LoopWare, 1))
        {
            short w = d.S16(L.LoopWare);
            int stock = At(L.Stock, Int16Math.S(Int16Math.S(q << 3) + Int16Math.S(w << 1)));
            int product = LongMath.Mul(share, d.S16(stock));
            k?.Charge(2 + 1 + 20 + LongMath.MulCost(share, d.S16(stock)) + 3 + LongMath.DivCost(product, 100) + 22 + 42);
            int m = LongMath.Div(product, 100);
            // [APPROX] 0EDE:141A – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): three digits always.
            commands.Add(new HitCommand(HitCommandKind.Number, Int16Math.U(x0 + 0x11), Int16Math.U(y0 + (w << 3) + 0x1A),
                Int16Math.U(m), Int16Math.U(m >> 16), Int16Math.U(NumberFields.Digits(m, NumberFields.StockDigits)), 0, 0xFFFF));
            d.Set(stock, Int16Math.S(d.S16(stock) - m));
            w = d.S16(L.LoopWare);
            AddWord(d, At(L.Robot3D22, Int16Math.S(Int16Math.S(P(d) << 3) + Int16Math.S(w << 1))), m);
        }
        int cash = At(L.Cash, Int16Math.S(q << 2)), cashHigh = At(L.Cash + 2, Int16Math.S(q << 2));
        int whole = (d.U16(cashHigh) << 16) | d.U16(cash);
        int moneyProduct = LongMath.Mul(money, whole); // for the instruction count
        k?.Charge(LongMath.MulCost(money, whole) + LongMath.DivCost(moneyProduct, 100));
        int g = MoneyMath.MulDiv(money, whole, 100); // the whole product: 20 % of more than 107 million wraps in 32 bit (#541)
        commands.Add(new HitCommand(HitCommandKind.Money, Int16Math.U(x0 + 2), Int16Math.U(y0 + 0x3A), Int16Math.U(g),
            Int16Math.U(g >> 16), 5, 0, 0xFFFF));
        int left = ((d.U16(cashHigh) << 16) | d.U16(cash)) - g;
        d.Set(cash, Int16Math.U(left));
        d.Set(cashHigh, Int16Math.U(left >> 16));
        d.SetRobotLoot(P(d), unchecked(d.RobotLoot(P(d)) + g));
        d.Set(Word(L.Robot2C26, P(d)), (short)1000);
    }

    /// <summary>
    /// 0EDE:167B(x, y) – the first marker (players j = 0..3 outer, slots 0..6 inner) at MarkerX = x and MarkerY = y (bytes
    /// sign-extended) is removed (MarkerX = FFh).
    /// </summary>
    // [ORIGINAL] 0EDE:167B
    // [ORIGINAL] 0EDE:167B instruction count: 6 to the loop, 4 for the return; per player 2 + 2 for its loop tests (2 each), 2 + 2
    // at the end of its slots and 1 for the next; per slot 8 for x (+ 1 + 1 when it differs), 8 for y (+ 1 + 1), 6 to remove
    public static void RemoveMarker(Dgroup d, short x, short y, LogicCost? k = null)
    {
        k?.Charge(6 + 4);
        for (short j = 0; j < 4; j++)
        {
            k?.Charge(2 + 2);
            for (sbyte i = 0; i < Markers; i++)
            {
                k?.Charge(2 + 8);
                if (d.S8(Marker(LineupLayout.MarkerX, j, i)) != x)
                {
                    k?.Charge(1 + 1);
                    continue;
                }
                k?.Charge(8);
                if (d.S8(Marker(LineupLayout.MarkerY, j, i)) != y)
                {
                    k?.Charge(1 + 1);
                    continue;
                }
                k?.Charge(6);
                d.Set(Marker(LineupLayout.MarkerX, j, i), (byte)0xFF);
                return;
            }
            k?.Charge(2 + 1);
        }
        k?.Charge(2);
    }

    /// <summary>
    /// 0EDE:1D26 – LaserCooldown[p] −1; at 8 the robot's pose 2 (1D67(2)), at 0 pose 0 (1D67(0)).
    /// </summary>
    // [ORIGINAL] 0EDE:1D26
    // [ORIGINAL] 0EDE:1D26 instruction count: 19 for the count, 3 with the call of 1D67(2) and 2 at 8; else 2, at 0 3 with the call
    // of 1D67(0) and 1; 3 for the return
    public static void CountDownCooldown(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(19 + 3);
        short left = Int16Math.S(d.S16(Word(L.LaserCooldown, P(d))) - 1);
        d.Set(Word(L.LaserCooldown, P(d)), left);
        if (left == 8)
        {
            k?.Charge(3 + 2);
            CombatHelpers.SetTurn(d, 2, k);
            return;
        }
        k?.Charge(2);
        if (left == 0)
        {
            k?.Charge(3 + 1);
            CombatHelpers.SetTurn(d, 0, k);
        }
    }

    /// <summary>
    /// 0EDE:189C – mine clock of p (t = RobotType[p] + 1 as a byte, slot i = MineSlot[p]): MineTimer[p] −1; at MineTicks[t] − 7
    /// the mine goes off at MineTarget (1B83); at MineTicks[t] − 8 the marker of slot i is drawn again (1E7E:088D) while a target
    /// is set and the slot holds a marker; at 0 the target is cleared and, while p has mines (Robot2EF8 ≠ 0, unsigned), the next
    /// slot (wrapping at 7, signed) is taken: a marker there looks for a robot within 3 cells (1AAC); if one is found the cell
    /// becomes a mine cell (1E7E:08B5), sound (0, 45h) and one mine less. In that last branch MineTimer[p] = MineTicks[t].
    /// </summary>
    // [ORIGINAL] 0EDE:189C
    // [ORIGINAL] 0EDE:189C instruction count: 38 to the first timer test, 6 with the call of 1B83 and 2; 13 for the second, 6 for
    // the target, 11 for the marker, 25 with the call of 1E7E:088D and 2, 1; 6 for 0 (+ 1 to leave); 11 for the mines (+ 1 for
    // none), 5 for the slot (+ 1 for the wrap), 16 for its marker (+ 1 for none), 27 with the call of 1AAC, 14 after it, for a
    // target 25 with the call of 1E7E:08B5, 7 with the call of 21A7:0054 and 7; 12 for the timer; 3 for the return
    public static void Mines(Dgroup d, OriginalRandom random, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(38 + 3);
        sbyte slot = d.S8(At(MineSlot, P(d)));
        sbyte type = unchecked((sbyte)(d.U8(At(L.RobotType, P(d))) + 1));
        int ticks = Word(MineTicks, type);
        short timer = Int16Math.S(d.S16(Word(MineTimer, P(d))) - 1);
        d.Set(Word(MineTimer, P(d)), timer);
        if (timer == Int16Math.S(d.S16(ticks) - 7))
        {
            k?.Charge(6 + 2);
            Explode(d, random, d.S16(Word(MineTarget, P(d))), commands, k);
            return;
        }
        k?.Charge(13);
        if (d.S16(Word(MineTimer, P(d))) == Int16Math.S(d.S16(ticks) - 8))
        {
            k?.Charge(6 + 1);
            if (d.S16(Word(MineTarget, P(d))) != -1)
            {
                k?.Charge(11);
                if (d.U8(Marker(LineupLayout.MarkerX, P(d), slot)) != 0xFF)
                {
                    short y = d.S8(Marker(LineupLayout.MarkerY, P(d), slot));
                    short x = d.S8(Marker(LineupLayout.MarkerX, P(d), slot));
                    k?.Charge(25 + FieldCells.PlaceMarkerCost(Int16Math.U(y)) + 2);
                    var field = new List<FieldCommand>(1);
                    FieldCells.PlaceMarker(d, Int16Math.U(x), Int16Math.U(y), field);
                    foreach (var c in field) commands.Add(HitCommand.From(c));
                }
            }
            return;
        }
        k?.Charge(6);
        if (d.S16(Word(MineTimer, P(d))) != 0)
        {
            k?.Charge(1);
            return;
        }
        k?.Charge(11 + 12);
        d.Set(Word(MineTarget, P(d)), (short)-1);
        if (d.U16(Word(L.Robot2EF8, P(d))) != 0)
        {
            slot = unchecked((sbyte)(slot + 1));
            k?.Charge(5 + 16);
            if (slot >= 7)
            {
                k?.Charge(1);
                slot = 0;
            }
            d.Set(At(MineSlot, P(d)), slot);
            if (d.U8(Marker(LineupLayout.MarkerX, P(d), slot)) != 0xFF)
            {
                short y = d.S8(Marker(LineupLayout.MarkerY, P(d), slot));
                short x = d.S8(Marker(LineupLayout.MarkerX, P(d), slot));
                k?.Charge(27 + 14);
                d.Set(Word(MineTarget, P(d)), CombatHelpers.NearestEnemy(d, x, y, 3, k));
                if (d.S16(Word(MineTarget, P(d))) != -1)
                {
                    y = d.S8(Marker(LineupLayout.MarkerY, P(d), slot));
                    x = d.S8(Marker(LineupLayout.MarkerX, P(d), slot));
                    k?.Charge(25 + 14 + FieldCells.CellCost(Int16Math.U(y)) + 7 + 7);
                    MineCell(d, Int16Math.U(x), Int16Math.U(y), commands);
                    Sound(d, commands, 0, 0x45, k);
                    AddWord(d, Word(L.Robot2EF8, P(d)), -1);
                }
            }
            else k?.Charge(1);
        }
        else k?.Charge(1);
        d.Set(Word(MineTimer, P(d)), d.S16(ticks));
    }

    /// <summary>
    /// 0EDE:1B83(q) – a mine goes off at player q: q = −1 → nothing. random(1) = 0: Robot37A6[q] += 8, HitFlash[q] = 4, sound
    /// (0, 46h). Otherwise, if the cell (RobotCellX[q], RobotCellY[q]) is free (cell/8 = 0): ry = random(6), rx = random(6),
    /// debris at (8·X + 34h + rx, 8·Y − 7 + ry) (1E7E:0E21, one more draw).
    /// </summary>
    // [ORIGINAL] 0EDE:1B83
    // [ORIGINAL] 0EDE:1B83 instruction count: 9 for q (+ 1 to leave), 3 + random(1) + 3, a hit 9 with the call of 21A7:0054 and
    // 3; else 18 for the cell, on a free cell 3 + random(6) + 11 + random(6) + 9 with the call of 1E7E:0E21, 2; 5 for the return
    public static void Explode(Dgroup d, OriginalRandom random, short q, IList<HitCommand> commands, LogicCost? k = null)
    {
        k?.Charge(9 + 5);
        if (q == -1)
        {
            k?.Charge(1);
            return;
        }
        if (k is not null) k.Charge(3 + OriginalRandom.Cost(random.Seed, 1) + 3);
        if (random.Next(1) == 0)
        {
            k?.Charge(9 + 3);
            d.Set(At(L.Robot37A6, q), unchecked((byte)(d.U8(At(L.Robot37A6, q)) + 8)));
            d.Set(At(L.HitFlash, q), (byte)4);
            Sound(d, commands, 0, 0x46, k);
            return;
        }
        short cx = d.S16(Word(L.RobotCellX, q)), cy = d.S16(Word(L.RobotCellY, q));
        k?.Charge(18);
        if (d.U8(Cell(cx, cy)) / 8 != 0) return;
        if (k is not null) k.Charge(3 + OriginalRandom.Cost(random.Seed, 6) + 11);
        short ry = random.Next(6);
        if (k is not null) k.Charge(OriginalRandom.Cost(random.Seed, 6) + 9 + 2);
        short y = Int16Math.S(Int16Math.S((cy << 3) - 7) + ry);
        short x = Int16Math.S(Int16Math.S((cx << 3) + 0x34) + random.Next(6));
        var debris = new List<CombatCommand>(1);
        CombatHelpers.Debris(random, Int16Math.U(x), Int16Math.U(y), debris, k);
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
