using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Purchase;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Robots.Combat.Helpers;

/// <summary>
/// Shared helpers of the robot battle, segment 0EDE plus 1E7E:08D3/0E21 (R11 lane zug, part 1; finding
/// docs/routines/0EDE_1D67_kampfhilfen.md). All work on the current player p = DS:37AA (signed byte) unless they take a player
/// argument, draw nothing themselves (drawing requests go to <paramref name="commands"/> lists in the original's order) and
/// show no frame. Only 1FC3 and 1E7E:0E21 use the random generator. Index arithmetic is 16-bit as in the original.
/// </summary>
public static class CombatHelpers
{
    /// <summary>Spark offsets per direction (initialised data, bytes: high nibble x, low nibble y), first and second spark.</summary>
    public const int SparkOffset1 = 0x075E, SparkOffset2 = 0x076E;

    /// <summary>Colour of the field the sparks of 1FC3 may light, and their colour.</summary>
    public const byte SparkGround = 6, SparkColour = 0x0E;

    private static short P(Dgroup d) => d.S8(L.ActivePlayer);

    private static int At(int table, int offset) => Int16Math.U(table + Int16Math.S(offset));

    /// <summary>Address of word <paramref name="table"/>[p] (index 2p, 16-bit).</summary>
    private static int Word(int table, short p) => At(table, Int16Math.S(p << 1));

    /// <summary>Address of byte +<paramref name="field"/> of object record <paramref name="obj"/> (1Ah bytes each, imul 16-bit).</summary>
    private static int Object(short obj, int field) => At(L.ObjectRecords + field, Int16Math.S(obj * L.ObjectStride));

    /// <summary>
    /// 0EDE:0489 – start of the player's robot: <c>RobotCellX/Y[p]</c> = <c>StartX/StartY[p]</c> (bytes, unsigned);
    /// <c>RobotX10[p]</c> = (8·cellX + 35h)·10, <c>RobotY10[p]</c> = (8·cellY − 4)·10 (cells read back from the words just
    /// written, low words of the 16-bit imul); <c>RobotIndex[p]</c> = p. As in the original, p = DS:37AA is read again for
    /// every index (#346): a write that lands on DS:37AA itself (RobotX10[p] for p = 27h) changes the player of the rest.
    /// </summary>
    // [ORIGINAL] 0EDE:0489
    // [ORIGINAL] 0EDE:0489 instruction count: 67 (straight-line)
    public static void PlaceAtStart(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(67);
        int target = Word(L.RobotCellX, P(d));
        d.Set(target, (ushort)d.U8(At(BattleFieldLayout.StartX, P(d))));
        target = Word(L.RobotCellY, P(d));
        d.Set(target, (ushort)d.U8(At(BattleFieldLayout.StartY, P(d))));
        short x10 = Int16Math.S(Int16Math.S((d.S16(Word(L.RobotCellX, P(d))) << 3) + 0x35) * 10);
        d.Set(Word(L.RobotX10, P(d)), x10);
        short y10 = Int16Math.S(Int16Math.S((d.S16(Word(L.RobotCellY, P(d))) << 3) - 4) * 10);
        d.Set(Word(L.RobotY10, P(d)), y10);
        short p = P(d);
        d.Set(At(L.RobotIndex, p), unchecked((byte)p));
    }

    /// <summary>
    /// 0EDE:09C3(x, y) – quadrant of a field cell, signed comparisons with 0Dh: x &lt; 0Dh → 0 (y &lt; 0Dh) or 3; otherwise
    /// 1 (y &lt; 0Dh) or 2. Only AL is set.
    /// </summary>
    // [ORIGINAL] 0EDE:09C3
    public static byte Quadrant(short x, short y) =>
        x >= 0x0D ? (byte)(y >= 0x0D ? 2 : 1) : (byte)(y >= 0x0D ? 3 : 0);

