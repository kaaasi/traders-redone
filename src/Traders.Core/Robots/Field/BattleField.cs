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
    public static void Build(Dgroup d, OriginalRandom random, IList<FieldCommand> commands)
    {
        commands.Add(new FieldCommand(FieldCommandKind.ClearList));
        commands.Add(new FieldCommand(FieldCommandKind.Tiles, 0x28, 0x10, 0x18, 0x18, 0, 0, 0x140, 0xC8));
        commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        for (short y = 0; y <= 0x19; y++)
        {
            commands.Add(new FieldCommand(FieldCommandKind.ClearList));
            for (short x = 0; x <= 0x19; x++)
            {
                if (x > 0 && x < 0x19 && y > 0 && y < 0x19) Floor(d, random, (ushort)x, (ushort)y, commands);
                else Border(d, random, (ushort)x, (ushort)y, commands);
            }
            commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        }

        Terrain(d, random, commands);
        Edges(d, random, commands);

        short tries = (short)(random.Next(0x32) + 0x0A);
        commands.Add(new FieldCommand(FieldCommandKind.ClearList));
        for (short n = 0; n < tries; n++)
        {
            ushort x = (ushort)(random.Next(0x17) + 1);
            ushort y = (ushort)(random.Next(0x17) + 1);
            if (Free(d, x, y)) Obstacle(d, random, x, y, commands);
        }
        commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));

        commands.Add(new FieldCommand(FieldCommandKind.ClearList));
        for (d.Set(DgroupLayout.ActivePlayer, (sbyte)0); d.S8(DgroupLayout.ActivePlayer) < 4;
             d.Set(DgroupLayout.ActivePlayer, (sbyte)(d.S8(DgroupLayout.ActivePlayer) + 1)))
        {
            FieldCells.DrawRobot(d, unchecked((ushort)(short)d.S8(DgroupLayout.ActivePlayer)), 0, commands);
            StartMarker(d, commands);
        }
        commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        commands.Add(new FieldCommand(FieldCommandKind.CopyGamePage, d.U16(Pages.DrawPageIndex)));
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:0132 – terrain: plan 8 × 8 all solid (1); holes = 0 if random(4) = 0, else random(30h) (DS:3066);
    /// each hole at (i, j) = (random(7), random(7)), drawn again while both lie in {0, 1, 6, 7} or the plan cell is already
    /// a hole (48 cells qualify, at most 48 holes: the loop ends). Then for each hole (j outer, i inner) the neighbour mask
    /// picks the wall pieces: 0Bh → C1h, 09h/19h/1Bh → 40h, 03h/23h/2Bh → 01h, otherwise random(2) = 0 → 0, else
    /// <c>HolePieces[16·random(1) + mask]</c>; one border cell (07AA) for each clear bit of the 3 × 3 block around
    /// (3i + 2, 3j + 2) and always one in its centre, each block in its own executed list.
    /// </summary>
    internal static void Terrain(Dgroup d, OriginalRandom random, IList<FieldCommand> commands)
    {
        for (short j = 0; j <= 7; j++)
            for (short i = 0; i <= 7; i++)
                d.Set(PlanAt(i, j), (byte)1);

        if (random.Next(4) == 0) d.Set(L.HoleCount, (byte)0);
        else d.Set(L.HoleCount, unchecked((byte)random.Next(0x30)));

        for (short n = 0; d.U8(L.HoleCount) > n; n++)
        {
            short i, j;
            while (true)
            {
                i = random.Next(7);
                j = random.Next(7);
                bool inner = (i > 1 && i < 6) || (j > 1 && j < 6);
                if (inner && d.U8(PlanAt(i, j)) == 1) break;
            }
            d.Set(PlanAt(i, j), (byte)0);
        }

        for (short j = 0; j <= 7; j++)
        {
            for (short i = 0; i <= 7; i++)
            {
                if (d.U8(PlanAt(i, j)) == 1) continue;
                byte left = Solid(d, i > 0, i - 1, j);
                byte right = Solid(d, i < 7, i + 1, j);
                byte up = Solid(d, j > 0, i, j - 1);
                byte down = Solid(d, j < 7, i, j + 1);
                byte mask = (byte)(left + (up << 1) + (right << 2) + (down << 3));
                byte upLeft = Solid(d, i > 0 && j > 0, i - 1, j - 1);
                byte downLeft = Solid(d, i > 0 && j < 7, i - 1, j + 1);
                byte shape = unchecked((byte)((mask & 0xFB) + (upLeft << 4) + (downLeft << 5)));

                byte pieces;
                if (shape == 0x0B) pieces = 0xC1;
                else if (shape is 0x19 or 0x09 or 0x1B) pieces = 0x40;
                else if (shape is 0x23 or 0x03 or 0x2B) pieces = 0x01;
                else if (random.Next(2) == 0) pieces = 0;
                else pieces = d.U8(unchecked((ushort)(L.HolePieces + (random.Next(1) << 4) + mask)));

                commands.Add(new FieldCommand(FieldCommandKind.ClearList));
                ushort x = (ushort)(3 * i), y = (ushort)(3 * j);
                if ((pieces & 0x01) == 0) Border(d, random, (ushort)(x + 1), (ushort)(y + 1), commands);
                if ((pieces & 0x02) == 0) Border(d, random, (ushort)(x + 2), (ushort)(y + 1), commands);
                if ((pieces & 0x04) == 0) Border(d, random, (ushort)(x + 3), (ushort)(y + 1), commands);
                if ((pieces & 0x08) == 0) Border(d, random, (ushort)(x + 3), (ushort)(y + 2), commands);
                if ((pieces & 0x10) == 0) Border(d, random, (ushort)(x + 3), (ushort)(y + 3), commands);
                if ((pieces & 0x20) == 0) Border(d, random, (ushort)(x + 2), (ushort)(y + 3), commands);
                if ((pieces & 0x40) == 0) Border(d, random, (ushort)(x + 1), (ushort)(y + 3), commands);
                if ((pieces & 0x80) == 0) Border(d, random, (ushort)(x + 1), (ushort)(y + 2), commands);
                Border(d, random, (ushort)(x + 2), (ushort)(y + 2), commands);
                commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
            }
        }
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:049C – edges: for each y 0…25 (one executed list each) and x 0…25, a cell that is not free gets the
    /// mask of its non-free (or outside) neighbours, left 1, down 2, right 4, up 8; the first entry of
    /// <see cref="L.EdgeKinds"/> with that mask gives the kind for 06A7. A fully enclosed cell (0Fh) gets the kinds 4…7 for
    /// each free diagonal neighbour (up left, up right, down left, down right). Cells are read as they are rewritten.
    /// </summary>
    internal static void Edges(Dgroup d, OriginalRandom random, IList<FieldCommand> commands)
    {
        for (short y = 0; y <= 0x19; y++)
        {
            commands.Add(new FieldCommand(FieldCommandKind.ClearList));
            for (short x = 0; x <= 0x19; x++)
            {
                if (Free(d, (ushort)x, (ushort)y)) continue;
                int left = x > 0 && Free(d, (ushort)(x - 1), (ushort)y) ? 0 : 1;
                int right = x < 0x19 && Free(d, (ushort)(x + 1), (ushort)y) ? 0 : 1;
                int up = y > 0 && Free(d, (ushort)x, (ushort)(y - 1)) ? 0 : 1;
                int down = y < 0x19 && Free(d, (ushort)x, (ushort)(y + 1)) ? 0 : 1;
                short mask = (short)((down << 1) + left + (right << 2) + (up << 3));
                for (short k = 0; k <= 7; k++)
                {
                    if (d.U8((ushort)(L.EdgeKinds + 2 * k)) == mask)
                    {
                        Edge(d, random, (ushort)x, (ushort)y, d.U8((ushort)(L.EdgeKinds + 2 * k + 1)), commands);
                        break;
                    }
                }
                if (mask != 0x0F) continue;
                if (y > 0)
                {
                    if (x > 0 && Free(d, (ushort)(x - 1), (ushort)(y - 1))) Edge(d, random, (ushort)x, (ushort)y, 4, commands);
                    if (x < 0x19 && Free(d, (ushort)(x + 1), (ushort)(y - 1))) Edge(d, random, (ushort)x, (ushort)y, 5, commands);
                }
                if (y < 0x19)
                {
                    if (x > 0 && Free(d, (ushort)(x - 1), (ushort)(y + 1))) Edge(d, random, (ushort)x, (ushort)y, 6, commands);
                    if (x < 0x19 && Free(d, (ushort)(x + 1), (ushort)(y + 1))) Edge(d, random, (ushort)x, (ushort)y, 7, commands);
                }
            }
            commands.Add(new FieldCommand(FieldCommandKind.ExecuteList));
        }
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:06A7(x, y, kind) – edge cell, grid value (kind + 0Dh)·8 as a byte: kind ≤ 7 (signed) tile
    /// (EdgeTileX[kind], EdgeTileY[kind]); 8 → (8·random(2) + 28h, 8); 9 → (40h, 8·random(2) + 10h);
    /// 0Ah → (8·random(2) + 28h, 28h); 0Bh → (20h, 8·random(2) + 10h); any other kind does nothing.
    /// </summary>
    internal static void Edge(Dgroup d, OriginalRandom random, ushort x, ushort y, ushort kind, IList<FieldCommand> commands)
    {
        byte value = unchecked((byte)((byte)(kind + 0x0D) << 3));
        if ((short)kind <= 7)
        {
            ushort sy = d.U8(unchecked((ushort)(L.EdgeTileY + kind)));
            ushort sx = d.U8(unchecked((ushort)(L.EdgeTileX + kind)));
            FieldCells.Cell(d, sx, sy, x, y, value, commands);
        }
        else if (kind == 8) FieldCells.Cell(d, Pick(random, 0x28), 8, x, y, value, commands);
        else if (kind == 9) FieldCells.Cell(d, 0x40, Pick(random, 0x10), x, y, value, commands);
        else if (kind == 0x0A) FieldCells.Cell(d, Pick(random, 0x28), 0x28, x, y, value, commands);
        else if (kind == 0x0B) FieldCells.Cell(d, 0x20, Pick(random, 0x10), x, y, value, commands);
    }

    /// <summary>
    /// [ORIGINAL] 1E7E:07AA(x, y) – border cell, value 30h: source y = 8·random(2) + 10h is drawn first, then source
    /// x = 8·random(2) + 28h.
    /// </summary>
    internal static void Border(Dgroup d, OriginalRandom random, ushort x, ushort y, IList<FieldCommand> commands)
    {
        ushort sy = Pick(random, 0x10);
        ushort sx = Pick(random, 0x28);
        FieldCells.Cell(d, sx, sy, x, y, 0x30, commands);
    }

    /// <summary>[ORIGINAL] 1E7E:07E8(x, y) – floor cell, value 0: tile (8·random(3), 0).</summary>
    internal static void Floor(Dgroup d, OriginalRandom random, ushort x, ushort y, IList<FieldCommand> commands) =>
        FieldCells.Cell(d, unchecked((ushort)(random.Next(3) << 3)), 0, x, y, 0, commands);

    /// <summary>[ORIGINAL] 1E7E:0812(x, y) – obstacle, value 11h: tile (8·random(2) + 28h, 0).</summary>
    internal static void Obstacle(Dgroup d, OriginalRandom random, ushort x, ushort y, IList<FieldCommand> commands) =>
        FieldCells.Cell(d, Pick(random, 0x28), 0, x, y, 0x11, commands);

    /// <summary>
    /// [ORIGINAL] 1E7E:09C4 – start marker of the player DS:37AA (signed byte p): tile (8·p, 30h) at
    /// (StartX[p], StartY[p]), value 8.
    /// </summary>
    internal static void StartMarker(Dgroup d, IList<FieldCommand> commands)
    {
        short p = d.S8(DgroupLayout.ActivePlayer);
        ushort y = d.U8(unchecked((ushort)(L.StartY + p)));
        ushort x = d.U8(unchecked((ushort)(L.StartX + p)));
        FieldCells.Cell(d, unchecked((ushort)(p << 3)), 0x30, x, y, 8, commands);
    }

    /// <summary>Cell (x, y) is free: grid value / 8 = 0 (unsigned byte, as 0004 and 049C test it).</summary>
    private static bool Free(Dgroup d, ushort x, ushort y) =>
        d.U8(unchecked((ushort)(L.Grid + (ushort)(x * L.Stride) + y))) / 8 == 0;

    private static byte Solid(Dgroup d, bool inside, int i, int j) => (byte)(inside && d.U8(PlanAt(i, j)) == 1 ? 1 : 0);

    private static ushort PlanAt(int i, int j) => unchecked((ushort)(L.Plan + (i << 3) + j));

    private static ushort Pick(OriginalRandom random, int offset) => unchecked((ushort)((random.Next(2) << 3) + offset));

    /// <summary>DS:082E, the page index the game draws to (as in Traders.Vga.Layers.GraphicsLayers).</summary>
    private static class Pages
    {
        public const int DrawPageIndex = 0x082E;
    }
}
