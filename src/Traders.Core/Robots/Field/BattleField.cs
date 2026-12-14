using Traders.Core.Phases;
using Traders.Core.State;
using L = Traders.Core.Robots.Field.BattleFieldLayout;

namespace Traders.Core.Robots.Field;

/// <summary>
/// The battle field of the robot phase, 1E7E:0004 with its callees 07E8, 07AA, 0132, 049C, 06A7, 0812 and 09C4 (finding
/// docs/routines/1E7E_0004_kampffeld.md): builds the grid <see cref="L.Grid"/>, the terrain plan <see cref="L.Plan"/> and
/// the robots, draws random numbers in the original's order and appends the drawing commands of the original, in its
/// order, to the caller's list. The routine has no retrace wait: it runs within one frame. Pure function of the data
/// segment and the random generator (state DS:10D2); no clock, no input, no sound.
/// </summary>
public static class BattleField
{
    /// <summary>
    /// [ORIGINAL] 1E7E:0004 – clear the list, tile the whole screen with (28h, 10h, 18h × 18h), execute; for each y 0…25 a
    /// row of floor (inside, 07E8) and border cells (07AA) and execute; the plan (0132) and the edges (049C); then
    /// random(50) + 10 tries of an obstacle (0812) on a free cell (random(23) + 1 each for x and y); at last the four robots
    /// (08F1 with frame 0) and their start markers (09C4), execute, copy the page DS:082E. DS:37AA stays 4.
    /// </summary>
    /// <param name="c">Receiver of the instructions of 1E7E:0004 and its callees from the entry to the return (#429): the own
    /// instructions of the segment, random 21FD:01BA and the cell routines; the bodies of the list routines 0A96 are the output's.</param>
    // [ORIGINAL] 1E7E:0004 instruction count: 27 to the row loop; per row test 2, per row 3 + per column test 2, per floor cell
    // 15 + 07E8, per border cell 2/4/6/8 for the first failing bound + 6 + 07AA, 2 after the columns; 0132 and 049C with their
    // calls; 6 + random(50) and 3 for the tries; per try test 3, per try 12 + two random(23) + 11 (+ 5 + 0812 on a free cell)
    // + 1; 4 after the tries; per player test 2, per player 10 + 08F1 + 09C4; 9 for the end with the return
    public static void Build(Dgroup d, OriginalRandom random, IList<FieldCommand> commands, LogicCost? c = null)
    {
        c?.Charge(27);
        commands.Add(new FieldCommand(FieldCommandKind.ClearList));
        commands.Add(new FieldCommand(FieldCommandKind.Tiles, 0x28, 0x10, 0x18, 0x18, 0, 0, 0x140, 0xC8));
        commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        for (short y = 0; y <= 0x19; y++)
        {
            c?.Charge(2 + 3);
            commands.Add(new FieldCommand(FieldCommandKind.ClearList));
            for (short x = 0; x <= 0x19; x++)
            {
                c?.Charge(2);
                if (x > 0 && x < 0x19 && y > 0 && y < 0x19)
                {
                    c?.Charge(15);
                    Floor(d, random, (ushort)x, (ushort)y, commands, c);
                }
                else
                {
                    c?.Charge((x <= 0 ? 2 : x >= 0x19 ? 4 : y <= 0 ? 6 : 8) + 6);
                    Border(d, random, (ushort)x, (ushort)y, commands, c);
                }
            }
            c?.Charge(2 + 2);
            commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        }
        c?.Charge(2 + 1);

        Terrain(d, random, commands, c);
        c?.Charge(1);
        Edges(d, random, commands, c);

        c?.Charge(6 + 3);
        short tries = (short)(Next(random, 0x32, c) + 0x0A);
        commands.Add(new FieldCommand(FieldCommandKind.ClearList));
        for (short n = 0; n < tries; n++)
        {
            c?.Charge(3 + 12 + 11 + 1);
            ushort x = (ushort)(Next(random, 0x17, c) + 1);
            ushort y = (ushort)(Next(random, 0x17, c) + 1);
            if (Free(d, x, y))
            {
                c?.Charge(5);
                Obstacle(d, random, x, y, commands, c);
            }
        }
        c?.Charge(3 + 4);
        commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));

        commands.Add(new FieldCommand(FieldCommandKind.ClearList));
        for (d.Set(DgroupLayout.ActivePlayer, (sbyte)0); d.S8(DgroupLayout.ActivePlayer) < 4;
             d.Set(DgroupLayout.ActivePlayer, (sbyte)(d.S8(DgroupLayout.ActivePlayer) + 1)))
        {
            ushort p = unchecked((ushort)(short)d.S8(DgroupLayout.ActivePlayer));
            c?.Charge(2 + 10 + FieldCells.DrawRobotCost(d, p, 0));
            FieldCells.DrawRobot(d, p, 0, commands);
            StartMarker(d, commands, c);
        }
        c?.Charge(2 + 9);
        commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        commands.Add(new FieldCommand(FieldCommandKind.CopyGamePage, d.U16(Pages.DrawPageIndex)));
    }

    /// <summary>random(<paramref name="n"/>) with the instructions of 21FD:01BA (its body with the return; the caller's push,
    /// call and pop are the caller's).</summary>
    private static short Next(OriginalRandom random, short n, LogicCost? c)
    {
        c?.Charge(OriginalRandom.Cost(random.Seed, n));
        return random.Next(n);
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:0132 – terrain: plan 8 × 8 all solid (1); holes = 0 if random(4) = 0, else random(30h) (DS:3066);
    /// each hole at (i, j) = (random(7), random(7)), drawn again while both lie in {0, 1, 6, 7} or the plan cell is already
    /// a hole (48 cells qualify, at most 48 holes: the loop ends). Then for each hole (j outer, i inner) the neighbour mask
    /// picks the wall pieces: 0Bh → C1h, 09h/19h/1Bh → 40h, 03h/23h/2Bh → 01h, otherwise random(2) = 0 → 0, else
    /// <c>HolePieces[16·random(1) + mask]</c>; one border cell (07AA) for each clear bit of the 3 × 3 block around
    /// (3i + 2, 3j + 2) and always one in its centre, each block in its own executed list.
    /// </summary>
    // [ORIGINAL] 1E7E:0132 instruction count: 7 to the fill, 570 for the fill; 6 + random(4), then 2 or 5 + random(48); 2; per hole
    // test 4; per try 10 + two random(7), the bounds 4 (i inside) or 2 + 2/4 (j) or 4 + 2/4 (j), a rejected pair 2 more, the plan
    // cell 6 + 1 (+ 6 for a solid one, then the test); 2; per row test 3 (2 the last), 2 per row and 1 after it; per cell test 3
    // (2 the last), 8 for a solid plan cell; a hole 6 + four neighbours (4 outside, 11 solid, 10 hole) + 14 + two diagonals
    // (4 or 6 outside, 13 solid, 12 hole) + 11 + the pieces (4, 6, 8, 10, 12, 14, 16 or 20 + random(2) + 2 or 12 + random(1)) +
    // 1 + per clear piece bit 13/14 with 07AA + 15 with the centre's 07AA + 2 + the test; 5 for the return
    internal static void Terrain(Dgroup d, OriginalRandom random, IList<FieldCommand> commands, LogicCost? c = null)
    {
        c?.Charge(7 + 570);
        for (short j = 0; j <= 7; j++)
            for (short i = 0; i <= 7; i++)
                d.Set(PlanAt(i, j), (byte)1);

        c?.Charge(6);
        if (Next(random, 4, c) == 0)
        {
            c?.Charge(2);
            d.Set(L.HoleCount, (byte)0);
        }
        else
        {
            c?.Charge(5);
            d.Set(L.HoleCount, unchecked((byte)Next(random, 0x30, c)));
        }
        c?.Charge(2);

        for (short n = 0; d.U8(L.HoleCount) > n; n++)
        {
            c?.Charge(4);
            short i, j;
            while (true)
            {
                c?.Charge(10);
                i = Next(random, 7, c);
                j = Next(random, 7, c);
                bool inner = (i > 1 && i < 6) || (j > 1 && j < 6);
                // the bounds: i (di) first, then j (si) when i is not inside
                long bounds = i > 1 && i < 6 ? 4 : (i <= 1 ? 2 : 4) + (j <= 1 ? 2 : 4);
                c?.Charge(bounds + (inner ? 6 + 1 : 2));
                if (inner && d.U8(PlanAt(i, j)) == 1) break;
            }
            c?.Charge(6);
            d.Set(PlanAt(i, j), (byte)0);
        }
        c?.Charge(4 + 2);

        for (short j = 0; j <= 7; j++)
        {
            c?.Charge(3 + 2);
            for (short i = 0; i <= 7; i++)
            {
                c?.Charge(3);
                if (d.U8(PlanAt(i, j)) == 1)
                {
                    c?.Charge(8);
                    continue;
                }
                byte left = Solid(d, i > 0, i - 1, j);
                byte right = Solid(d, i < 7, i + 1, j);
                byte up = Solid(d, j > 0, i, j - 1);
                byte down = Solid(d, j < 7, i, j + 1);
                byte mask = (byte)(left + (up << 1) + (right << 2) + (down << 3));
                byte upLeft = Solid(d, i > 0 && j > 0, i - 1, j - 1);
                byte downLeft = Solid(d, i > 0 && j < 7, i - 1, j + 1);
                byte shape = unchecked((byte)((mask & 0xFB) + (upLeft << 4) + (downLeft << 5)));
                c?.Charge(6 + Side(i > 0, left) + Side(i < 7, right) + Side(j > 0, up) + Side(j < 7, down) + 14
                          + Corner(i > 0, j > 0, upLeft) + Corner(i > 0, j < 7, downLeft) + 11);

                byte pieces;
                if (shape == 0x0B)
                {
                    c?.Charge(4);
                    pieces = 0xC1;
                }
                else if (shape is 0x19 or 0x09 or 0x1B)
                {
                    c?.Charge(shape == 0x19 ? 6 : shape == 0x09 ? 8 : 10);
                    pieces = 0x40;
                }
                else if (shape is 0x23 or 0x03 or 0x2B)
                {
                    c?.Charge(shape == 0x23 ? 12 : shape == 0x03 ? 14 : 16);
                    pieces = 0x01;
                }
                else if (Next(random, 2, c) == 0)
                {
                    c?.Charge(20 + 2);
                    pieces = 0;
                }
                else
                {
                    c?.Charge(20 + 12);
                    pieces = d.U8(unchecked((ushort)(L.HolePieces + (Next(random, 1, c) << 4) + mask)));
                }

                c?.Charge(1);
                commands.Add(new FieldCommand(FieldCommandKind.ClearList));
                ushort x = (ushort)(3 * i), y = (ushort)(3 * j);
                Piece(0x01, 13, 1, 1);
                Piece(0x02, 14, 2, 1);
                Piece(0x04, 13, 3, 1);
                Piece(0x08, 14, 3, 2);
                Piece(0x10, 13, 3, 3);
                Piece(0x20, 14, 2, 3);
                Piece(0x40, 13, 1, 3);
                Piece(0x80, 14, 1, 2);
                c?.Charge(15);
                Border(d, random, (ushort)(x + 2), (ushort)(y + 2), commands, c);
                c?.Charge(2);
                commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));

                void Piece(int bit, long instructions, int dx, int dy)
                {
                    c?.Charge(2);
                    if ((pieces & bit) != 0) return;
                    c?.Charge(instructions);
                    Border(d, random, (ushort)(x + dx), (ushort)(y + dy), commands, c);
                }
            }
            c?.Charge(2 + 1);
        }
        c?.Charge(2 + 5);
    }

    /// <summary>Instructions of a neighbour test of 1E7E:0132 (bounds test; 4 outside, 11 solid, 10 a hole).</summary>
    private static long Side(bool inside, byte solid) => !inside ? 4 : solid == 1 ? 11 : 10;

    /// <summary>Instructions of a diagonal test of 1E7E:0132 (first bound 4, second 6 outside; 13 solid, 12 a hole).</summary>
    private static long Corner(bool first, bool second, byte solid) => !first ? 4 : !second ? 6 : solid == 1 ? 13 : 12;

    /// <summary>
    /// [ORIGINAL] 1E7E:049C – edges: for each y 0…25 (one executed list each) and x 0…25, a cell that is not free gets the
    /// mask of its non-free (or outside) neighbours, left 1, down 2, right 4, up 8; the first entry of
    /// <see cref="L.EdgeKinds"/> with that mask gives the kind for 06A7. A fully enclosed cell (0Fh) gets the kinds 4…7 for
    /// each free diagonal neighbour (up left, up right, down left, down right). Cells are read as they are rewritten.
    /// </summary>
    // [ORIGINAL] 1E7E:049C instruction count: 7 to the loops; per row test 3 (2 the last), 3 per row, per cell test 3 (2 the last),
    // 2 after the cells; per cell 11, a free one 1 more; four neighbours (4 outside, 16 free, 15 not), 20 for the mask, per kind
    // test 2, per kind 6 (+ 1 to the next, or 10 + 06A7), 2 after the kinds (+ 1 without 0Fh); for 0Fh per diagonal its bound
    // tests (2 each) and 11 inside (+ 6 + 06A7 when free); per cell 1 (inc); 5 for the return
    internal static void Edges(Dgroup d, OriginalRandom random, IList<FieldCommand> commands, LogicCost? c = null)
    {
        c?.Charge(7);
        for (short y = 0; y <= 0x19; y++)
        {
            c?.Charge(3 + 3);
            commands.Add(new FieldCommand(FieldCommandKind.ClearList));
            for (short x = 0; x <= 0x19; x++)
            {
                c?.Charge(3 + 11 + 1);
                if (Free(d, (ushort)x, (ushort)y))
                {
                    c?.Charge(1);
                    continue;
                }
                int left = x > 0 && Free(d, (ushort)(x - 1), (ushort)y) ? 0 : 1;
                int right = x < 0x19 && Free(d, (ushort)(x + 1), (ushort)y) ? 0 : 1;
                int up = y > 0 && Free(d, (ushort)x, (ushort)(y - 1)) ? 0 : 1;
                int down = y < 0x19 && Free(d, (ushort)x, (ushort)(y + 1)) ? 0 : 1;
                c?.Charge(Neighbour(x > 0, left) + Neighbour(x < 0x19, right) + Neighbour(y > 0, up) + Neighbour(y < 0x19, down) + 20);
                short mask = (short)((down << 1) + left + (right << 2) + (up << 3));
                bool found = false;
                for (short k = 0; k <= 7; k++)
                {
                    c?.Charge(2 + 6);
                    if (d.U8((ushort)(L.EdgeKinds + 2 * k)) == mask)
                    {
                        c?.Charge(10);
                        Edge(d, random, (ushort)x, (ushort)y, d.U8((ushort)(L.EdgeKinds + 2 * k + 1)), commands, c);
                        found = true;
                        break;
                    }
                    c?.Charge(1);
                }
                c?.Charge((found ? 0 : 2) + 2);
                if (mask != 0x0F)
                {
                    c?.Charge(1);
                    continue;
                }
                c?.Charge(2);
                if (y > 0)
                {
                    c?.Charge(2);
                    if (x > 0)
                    {
                        c?.Charge(11);
                        if (Free(d, (ushort)(x - 1), (ushort)(y - 1))) Diagonal(4);
                    }
                    c?.Charge(2);
                    if (x < 0x19)
                    {
                        c?.Charge(11);
                        if (Free(d, (ushort)(x + 1), (ushort)(y - 1))) Diagonal(5);
                    }
                }
                c?.Charge(2);
                if (y < 0x19)
                {
                    c?.Charge(2);
                    if (x > 0)
                    {
                        c?.Charge(11);
                        if (Free(d, (ushort)(x - 1), (ushort)(y + 1))) Diagonal(6);
                    }
                    c?.Charge(2);
                    if (x < 0x19)
                    {
                        c?.Charge(11);
                        if (Free(d, (ushort)(x + 1), (ushort)(y + 1))) Diagonal(7);
                    }
                }

                void Diagonal(ushort kind)
                {
                    c?.Charge(6);
                    Edge(d, random, (ushort)x, (ushort)y, kind, commands, c);
                }
            }
            c?.Charge(2 + 2);
            commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        }
        c?.Charge(2 + 5);
    }

    /// <summary>Instructions of a neighbour test of 1E7E:049C (4 outside, 16 free, 15 not free).</summary>
    private static long Neighbour(bool inside, int notFree) => !inside ? 4 : notFree == 0 ? 16 : 15;

    /// <summary>
    /// [ORIGINAL] 1E7E:06A7(x, y, kind) – edge cell, grid value (kind + 0Dh)·8 as a byte: kind ≤ 7 (signed) tile
    /// (EdgeTileX[kind], EdgeTileY[kind]); 8 → (8·random(2) + 28h, 8); 9 → (40h, 8·random(2) + 10h);
    /// 0Ah → (8·random(2) + 28h, 28h); 0Bh → (20h, 8·random(2) + 10h); any other kind does nothing.
    /// </summary>
    // [ORIGINAL] 1E7E:06A7 instruction count: 16 to the first test; kind ≤ 7 15 + 0DB3, 8 2 + 18, 9 4 + 18, 0Ah 6 + 18, 0Bh 8 + 17
    // (each + random(2) + 0DB3), any other 8; 5 for the return
    internal static void Edge(Dgroup d, OriginalRandom random, ushort x, ushort y, ushort kind, IList<FieldCommand> commands,
        LogicCost? c = null)
    {
        byte value = unchecked((byte)((byte)(kind + 0x0D) << 3));
        c?.Charge(16 + 5 + ((short)kind <= 7 ? 15 : kind == 8 ? 2 + 18 : kind == 9 ? 4 + 18 : kind == 0x0A ? 6 + 18
            : kind == 0x0B ? 8 + 17 : 8) + ((short)kind <= 7 || kind <= 0x0B ? FieldCells.CellCost(y) : 0));
        if ((short)kind <= 7)
        {
            ushort sy = d.U8(unchecked((ushort)(L.EdgeTileY + kind)));
            ushort sx = d.U8(unchecked((ushort)(L.EdgeTileX + kind)));
            FieldCells.Cell(d, sx, sy, x, y, value, commands);
        }
        else if (kind == 8) FieldCells.Cell(d, Pick(random, 0x28, c), 8, x, y, value, commands);
        else if (kind == 9) FieldCells.Cell(d, 0x40, Pick(random, 0x10, c), x, y, value, commands);
        else if (kind == 0x0A) FieldCells.Cell(d, Pick(random, 0x28, c), 0x28, x, y, value, commands);
        else if (kind == 0x0B) FieldCells.Cell(d, 0x20, Pick(random, 0x10, c), x, y, value, commands);
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:07AA(x, y) – border cell, value 30h: source y = 8·random(2) + 10h is drawn first, then source
    /// x = 8·random(2) + 28h.
    /// </summary>
    // [ORIGINAL] 1E7E:07AA instruction count: 28 with the return, two random(2) and 0DB3
    internal static void Border(Dgroup d, OriginalRandom random, ushort x, ushort y, IList<FieldCommand> commands,
        LogicCost? c = null)
    {
        c?.Charge(28 + FieldCells.CellCost(y));
        ushort sy = Pick(random, 0x10, c);
        ushort sx = Pick(random, 0x28, c);
        FieldCells.Cell(d, sx, sy, x, y, 0x30, commands);
    }

    /// <summary>[ORIGINAL] 1E7E:07E8(x, y) – floor cell, value 0: tile (8·random(3), 0).</summary>
    // [ORIGINAL] 1E7E:07E8 instruction count: 20 with the return, random(3) and 0DB3
    internal static void Floor(Dgroup d, OriginalRandom random, ushort x, ushort y, IList<FieldCommand> commands,
        LogicCost? c = null)
    {
        c?.Charge(20 + FieldCells.CellCost(y));
        FieldCells.Cell(d, unchecked((ushort)(Next(random, 3, c) << 3)), 0, x, y, 0, commands);
    }

    /// <summary>[ORIGINAL] 1E7E:0812(x, y) – obstacle, value 11h: tile (8·random(2) + 28h, 0).</summary>
    // [ORIGINAL] 1E7E:0812 instruction count: 21 with the return, random(2) and 0DB3
    internal static void Obstacle(Dgroup d, OriginalRandom random, ushort x, ushort y, IList<FieldCommand> commands,
        LogicCost? c = null)
    {
        c?.Charge(21 + FieldCells.CellCost(y));
        FieldCells.Cell(d, Pick(random, 0x28, c), 0, x, y, 0x11, commands);
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:09C4 – start marker of the player DS:37AA (signed byte p): tile (8·p, 30h) at
    /// (StartX[p], StartY[p]), value 8.
    /// </summary>
    // [ORIGINAL] 1E7E:09C4 instruction count: 28 with the return and 0DB3
    internal static void StartMarker(Dgroup d, IList<FieldCommand> commands, LogicCost? c = null)
    {
        short p = d.S8(DgroupLayout.ActivePlayer);
        ushort y = d.U8(unchecked((ushort)(L.StartY + p)));
        c?.Charge(28 + FieldCells.CellCost(y));
        ushort x = d.U8(unchecked((ushort)(L.StartX + p)));
        FieldCells.Cell(d, unchecked((ushort)(p << 3)), 0x30, x, y, 8, commands);
    }

    /// <summary>Cell (x, y) is free: grid value / 8 = 0 (unsigned byte, as 0004 and 049C test it).</summary>
    private static bool Free(Dgroup d, ushort x, ushort y) =>
        d.U8(unchecked((ushort)(L.Grid + (ushort)(x * L.Stride) + y))) / 8 == 0;

    private static byte Solid(Dgroup d, bool inside, int i, int j) => (byte)(inside && d.U8(PlanAt(i, j)) == 1 ? 1 : 0);

    private static ushort PlanAt(int i, int j) => unchecked((ushort)(L.Plan + (i << 3) + j));

    private static ushort Pick(OriginalRandom random, int offset, LogicCost? c) =>
        unchecked((ushort)((Next(random, 2, c) << 3) + offset));

    /// <summary>DS:082E, the page index the game draws to (as in Traders.Vga.Layers.GraphicsLayers).</summary>
    private static class Pages
    {
        public const int DrawPageIndex = 0x082E;
    }
}