    /// <summary>Instructions of 0EDE:09C3(x, y) (#429).</summary>
    // [ORIGINAL] 0EDE:09C3 instruction count: 4 to the x test, 2 for the y test, 2 or 1 for the value, 1 + 1 (x ≥ 0Dh) or 1 for
    // the jumps, 2 for the return
    public static long QuadrantCost(short x, short y) => 4 + 2 + (y >= 0x0D ? 2 : 1) + (x >= 0x0D ? 2 : 1) + 2;

    /// <summary>
    /// 0EDE:1851 – robot of the player back to the start, waiting: readiness 0EDE:0322, <c>Robot37A6[p]</c> = 0, robot object
    /// hidden (2333), start position (0489), mode 0Fh; for a human (IsComputer[p] = 0) the input delay <c>MoveDelay[p]</c> =
    /// 2710h (dword).
    /// </summary>
    // [ORIGINAL] 0EDE:1851
    // [ORIGINAL] 0EDE:1851 instruction count: 4 with the call of 0322, 5 with the call of 2333, 2 with the call of 0489, 9 to the
    // human test (+ 7 for the delay), 2 for the return
    public static void ResetRobot(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(4 + UpdateFightsCost(d) + 5 + 2 + 9 + 2);
        RobotReadiness.UpdateFights(d);
        d.Set(At(L.Robot37A6, P(d)), (byte)0);
        HideRobot(d, k);
        PlaceAtStart(d, k);
        short p = P(d);
        d.Set(At(L.RobotPhaseMode, p), (byte)0x0F);
        if (d.U8(At(L.IsComputer, p)) == 0)
        {
            k?.Charge(7);
            int at = At(L.MoveDelay, Int16Math.S(p << 2));
            d.Set(at, (ushort)0x2710);
            d.Set(Int16Math.U(at + 2), (ushort)0);
        }
    }

    /// <summary>Instructions of 0EDE:1826 for the current player (#429).</summary>
    // [ORIGINAL] 0EDE:1826 instruction count: 5 to the loop, per part 2 + 7 (+ 1 for one below 10), 2 + 3 for the first part of
    // 10 or more; after the last part 2 + 2 + 3
    public static long HasNoPartsCost(Dgroup d)
    {
        int row = Int16Math.S(P(d) * L.RobotPartCount);
        long c = 5;
        for (int i = 0; i <= 5; i++)
        {
            c += 2 + 7;
            if (d.U8(Int16Math.U(L.RobotParts + Int16Math.S(row + i))) >= 10) return c + 2 + 3;
            c += 1;
        }
        return c + 2 + 2 + 3;
    }

    /// <summary>Instructions of 0EDE:0322 for the current player (#429).</summary>
    // [ORIGINAL] 0EDE:0322 instruction count: 5 with the call of 1826, 2 after it; without parts 2, else 7 for the ammunition and
    // 2 (none) or 1; 8 to store and return
    public static long UpdateFightsCost(Dgroup d)
    {
        long c = 5 + HasNoPartsCost(d) + 2 + 8;
        if (RobotReadiness.HasNoParts(d)) return c + 2;
        return c + 7 + (d.U16(Int16Math.U(L.Robot376C + Int16Math.S(P(d) * 4))) == 0 ? 2 : 1);
    }

    /// <summary>Instructions of 150F:1B56 for the current player (#429).</summary>
    // [ORIGINAL] 150F:1B56 instruction count: 9 to the ammunition test, 5 for level 0, else 63; 2 for the return
    public static long BattleLevelCost(Dgroup d) =>
        9 + 2 + (d.U16(Int16Math.U(L.Robot376C + Int16Math.U(P(d) << 2))) <= 5 ? 5 : 63);

