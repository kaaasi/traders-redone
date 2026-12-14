using Traders.Core.Phases;
using Traders.Core.Robots.Field;
using Traders.Core.State;

namespace Traders.Core.Ai;

/// <summary>
/// Battle preparation of the computer players, 150F:012E with 02C2, 0331, 0406, 0438, 04D1, 05BB and 065A (finding
/// docs/routines/150F_012E_kampfvorbereitung.md): a path map over the terrain plan <see cref="BattleFieldLayout.Plan"/>
/// for each player (one nibble per player in each word of <see cref="PathMap"/>: the direction back towards where the fill
/// started, 0…7, or 8 = not reached), filled breadth first
/// from the robot's plan cell (queues <see cref="QueueX"/>/<see cref="QueueY"/>), then once more from the four lines out of
/// the player's corner block; from it the matrix <see cref="Reach"/> (who reaches whose start cell in which pass), made
/// symmetric by its minimum. No random numbers, no drawing, no frame; pure function of the data segment. Called by
/// 1C68:000B after 1E7E:0004 and in R11 again by 0EDE:0362 (012E) and 150F:100B (0406).
/// </summary>
public static class RobotBattlePreparation
{
    /// <summary>byte[4][4], reach[4·p + q]: pass (1 or 2) in which player p's map reaches q's start cell, 0 = not.</summary>
    public const int Reach = 0x37B3;

    /// <summary>
    /// word[8][8], path map: word at <c>PathMap + 16·i + 2·j</c>, nibble p of player p = direction back to the cell it was
    /// reached from (0…7, load image <see cref="DirectionStep"/> = (k + 4) mod 8), 8 = not reached.
    /// </summary>
    public const int PathMap = 0x4804;

    /// <summary>byte[2][30], x (plan i) of the two alternating breadth-first queues.</summary>
    public const int QueueX = 0x2DD5;

    /// <summary>byte[2][30], y (plan j) of the two queues.</summary>
    public const int QueueY = 0x2E11;

    /// <summary>byte, last index of the queue being filled (0331).</summary>
    public const int NextLast = 0x4108;

    /// <summary>byte, queue being filled (0 or 1).</summary>
    public const int NextQueue = 0x4109;

    /// <summary>byte, last index of the queue being read.</summary>
    public const int Last = 0x4BB4;

    /// <summary>byte, queue being read (0 or 1).</summary>
    public const int Queue = 0x4BB5;

    /// <summary>byte, flags of the robot phase; bit 0 is cleared at the end of 012E.</summary>
    public const int Flags = 0x37C7;

    /// <summary>byte[8], value written for a cell reached in direction k (0331); load image (k + 4) mod 8, the way back.</summary>
    public const int DirectionStep = 0x07D0;

    /// <summary>word[4], divisor of player p's nibble (1, 10h, 100h, 1000h in the load image).</summary>
    public const int NibbleDivisor = 0x07D8;

    /// <summary>word[4], multiplier of player p's nibble.</summary>
    public const int NibbleFactor = 0x07E0;

    /// <summary>word[4], mask that clears player p's nibble.</summary>
    public const int NibbleMask = 0x07E8;

    /// <summary>byte[4] each: x step, y step, step value of the x lines, step value of the y lines of the corner block (04D1).</summary>
    public const int CornerX = 0x07F0, CornerY = 0x07F4, CornerXValue = 0x07F8, CornerYValue = 0x07FC;

    /// <summary>sbyte[8] each, x and y offsets of the eight directions (0331).</summary>
    public const int DirectionX = 0x0878, DirectionY = 0x0880;

    /// <summary>
    /// [ORIGINAL] 150F:012E – clear <see cref="Reach"/>; every word of the map 8888h; for each player p (DS:37AA): queue 0
    /// holds the robot's plan cell ((RobotX[p] − 1)/3, (RobotY[p] − 1)/3), its nibble 0, then the breadth-first fill (02C2)
    /// and the reach of pass 2 (065A(2)); for each player again: the lines out of the corner block (04D1), the fill and pass
    /// 1; at last reach[p][q] = min(reach[p][q], reach[q][p]) in the order p, q, and bit 0 of DS:37C7 cleared. DS:37AA stays 4.
    /// </summary>
    public static void Prepare(Dgroup d) => Prepare(d, null);