    /// <summary>
    /// 0EDE:1AAC(x, y, range) – the nearest other robot on the field (mode 10h) within <paramref name="range"/> cells in both
    /// directions: per player si = 0..3 except p, distances cx = |x − RobotCellX[si]| and dy = |y − RobotCellY[si]| (16-bit,
    /// signed comparisons), skipped when either exceeds the range; weight (larger − smaller)·5 + smaller·7; the first player
    /// with a weight below the best so far (start 2710h) wins. Returns its number or −1.
    /// </summary>
    // [ORIGINAL] 0EDE:1AAC
    // [ORIGINAL] 0EDE:1AAC instruction count: 9 to the loop, 2 + 1 per loop test that continues, 2 + 2 + 5 at the end; per player
    // 4 for p (+ 1 for the jump), 2 for the mode (+ 1), 11 to the x test, 3 or 2 for |dx|, 3 for the range (+ 1), 3 + 3 or 2 + 3
    // for |dy| (+ 1), 2 + 12 or 11 for the weight, 4 for the compare (+ 3 for a better one), 1 for the next
    public static short NearestEnemy(Dgroup d, short x, short y, short range, LogicCost? k = null)
    {
        short best = 0x2710, found = -1;
        k?.Charge(9 + 2 + 2 + 5);
        for (short si = 0; si <= 3; si++)
        {
            k?.Charge(2 + 1 + 4 + 1);
            if (P(d) == si)
            {
                k?.Charge(1);
                continue;
            }
            k?.Charge(2);
            if (d.U8(At(L.RobotPhaseMode, si)) != 0x10)
            {
                k?.Charge(1);
                continue;
            }
            short gx = d.S16(Word(L.RobotCellX, si)), gy = d.S16(Word(L.RobotCellY, si));
            short cx = x > gx ? Int16Math.S(x - gx) : Int16Math.S(gx - x);
            k?.Charge(11 + (x > gx ? 3 : 2) + 3);
            if (cx > range)
            {
                k?.Charge(1);
                continue;
            }
            short dy = y > gy ? Int16Math.S(y - gy) : Int16Math.S(gy - y);
            k?.Charge(3 + (y > gy ? 3 : 2) + 3);
            if (dy > range)
            {
                k?.Charge(1);
                continue;
            }
            short weight = cx > dy
                ? Int16Math.S(Int16Math.S((cx - dy) * 5) + Int16Math.S(dy * 7))
                : Int16Math.S(Int16Math.S((dy - cx) * 5) + Int16Math.S(cx * 7));
            k?.Charge(2 + (cx > dy ? 12 : 11) + 4);
            if (weight < best)
            {
                k?.Charge(3);
                best = weight;
                found = si;
            }
        }
        return found;
    }

    /// <summary>0EDE:1D67(turn) – <c>RobotTurn[p]</c> = low byte of <paramref name="turn"/>, then the object frame (22CF).</summary>
    // [ORIGINAL] 0EDE:1D67
    // [ORIGINAL] 0EDE:1D67 instruction count: 8 with the call of 22CF, 2 after it
    public static void SetTurn(Dgroup d, short turn, LogicCost? k = null)
    {
        k?.Charge(8 + 2);
        d.Set(At(L.RobotTurn, P(d)), unchecked((byte)turn));
        UpdateRobotFrame(d, k);
    }

    /// <summary>
    /// 0EDE:1DB2 – the panel of DS:37AA cleared (0535:095C, port of R10) and the bars of the three part pairs drawn (1DCF(0..2)).
    /// </summary>
    // [ORIGINAL] 0EDE:1DB2
    // [ORIGINAL] 0EDE:1DB2 instruction count: 4 with the call of 0535:095C, 2 to the loop, per pair 2 + 2 with the call of 1DCF
    // and 2, 2 + 3 at the end
    public static void DrawPanel(Dgroup d, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(4 + Lineup.Lineup.ClearPanelCost + 2 + 3 * (2 + 2 + 2) + 2 + 3);
        Lineup.Lineup.ClearPanel(d, new PanelCommands(commands));
        for (short si = 0; si <= 2; si++) DrawPartBar(d, si, commands, k);
    }

    /// <summary>
    /// 0EDE:1DCF(pair) – bar of part pair <paramref name="pair"/> in the panel: 1C68:0E87(PanelX[p] + 8, PanelY[p] + 4, pair).
    /// </summary>
    // [ORIGINAL] 0EDE:1DCF
    // [ORIGINAL] 0EDE:1DCF instruction count: 18 with the call of 1C68:0E87, 3 after it. 1C68:0E87 (core part in the battle,
    // the scene only enqueues its blits): 29 with 0B02 (38), + 17 for level 0, 4 at the end
    public static void DrawPartBar(Dgroup d, short pair, IList<CombatCommand> commands, LogicCost? k = null)
    {
        short level = RobotHelpers.PartPairAverage(d, pair);
        k?.Charge(18 + 3 + 29 + RobotHelpers.PartPairAverageCost + (level == 0 ? 17 : 0) + 4);
        short p = P(d);
        ushort x = Int16Math.U(d.S16(Word(LineupLayout.PanelX, p)) + 8);
        ushort y = Int16Math.U(d.S16(Word(LineupLayout.PanelY, p)) + 4);
        commands.Add(new CombatCommand(CombatCommandKind.PartBar, x, y, Int16Math.U(pair),
            Int16Math.U(RobotHelpers.PartPairAverage(d, pair))));
    }

    /// <summary>
    /// 0EDE:1DFF(part) – damage mark of part byte <paramref name="part"/> (0..5) in the panel: at x = PanelX[p] + (part/2)·12
    /// + 12, y = PanelY[p] + (part mod 2)·4 + 4Eh a rectangle 12 × 3 in colour 1; then, if w = RobotParts[6p + part]/10·2 is
    /// positive, w × 3 in colour PartBarColour[part] (signed idiv, 16-bit sums).
    /// </summary>
    // [ORIGINAL] 0EDE:1DFF
    // [ORIGINAL] 0EDE:1DFF instruction count: 59 with the first call of 0A96:04D7, 3 after it, 9 with the second and 1 when w is
    // positive, 5 for the return
    public static void DrawPartMark(Dgroup d, short part, IList<CombatCommand> commands, LogicCost? k = null)
    {
        short p = P(d);
        ushort x = Int16Math.U(d.S16(Word(LineupLayout.PanelX, p)) + Int16Math.S(Int16Math.Div(part, 2) * 0x0C) + 0x0C);
        ushort y = Int16Math.U(d.S16(Word(LineupLayout.PanelY, p)) + Int16Math.S(Int16Math.Mod(part, 2) << 2) + 0x4E);
        int row = Int16Math.S(p * 6);
        short w = Int16Math.S(d.U8(Int16Math.U(L.RobotParts + Int16Math.S(row + part))) / 10 << 1);
        k?.Charge(59 + 3 + (w > 0 ? 9 + 1 : 0) + 5);
        commands.Add(new CombatCommand(CombatCommandKind.FillRect, x, y, 0x0C, 3, 1));
        if (w > 0)
            commands.Add(new CombatCommand(CombatCommandKind.FillRect, x, y, Int16Math.U(w), 3,
                d.U8(At(RobotShopLayout.PartBarColour, part))));
    }

    /// <summary>
    /// 0EDE:1FC3 – up to two sparks around the robot of p: base (RobotX10[p]/10 + 1, RobotY10[p]/10), direction
    /// si = RobotDirection[p]; for each table SparkOffset1/SparkOffset2 a draw <c>random(3)</c>; if it is not 0, the pixel
    /// (base x + byte/16, base y + byte &amp; 0Fh) is lit in colour 0Eh where the draw page shows colour 6 (two draws always).
    /// </summary>
    // [ORIGINAL] 0EDE:1FC3
    // [ORIGINAL] 0EDE:1FC3 instruction count: 29 to the first draw, per spark 3 + random(3) + 3, 17 with the call of 23CD:06DE and
    // 4 after it when the draw is not 0 (the colour branch, 5 with the call of 0A96:03FB and 1, follows the pixel the output
    // layers read: theirs); 5 for the return
    public static void Sparks(Dgroup d, OriginalRandom random, IList<CombatCommand> commands, LogicCost? k = null)
    {
        short p = P(d);
        short bx = Int16Math.S(Int16Math.Div(d.S16(Word(L.RobotX10, p)), 10) + 1);
        short by = Int16Math.Div(d.S16(Word(L.RobotY10, p)), 10);
        short si = d.S16(Word(L.RobotDirection, p));
        k?.Charge(29 + 5);
        foreach (int table in (ReadOnlySpan<int>)[SparkOffset1, SparkOffset2])
        {
            if (k is not null) k.Charge(3 + OriginalRandom.Cost(random.Seed, 3) + 3);
            if (random.NextUndecided(3) == 0) continue;
            k?.Charge(17 + 4);
            byte offset = d.U8(At(table, si));
            ushort x = Int16Math.U(bx + (offset >> 4));
            ushort y = Int16Math.U(by + (offset & 0x0F));
            commands.Add(new CombatCommand(CombatCommandKind.PixelIfColour, x, y, SparkGround, SparkColour));
        }
    }