    /// <summary>The same, charging the instructions of the original from its entry to its return to <paramref name="k"/> (#429).</summary>
    // [ORIGINAL] 150F:012E instruction count: 6 to the first loop, 2 per loop test; clearing the reach 2 + 4·(2 + 7) + 2 + 1 per
    // player; 2 to the map, per column 2 + 8·(2 + 8) + 2 + 1; 2 to the fills, per player 1 for the jump, 29 with the call of
    // 0438, 25 with the call of 02C2, 3 with the call of 065A and 2 after it; 2 to the corner fills, per player 2 with the call
    // of 04D1, 1 with the call of 02C2, 3 with the call of 065A and 2; 2 to the minimum, per player 2 + 4·(2 + 18 + 1) + 2 + 1
    // (+ 7 per lowered entry); 7 for the flag and the return. 0438: 51; 0406: 25
    public static void Prepare(Dgroup d, LogicCost? k)
    {
        k?.Charge(6 + 2 + 2 + 2 + 2 + 2 + 2 + 2 + 7);
        for (SetPlayer(d, 0); Player(d) < 4; SetPlayer(d, (sbyte)(Player(d) + 1)))
        {
            k?.Charge(2 + 2 + 2 + 1 + 4 * (2 + 7));
            for (short q = 0; q < 4; q++)
                d.Set(At(Reach, (Player(d) << 2) + q), (byte)0);
        }

        k?.Charge(2 + 2 + 8 * (2 + 8 * (2 + 8) + 2 + 1 + 2));
        for (short j = 0; j <= 7; j++)
            for (short i = 0; i <= 7; i++)
                d.Set(At(PathMap, (i << 4) + (j << 1)), (ushort)0x8888);

        for (SetPlayer(d, 0); Player(d) < 4; SetPlayer(d, (sbyte)(Player(d) + 1)))
        {
            d.Set(Queue, (byte)0);
            d.Set(NextQueue, (byte)1);
            short x = PlanCoordinate(d, BattleFieldLayout.RobotX, Player(d));
            short y = PlanCoordinate(d, BattleFieldLayout.RobotY, Player(d));
            k?.Charge(2 + 1 + 29 + MarkCost + 25 + 3 + 2);
            Mark(d, (byte)x, (byte)y, 0);
            d.Set(Last, (byte)0);
            d.Set(QueueEntry(QueueX, d.S8(Queue), d.S8(Last)), (byte)x);
            d.Set(QueueEntry(QueueY, d.S8(Queue), d.S8(Last)), (byte)y);
            Fill(d, k);
            MarkReach(d, 2, k);
        }

        for (SetPlayer(d, 0); Player(d) < 4; SetPlayer(d, (sbyte)(Player(d) + 1)))
        {
            k?.Charge(2 + 2 + 1 + 3 + 2);
            d.Set(Last, unchecked((byte)0xFF));
            Corners(d, k);
            Fill(d, k);
            MarkReach(d, 1, k);
        }

        for (SetPlayer(d, 0); Player(d) < 4; SetPlayer(d, (sbyte)(Player(d) + 1)))
        {
            k?.Charge(2 + 2 + 4 * (2 + 18 + 1) + 2 + 1);
            for (short q = 0; q < 4; q++)
            {
                short other = d.S8(At(Reach, (q << 2) + Player(d)));
                ushort own = At(Reach, (Player(d) << 2) + q);
                if (d.S8(own) > other)
                {
                    k?.Charge(7);
                    d.Set(own, unchecked((byte)other));
                }
            }
        }

        d.Set(Flags, (byte)(d.U8(Flags) & 0xFE));
    }

    /// <summary>
    /// [ORIGINAL] 150F:02C2 – breadth first: while the read queue's last index (signed) is ≥ 0, new last = −1, then for the
    /// even directions (pass 0) and the odd ones (pass 1) each queued cell is expanded (0331); the queues swap.
    /// </summary>
    // [ORIGINAL] 150F:02C2 instruction count: 5 to the loop, 2 per loop test, 4 for the return; per round 3, per pass 2 + 4 per
    // queue test + 18 with the call of 0331 and 2 after it per cell, 1; 2 after the passes and 8 for the swap
    internal static void Fill(Dgroup d, LogicCost? c = null)
    {
        c?.Charge(5 + 2 + 4);
        while (d.S8(Last) >= 0)
        {
            c?.Charge(3 + 2 + 8 + 2);
            d.Set(NextLast, unchecked((byte)0xFF));
            for (short pass = 0; pass <= 1; pass++)
            {
                c?.Charge(2 + 2 + 4 + 1);
                for (short k = 0; d.S8(Last) >= k; k++)
                {
                    c?.Charge(4 + 18 + 2);
                    short x = d.S8(QueueEntry(QueueX, d.S8(Queue), k));
                    short y = d.S8(QueueEntry(QueueY, d.S8(Queue), k));
                    Expand(d, (ushort)x, (ushort)y, (ushort)pass, c);
                }
            }
            d.Set(Last, d.U8(NextLast));
            d.Set(Queue, (byte)(d.U8(Queue) ^ 1));
            d.Set(NextQueue, (byte)(d.U8(NextQueue) ^ 1));
        }
    }