    /// <summary>
    /// 0EDE:2284 – robot object p + 4 to the robot: x (+14h) = RobotX10[p]/10, y (+16h) = RobotY10[p]/10 (signed idiv).
    /// </summary>
    // [ORIGINAL] 0EDE:2284
    // [ORIGINAL] 0EDE:2284 instruction count: 36 (straight-line)
    public static void PlaceRobotObject(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(36);
        short p = P(d);
        short obj = Int16Math.S(p + 4);
        d.Set(Object(obj, 0x14), Int16Math.Div(d.S16(Word(L.RobotX10, p)), 10));
        d.Set(Object(obj, 0x16), Int16Math.Div(d.S16(Word(L.RobotY10, p)), 10));
    }

    /// <summary>
    /// 0EDE:22CF – frame (+18h) of robot object p + 4: 13h − HitFlash[p] while that byte is not 0, else 12h + RobotTurn[p]
    /// while that is not 0, else RobotDirection[p] (bytes unsigned).
    /// </summary>
    // [ORIGINAL] 0EDE:22CF
    // [ORIGINAL] 0EDE:22CF instruction count: 8 to the flash test, 9 with a flash; else 5 for the turn, 8 with a turn or 5;
    // 9 to store and return
    public static void UpdateRobotFrame(Dgroup d, LogicCost? k = null)
    {
        short p = P(d);
        byte flash = d.U8(At(L.HitFlash, p)), turn = d.U8(At(L.RobotTurn, p));
        k?.Charge(8 + 9 + (flash != 0 ? 9 : 5 + (turn != 0 ? 8 : 5)));
        short frame = flash != 0 ? Int16Math.S(0x13 - flash)
            : turn != 0 ? Int16Math.S(turn + 0x12)
            : d.S16(Word(L.RobotDirection, p));
        d.Set(Object(Int16Math.S(p + 4), 0x18), frame);
    }

    /// <summary>0EDE:2333 – robot object p + 4 hidden (21AF:045E: byte +0 = 0).</summary>
    // [ORIGINAL] 0EDE:2333
    // [ORIGINAL] 0EDE:2333 instruction count: 7 with the call of 21AF:045E (9), 3 after it
    public static void HideRobot(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(7 + Lineup.Lineup.HideObjectCost + 3);
        HideObject(d, Int16Math.S(P(d) + 4));
    }

    /// <summary>
    /// 0EDE:235F – shot object p to the shot: x (+14h) = ShotX10[p]/10, y (+16h) = ShotY10[p]/10 (signed idiv).
    /// </summary>
    // [ORIGINAL] 0EDE:235F
    // [ORIGINAL] 0EDE:235F instruction count: 36 (straight-line)
    public static void PlaceShotObject(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(36);
        short p = P(d);
        d.Set(Object(p, 0x14), Int16Math.Div(d.S16(Word(L.ShotX10, p)), 10));
        d.Set(Object(p, 0x16), Int16Math.Div(d.S16(Word(L.ShotY10, p)), 10));
    }

    /// <summary>0EDE:23AA – shot object p hidden (21AF:045E).</summary>
    // [ORIGINAL] 0EDE:23AA
    // [ORIGINAL] 0EDE:23AA instruction count: 6 with the call of 21AF:045E (9), 3 after it
    public static void HideShot(Dgroup d, LogicCost? k = null)
    {
        k?.Charge(6 + Lineup.Lineup.HideObjectCost + 3);
        HideObject(d, P(d));
    }

    /// <summary>21AF:045E(object) – object inactive: byte +0 of its record = 0 (core part; the scene reads the record).</summary>
    // [ORIGINAL] 21AF:045E
    private static void HideObject(Dgroup d, short obj) => d.Set(Object(obj, 0), (byte)0);

    /// <summary>1E7E:08D3(x, y) – empty cell: 1E7E:0DB3(8, 28h, x, y, 0) (port of R10, writes the grid and one blit).</summary>
    // [ORIGINAL] 1E7E:08D3
    // [ORIGINAL] 1E7E:08D3 instruction count: 11 with the call of 0DB3, 3 after it
    public static void ClearCell(Dgroup d, ushort x, ushort y, IList<CombatCommand> commands, LogicCost? k = null)
    {
        k?.Charge(11 + FieldCells.CellCost(y) + 3);
        var cell = new List<FieldCommand>(1);
        FieldCells.Cell(d, 8, 0x28, x, y, 0, cell);
        foreach (var c in cell) commands.Add(new CombatCommand(CombatCommandKind.Blit8, c.A, c.B, c.C, c.D, c.E));
    }

    /// <summary>
    /// 1E7E:0E21(x, y) – one draw <c>random(1)</c> (0 or 1) picks the image s = 8·draw; masked blit 0A96:013B(s, 20h, s + 60h,
    /// 3Fh, 8, 8, x, y).
    /// </summary>
    // [ORIGINAL] 1E7E:0E21
    // [ORIGINAL] 1E7E:0E21 instruction count: 6 + random(1) + 20 with the call of 0A96:013B, 4 after it (the tail past the listing:
    // mov ax 20h, push, push si, call, add sp, pop si, pop bp, retf)
    public static void Debris(OriginalRandom random, ushort x, ushort y, IList<CombatCommand> commands, LogicCost? k = null)
    {
        if (k is not null) k.Charge(6 + OriginalRandom.Cost(random.Seed, 1) + 20 + 4);
        ushort s = Int16Math.U(random.NextUndecided(1) << 3);
        commands.Add(new CombatCommand(CombatCommandKind.MaskedBlit, s, 0x20, Int16Math.U(s + 0x60), 0x3F, 8, 8, x, y));
    }
}

/// <summary>
/// Takes the requests of the R10 panel routines (0535:095C/0AE1/0B3F, 0EDE:1EA8/1F3F) into the battle's command list:
/// filled rectangles, outlines and numbers. Any other request is an error.
/// </summary>
public sealed class PanelCommands(IList<CombatCommand> commands, LogicCost? cost = null) : ILineupOutput
{
    /// <summary>Computing time of the panel routines that count their own work (0535:0AE1), or null (#429).</summary>
    public LogicCost? Cost => cost;

    public void Emit(LineupEvent e)
    {
        var a = e.Args;
        CombatCommand c = (e.Kind, a.Length) switch
        {
            (LineupEventKind.FillRect, 5) => new(CombatCommandKind.FillRect, U(a[0]), U(a[1]), U(a[2]), U(a[3]), U(a[4])),
            (LineupEventKind.Frame, 5) => new(CombatCommandKind.Frame, U(a[0]), U(a[1]), U(a[2]), U(a[3]), U(a[4])),
            (LineupEventKind.Number, 7) => new(CombatCommandKind.Number, U(a[0]), U(a[1]), U(a[2]), U(a[3]), U(a[4]), U(a[5]),
                U(a[6])),
            _ => throw new InvalidOperationException($"Panel routine emitted {e}, not a rectangle, frame or number."),
        };
        commands.Add(c);
    }

    private static ushort U(short v) => Int16Math.U(v);

    public void Emit(FieldEvent e) => throw new InvalidOperationException($"Panel routine emitted {e}.");

    public void ComputerTurn(Dgroup d, short x, short y) => throw new InvalidOperationException("Not used by the panel routines.");
}