    /// <summary>
    /// [ORIGINAL] 150F:0331(x, y, first) – directions first, first + 2, … ≤ 7: a neighbour inside the plan (0…7, signed)
    /// that the player has not reached (nibble 8) and that is solid in the plan gets the direction's step value
    /// (<see cref="DirectionStep"/>); the fill queue's last index goes up and, while it is below 1Eh (signed), the cell is
    /// queued.
    /// </summary>
    // [ORIGINAL] 150F:0331 instruction count: 6 to the loop, 2 + 1 per loop test that continues, 2 + 4 at the end; per direction
    // 12 to the test of x below 0, 2 per further bound test, 1 for the jump out; 7 with the call of 0406, 3 after it (+ 1 for
    // the jump when reached); 7 for the plan (+ 1 for the jump when not solid); 7 with the call of 0438, 6 after it, 22 to
    // queue; 4 for the next direction
    internal static void Expand(Dgroup d, ushort x, ushort y, ushort first, LogicCost? c = null)
    {
        c?.Charge(6 + 2 + 4);
        for (short k = (short)first; k <= 7; k += 2)
        {
            short nx = (short)(x + d.S8(At(DirectionX, k)));
            short ny = (short)(y + d.S8(At(DirectionY, k)));
            c?.Charge(2 + 1 + 4 + 12);
            if (nx < 0)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(2);
            if (nx > 7)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(2);
            if (ny < 0)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(2);
            if (ny > 7)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(7 + StepsCost + 3);
            if (Steps(d, (byte)nx, (byte)ny, d.U8(DgroupLayout.ActivePlayer)) != 8)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(7);
            if (d.U8(At(BattleFieldLayout.Plan, (nx << 3) + ny)) == 0)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(7 + MarkCost + 6);
            Mark(d, (byte)nx, (byte)ny, d.U8(At(DirectionStep, k)));
            byte last = unchecked((byte)(d.U8(NextLast) + 1));
            d.Set(NextLast, last);
            if ((sbyte)last >= 0x1E) continue;
            c?.Charge(22);
            d.Set(QueueEntry(QueueX, d.S8(NextQueue), d.S8(NextLast)), (byte)nx);
            d.Set(QueueEntry(QueueY, d.S8(NextQueue), d.S8(NextLast)), (byte)ny);
        }
    }

    /// <summary>
    /// [ORIGINAL] 150F:0406(x, y, p) – nibble p of the map word at (x, y): word / NibbleDivisor[p] (unsigned), low 4 bits
    /// of AL. Arguments are bytes; only AL is meaningful.
    /// </summary>
    // [ORIGINAL] 150F:0406 instruction count: 25 (StepsCost)
    public static byte Steps(Dgroup d, byte x, byte y, byte player)
    {
        ushort word = d.U16(At(PathMap, (x << 4) + (y << 1)));
        ushort divisor = d.U16(At(NibbleDivisor, player << 1));
        if (divisor == 0) throw new DivideByZeroException("150F:0406: divisor 0 (DOS divide error in the original)");
        return (byte)((word / divisor) & 0x0F);
    }

    /// <summary>
    /// [ORIGINAL] 150F:0438(x, y, v) – nibble of the player DS:37AA (signed) at (x, y): word &amp;= NibbleMask[p], then
    /// word += NibbleFactor[p]·v (16 bit).
    /// </summary>
    // [ORIGINAL] 150F:0438 instruction count: 51 (MarkCost)
    internal static void Mark(Dgroup d, byte x, byte y, byte value)
    {
        ushort cell = At(PathMap, (x << 4) + (y << 1));
        short p = Player(d);
        d.Set(cell, (ushort)(d.U16(cell) & d.U16(At(NibbleMask, p << 1))));
        d.Set(cell, unchecked((ushort)(d.U16(cell) + d.U16(At(NibbleFactor, p << 1)) * value)));
    }

    /// <summary>
    /// [ORIGINAL] 150F:04D1 – from the player's plan cell (a, b) and the steps (c, e) = (CornerX[p], CornerY[p]) four lines
    /// (05BB): from (a + c, b) along x by c, from (a + c, b + e) along x by c, both with CornerXValue[p]; from (a + c, b + e)
    /// along y by e, from (a, b + e) along y by e, both with CornerYValue[p]. All bytes.
    /// </summary>
    // [ORIGINAL] 150F:04D1 instruction count: 48 with the first call of 05BB, 17 with the second and third, 16 with the fourth, 4
    // after it
    internal static void Corners(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(48 + 17 + 17 + 16 + 4);
        short p = Player(d);
        byte a = (byte)PlanCoordinate(d, BattleFieldLayout.RobotX, p);
        byte b = (byte)PlanCoordinate(d, BattleFieldLayout.RobotY, p);
        byte c = d.U8(At(CornerX, p));
        byte e = d.U8(At(CornerY, p));
        Line(d, (byte)(a + c), b, c, 0, d.U8(At(CornerXValue, p)), k);
        Line(d, (byte)(a + c), (byte)(b + e), c, 0, d.U8(At(CornerXValue, p)), k);
        Line(d, (byte)(a + c), (byte)(b + e), 0, e, d.U8(At(CornerYValue, p)), k);
        Line(d, a, (byte)(b + e), 0, e, d.U8(At(CornerYValue, p)), k);
    }

    /// <summary>
    /// [ORIGINAL] 150F:05BB(x, y, dx, dy, v) – up to six steps (x, y) += (dx, dy) as bytes, without a bounds check; the first
    /// cell that is solid in the plan (index 8·x + y, signed) and not yet reached by the player gets v and is queued in the
    /// read queue (its last index first + 1); then the line ends.
    /// </summary>
    // [ORIGINAL] 150F:05BB instruction count: 5 to the loop, 2 + 1 per loop test that continues and 2 for the last, 3 for the
    // return; per step 16 for the plan (+ 1 for the jump when not solid), 8 with the call of 0406 and 3 after it (+ 1 for the
    // jump when reached), 1 for the next step; 8 with the call of 0438 and 25 to queue the cell
    internal static void Line(Dgroup d, byte x, byte y, byte dx, byte dy, byte value, LogicCost? k = null)
    {
        k?.Charge(5 + 3);
        for (short n = 1; n <= 6; n++)
        {
            x = (byte)(x + dx);
            y = (byte)(y + dy);
            k?.Charge(2 + 1 + 16);
            if (d.U8(At(BattleFieldLayout.Plan, ((sbyte)x << 3) + (sbyte)y)) == 0)
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(8 + StepsCost + 3);
            if (Steps(d, x, y, d.U8(DgroupLayout.ActivePlayer)) != 8)
            {
                k?.Charge(1 + 1);
                continue;
            }
            k?.Charge(8 + MarkCost + 25);
            Mark(d, x, y, value);
            d.Set(Last, (byte)(d.U8(Last) + 1));
            d.Set(QueueEntry(QueueX, d.S8(Queue), d.S8(Last)), x);
            d.Set(QueueEntry(QueueY, d.S8(Queue), d.S8(Last)), y);
            return;
        }
        k?.Charge(2);
    }

    /// <summary>
    /// [ORIGINAL] 150F:065A(v) – for each other player q (signed byte 0…3) with reach[q][p] = 0: if p's map has reached q's
    /// start plan cell ((StartX[q] − 1)/3, (StartY[q] − 1)/3), nibble &lt; 8, then reach[q][p] = v.
    /// </summary>
    // [ORIGINAL] 150F:065A instruction count: 6 to the loop, 2 per loop test, 3 for the return; per player 3 (+ 1 for the jump
    // for DS:37AA), 11 for the entry (+ 1 when set), 24 with the call of 0406 and 3 after it, 11 to store; 1 for the next
    internal static void MarkReach(Dgroup d, byte value, LogicCost? k = null)
    {
        k?.Charge(6 + 2 + 3);
        for (sbyte q = 0; q <= 3; q++)
        {
            k?.Charge(2 + 3 + 1);
            if (q == d.S8(DgroupLayout.ActivePlayer))
            {
                k?.Charge(1);
                continue;
            }
            ushort entry = At(Reach, (q << 2) + Player(d));
            k?.Charge(11);
            if (d.U8(entry) != 0)
            {
                k?.Charge(1);
                continue;
            }
            byte y = (byte)PlanCoordinate(d, BattleFieldLayout.StartY, q);
            byte x = (byte)PlanCoordinate(d, BattleFieldLayout.StartX, q);
            k?.Charge(24 + StepsCost + 3);
            if (Steps(d, x, y, d.U8(DgroupLayout.ActivePlayer)) >= 8) continue;
            k?.Charge(11);
            d.Set(entry, value);
        }
    }

    /// <summary>Instructions of 150F:0406 (#429).</summary>
    public const long StepsCost = 25;

    /// <summary>Instructions of 150F:0438 (#429).</summary>
    public const long MarkCost = 51;

    /// <summary>Plan coordinate of a field coordinate: (byte − 1) / 3 as a signed 16-bit division (0 → 0).</summary>
    private static short PlanCoordinate(Dgroup d, int table, short player) =>
        (short)((short)(d.U8(At(table, player)) - 1) / 3);

    private static ushort QueueEntry(int table, short queue, short index) => unchecked((ushort)(table + queue * 0x1E + index));

    private static short Player(Dgroup d) => d.S8(DgroupLayout.ActivePlayer);

    private static void SetPlayer(Dgroup d, sbyte p) => d.Set(DgroupLayout.ActivePlayer, p);

    private static ushort At(int table, int index) => unchecked((ushort)(table + index));
}
