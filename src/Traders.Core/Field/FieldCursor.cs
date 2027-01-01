using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;

namespace Traders.Core.Field;

/// <summary>What the cursor step hands to the outside: drawing and sound requests and the computer's turn.</summary>
public enum FieldEventKind
{
    /// <summary>0609:0C73 – redraw the selected kind of the player (no arguments; reads DS:2E94 and others).</summary>
    DrawSelection,
    /// <summary>0609:1854(x, y) – draw the player's rank icon (reads DS:3D42).</summary>
    DrawRank,
    /// <summary>0A96:0030 with six arguments from 0609:1B72 – one step of the time bar.</summary>
    DrawCommand,
    /// <summary>21A7:0054(a, b) – sound request to the sound driver.</summary>
    Sound,

    // Planting phase 0609:0004 (finding docs/routines/0609_0004_anbau.md). Drawing routines of segment 0609 and the
    // output layers called by the phase, in the original's order; none of them changes game state.

    /// <summary>186C:0002(n) – load picture n (the step handler records it with ImageTable.RecordLoad).</summary>
    LoadImage,
    /// <summary>21AF:000D – object tables (the core part, all objects inactive, is done by the core).</summary>
    InitObjects,
    /// <summary>21AF:04CD – restore records of all objects cleared.</summary>
    ResetObjectRestore,
    /// <summary>21AF:022B(object, x1, y1, x2, y2) – save buffers of an object.</summary>
    ObjectBuffers,
    /// <summary>21AF:00CA(object, frame, x, y, mx, my) – image and mask pointer of an object frame.</summary>
    ObjectImage,
    /// <summary>21AF:0412(object, frame) – object shown (frame and active flag are set by the core).</summary>
    ShowObject,
    /// <summary>21FD:037D(rgb12) – fade out to a colour.</summary>
    FadeOut,
    /// <summary>21FD:026C(offset) – base palette from the loaded palette (far pointer DS:offset).</summary>
    BasePalette,
    /// <summary>21FD:02C9(index, rgb12) – one colour of the base palette.</summary>
    PaletteColour,
    /// <summary>21FD:0329 – fade in.</summary>
    FadeIn,
    /// <summary>0A96:001B – empty the command list.</summary>
    ClearList,
    /// <summary>0A96:06A8 – execute the command list.</summary>
    RunList,
    /// <summary>0A96:0C3F(page) – copy the drawn page to the shown one (the page is the output layers').</summary>
    ShowPage,
    /// <summary>21FD:060D – execute the list, flip the pages, execute the list again.</summary>
    ListOnBothPages,
    /// <summary>0609:1ED9 – background tiles.</summary>
    DrawBackground,
    /// <summary>0609:1256(x, y, w, h) – frame.</summary>
    DrawFrame,
    /// <summary>0609:13C5(x, y, w, h, draws…) – border of the field; the core's random(1) results follow, top and bottom per column.</summary>
    DrawBorder,
    /// <summary>0609:1C83(x, y) – one field (nothing outside the field).</summary>
    DrawField,
    /// <summary>0609:1CB1(x, y) – a field and its four neighbours.</summary>
    DrawFieldAndNeighbours,
    /// <summary>0609:1A03 – terrain picture under the cursor of the player at turn and the purchase marker.</summary>
    DrawPanel,
    /// <summary>0609:1A97 – clears the purchase marker of the player at turn.</summary>
    DrawPurchaseUsed,
    /// <summary>0609:1AC0 – time bar of the player at turn.</summary>
    DrawPlayer,
    /// <summary>0609:0204 as a whole – status lines (weather and limits, or the free-field notice), then 21FD:060D; the core yields its frames.</summary>
    DrawStatus,
    /// <summary>21FD:051F – flip the pages.</summary>
    FlipPages,
    /// <summary>23CD:071C(page) – restore the backgrounds of the objects (page of the output layers).</summary>
    RestoreObjects,
    /// <summary>23CD:06E9(page) – draw the objects (page of the output layers).</summary>
    DrawObjects,
    /// <summary>21FD:0185(count) – wait for count retraces (count as a long: low word, high word).</summary>
    Delay,
    /// <summary>21FD:0665 – last frame of the field: flip, restore, list, objects.</summary>
    LastFrame,
}

/// <summary>A request of the field layer to scene or sound output, with the original's arguments in call order.</summary>
public sealed record FieldEvent(FieldEventKind Kind, params short[] Args)
{
    public override string ToString() => $"{Kind}({string.Join(", ", Args)})";
}

/// <summary>Receiver of the cursor step's outputs.</summary>
public interface IFieldOutput
{
    /// <summary>
    /// 135D:000E(x, y) – the computer chooses its action for the cursor at (x, y). Not part of this port (computer player);
    /// called synchronously before the action is evaluated, so an implementation may set DS:3308.
    /// </summary>
    void ComputerTurn(Dgroup d, short x, short y);

    void Emit(FieldEvent e);

    /// <summary>The field (x, y) has an HQ that blocks the way up from it and down onto it (every HQ in the original; <see cref="HqAnywhere.Blocks"/>).</summary>
    bool HqBlocks(Dgroup d, short x, short y) => d.U8(Int16Math.U(FieldGrid.Kind + Int16Math.U(Int16Math.S(x * 6) + y))) == 4;
}

/// <summary>
/// Cursor logic of the field (finding docs/routines/0609_047B_cursor.md): one step of the player at turn DS:37AA – the
/// computer's choice, the action of DS:3308 (move the cursor or change the selected kind), the time unit used per move and
/// the idle blink. Works on the data segment; drawing and sound are emitted as <see cref="FieldEvent"/>s.
/// </summary>
public static class FieldCursor
{
    // DS offsets (docs/analyse/DATENLAYOUT.md, section of lane spielfeld).
    public const int CursorX = 0x304E;        // sbyte[4]
    public const int CursorY = 0x305A;        // sbyte[4]
    public const int Action = 0x3308;         // sbyte[4], 0 right, 1 left, 2 up, 3 down (from 0E9E)
    public const int Mode = 0x43B2;           // byte[4], 4 = choosing the kind, 6 = done
    public const int Direction = 0x4BCA;      // word[4], last move 0 right, 1 left, 2 up, 3 down
    public const int MoveTimer = 0x3022;      // word[4], 0x11 horizontal / 0x0C vertical after a move
    public const int MoveFrame = 0x4BD2;      // word[4]
    public const int Selection = 0x2E94;      // sbyte[4], selected kind -1..4
    public const int Terrain = 0x45DA;        // byte[9*6], 3 skips kind 3 in the selection
    public const int TimeLimit = 0x45BA;      // byte, 0 = no time limit
    public const int NoTime = 0x1582;         // byte, 1 = moves cost no time
    public const int TimeLeft = 0x4520;       // word[4], time units left
    public const int Finished = 0x3CE6;       // byte, counted down when a player runs out of time
    public const int Blink = 0x00E0;          // byte[4], blink countdown
    public const int Sprite = 0x330C;         // byte[26*n], sprite records of 26 bytes, +0 = visible
    public const int SpriteFrame = 0x3324;    // word in the same records
    public const int MoveDelay = 0x3786;      // dword[4] (0E9E)

    private static int P(Dgroup d) => d.S8(FieldGrid.CurrentPlayer);
    private static int At(int offset) => Int16Math.U(offset);

    /// <summary>0609:047B – one cursor step of the player at turn.</summary>
    // [ORIGINAL] 0609:047B
    public static void Step(Dgroup d, OriginalRandom random, IFieldOutput output) => Step(d, random, output, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:047B instruction count: 21 to the computer test, 5 for the call of 135D:000E, 5 to the mode test; mode 4
    // 6 + 0B8E, else 8 to the action test, 2 for the jump table, per action its bound test (right, down 9; left, up 5), up and
    // down 6 for the HQ test, 19 for a step, 1 for the jump; 6 for the timer test, 2 + 0EA1 or 1 + 215E; 4 for the return.
    // The computer's turn 135D:000E is charged by the host (PlantingHost.ComputerTurn, PlantingAi.ComputerTurn).
    public static void Step(Dgroup d, OriginalRandom random, IFieldOutput output, LogicCost? cost)
    {
        int p = P(d);
        short x = d.S8(At(CursorX + p)), y = d.S8(At(CursorY + p));
        cost?.Charge(21);
        if (d.U8(At(DgroupLayout.IsComputer + p)) == 1)
        {
            cost?.Charge(5);
            output.ComputerTurn(d, x, y);
        }
        p = P(d);
        cost?.Charge(5);
        if (d.U8(At(Mode + p)) == 4)
        {
            cost?.Charge(6 + 4);
            ChangeSelection(d, x, y, output, cost);
            return;
        }
        cost?.Charge(8);
        switch ((ushort)d.S8(At(Action + p)))
        {
            case 0: // right
                cost?.Charge(2 + 9 + 1);
                if (d.S8(At(CursorX + p)) < Int16Math.S(d.S16(FieldGrid.Columns) - 1))
                    Move(d, p, CursorX, 0, 0x11, 8, +1, cost);
                break;
            case 1: // left
                cost?.Charge(2 + 5 + 1);
                if (d.S8(At(CursorX + p)) > 0) Move(d, p, CursorX, 1, 0x11, 8, -1, cost);
                break;
            case 2: // up; an HQ on the cursor's own field blocks
                cost?.Charge(2 + 5 + 1);
                if (d.S8(At(CursorY + p)) > 0)
                {
                    cost?.Charge(6);
                    if (!output.HqBlocks(d, x, y)) Move(d, p, CursorY, 2, 0x0C, 0x0B, -1, cost);
                }
                break;
            case 3: // down; an HQ on the field below blocks
                cost?.Charge(2 + 9 + 1);
                if (d.S8(At(CursorY + p)) < Int16Math.S(d.S16(FieldGrid.Rows) - 1))
                {
                    cost?.Charge(6);
                    if (!output.HqBlocks(d, x, Int16Math.S(y + 1))) Move(d, p, CursorY, 3, 0x0C, 1, +1, cost);
                }
                break;
            default:
                cost?.Charge(1);
                break;
        }
        cost?.Charge(6 + 4);
        if (d.S16(At(MoveTimer + 2 * p)) != 0)
        {
            cost?.Charge(2);
            UseTime(d, output, cost);
        }
        else
        {
            cost?.Charge(1);
            Idle(d, random, cost);
        }
    }

    private static void Move(Dgroup d, int p, int coordinate, short direction, short timer, short frame, int delta, LogicCost? cost)
    {
        cost?.Charge(19);
        Move(d, p, coordinate, direction, timer, frame, delta);
    }

    private static void Move(Dgroup d, int p, int coordinate, short direction, short timer, short frame, int delta)
    {
        d.Set(At(Direction + 2 * p), direction);
        d.Set(At(MoveTimer + 2 * p), timer);
        d.Set(At(MoveFrame + 2 * p), frame);
        int at = At(coordinate + p);
        d.Set(at, unchecked((byte)(d.U8(at) + delta)));
    }

    /// <summary>0609:0B8E(x, y) – actions 2 and 3 step the selected kind down or up.</summary>
    // [ORIGINAL] 0609:0B8E
    public static void ChangeSelection(Dgroup d, short x, short y, IFieldOutput output) => ChangeSelection(d, x, y, output, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:0B8E instruction count: 9 to the first action test; action 2: 11 + 0BEA + 4; action 3: 2 + 11 + 0BEA + 4;
    // others 2 + 1 + 2
    public static void ChangeSelection(Dgroup d, short x, short y, IFieldOutput output, LogicCost? cost)
    {
        int p = P(d);
        short action = d.S8(At(Action + p));
        cost?.Charge(9 + (action == 2 ? 11 + 4 : action == 3 ? 2 + 11 + 4 : 2 + 1 + 2));
        if (action == 2) StepSelection(d, d.S8(At(Selection + p)), -1, x, y, output, cost);
        else if (action == 3) StepSelection(d, d.S8(At(Selection + p)), 1, x, y, output, cost);
    }

    /// <summary>
    /// 0609:0BEA(kind, step, x, y) – next kind: kind 3 is skipped on terrain 3, kind 4 (HQ) unless a neighbour field is
    /// foreign; outside −1..4 nothing changes. Otherwise store it, redraw, set the move delay to 4 and play sound (1, 14).
    /// </summary>
    // [ORIGINAL] 0609:0BEA
    public static void StepSelection(Dgroup d, short kind, short step, short x, short y, IFieldOutput output) =>
        StepSelection(d, kind, step, x, y, output, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:0BEA instruction count: 7 to the test for kind 3, 7 more for the terrain test (1 to skip); 2 for the test
    // for kind 4, 3 + 0F0D + 4 for the neighbour test (1 to skip); 2 for the lower bound (below: 1), 2 for the upper (above:
    // 1); a new kind 20 with the sound call (and 21A7:0054); 3 for the return.
    public static void StepSelection(Dgroup d, short kind, short step, short x, short y, IFieldOutput output, LogicCost? cost)
    {
        kind = Int16Math.S(kind + step);
        cost?.Charge(7 + 2 + 2 + 3);
        if (kind == 3)
        {
            cost?.Charge(7);
            if (d.U8(At(Terrain + Int16Math.S(x * 6) + y)) == 3)
            {
                cost?.Charge(1);
                kind = Int16Math.S(kind + step);
            }
        }
        if (kind == 4)
        {
            cost?.Charge(3 + 4);
            if (!HasForeignNeighbour(d, x, y, cost))
            {
                cost?.Charge(1);
                kind = Int16Math.S(kind + step);
            }
        }
        if (kind < -1)
        {
            cost?.Charge(1);
            return;
        }
        cost?.Charge(2);
        if (kind > 4)
        {
            cost?.Charge(1);
            return;
        }
        cost?.Charge(20 - 2);
        int p = P(d);
        d.Set(At(Selection + p), unchecked((byte)kind));
        cost?.Charge(SelectionCost(d));
        output.Emit(new FieldEvent(FieldEventKind.DrawSelection));
        p = P(d);
        d.Set(At(MoveDelay + 4 * p), (short)4);
        d.Set(At(MoveDelay + 4 * p + 2), (short)0);
        cost?.ChargeSound(SoundCost.Effect(d));
        cost?.Charge(2);
        output.Emit(new FieldEvent(FieldEventKind.Sound, 1, 0x0E));
    }

    /// <summary>
    /// Own instructions of 0609:0C73 (the selection's picture, with 18E5, 193C, 1978, 0D02, 1912 and 0DF9) for the data segment
    /// after the new selection is stored; the list entries of 0A96 it calls are charged by the output (computing time, #429).
    /// </summary>
    // [ORIGINAL] 0609:0C73 instruction count: 4 with the calls of 18E5 (22) and 193C (29), 7 to the first kind test; kind -1
    // 17, kind 3 2 + 1 + 1978 + 1, kind 4 4 + 21, else 4 + 1 + 1 + 0D02 + 1; 2 for the return. 1978: 5, per rocket 8 for the
    // test, 2 and 25 (from the sixth) or 23, 1 for the increment; 8 + 3 at the end. 0D02: 112 with two calls of 1912 (19
    // each) and two of 0DF9: 16 (a full bar: 1 more), 11, 2 for more product than stock, else 4 and 2 or 1, 16, 19 when the
    // bar's mark is shown (at most 30), 5 for the return
    public static long SelectionCost(Dgroup d)
    {
        int p = P(d);
        sbyte kind = d.S8(At(Selection + p));
        long n = 4 + 22 + 29 + 7 + 2;
        switch (kind)
        {
            case -1: return n + 17;
            case 3:
                short rockets = d.S16(At(0x4BAC + 2 * p));
                n += 2 + 1 + 1 + 5 + 8 + 3;
                for (short i = 0; i <= Int16Math.S(rockets - 1); i++) n += 8 + 2 + (i > 4 ? 25 : 23) + 1;
                return n;
            case 4: return n + 4 + 21;
        }
        n += 4 + 1 + 1 + 1 + 112 + 2 * 19;
        short unit = d.S8(0x2F26);
        // [APPROX] A unit of 0 or -1 would make the original's idiv fault (never set in a game); the bars are then not charged.
        if (unit is 0 or -1) return n;
        int ware = d.S8(At(0x08E7 + kind)), other = d.S8(At(0x08E4 + kind));
        short Stock(int w) => d.S16(At(0x3CF4 + Int16Math.S(p * 8) + Int16Math.S(w * 2)));
        short Fields(int k) => Int16Math.S(d.S8(At(0x2EE7 + Int16Math.S(p * 4) + k)) * unit);
        return n + BarCost(Stock(ware), Fields(other), d.S8(0x48A2), unit) + BarCost(Stock(other), Fields(kind), unit, unit);
    }

    /// <summary>Own instructions of 0609:0DF9(stock, product, limit, y) (a bar of the selection's picture), return included.</summary>
    private static long BarCost(short stock, short product, short limit, short unit)
    {
        long n = 16 + (Int16Math.S(Int16Math.Div(stock, unit) + 1) > 0x1F ? 1 : 0) + 11;
        n += product > stock ? 2 : 4 + (Int16Math.S(product + limit) > stock ? 2 : 1);
        return n + 16 + (Int16Math.Div(product, unit) <= 0x1E ? 19 : 0) + 5;
    }

    /// <summary>0609:0F0D(x, y) – 1 if one of the four neighbours (right, left, below, above) is foreign (0F70).</summary>
    // [ORIGINAL] 0609:0F0D
    public static bool HasForeignNeighbour(Dgroup d, short x, short y) => HasForeignNeighbour(d, x, y, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:0F0D instruction count: 6, per neighbour tested 9 + 0F70, 2 for the result, 4 for the return
    public static bool HasForeignNeighbour(Dgroup d, short x, short y, LogicCost? cost)
    {
        cost?.Charge(6 + 2 + 4);
        bool Test(short nx, short ny)
        {
            cost?.Charge(9);
            return IsForeign(d, nx, ny, cost);
        }
        return Test(Int16Math.S(x + 1), y) || Test(Int16Math.S(x - 1), y) || Test(x, Int16Math.S(y + 1)) || Test(x, Int16Math.S(y - 1));
    }

    /// <summary>0609:0F70(x, y) – 1 if the field is inside and not owned by the player at turn.</summary>
    // [ORIGINAL] 0609:0F70
    public static bool IsForeign(Dgroup d, short x, short y) => IsForeign(d, x, y, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:0F70 instruction count: 5 + 10A7 + 4, outside 4, inside 12; 10A7 4, 4 per coordinate bound tested and
    // 4 for the result (18 when all four are tested)
    public static bool IsForeign(Dgroup d, short x, short y, LogicCost? cost)
    {
        if (cost is not null)
        {
            short columns = d.S16(FieldGrid.Columns), rows = d.S16(FieldGrid.Rows);
            long inside = x < 0 ? 8 : Int16Math.S(columns - 1) < x ? 12 : y < 0 ? 14 : 18;
            cost.Charge(5 + inside + 4 + (FieldGrid.Inside(d, x, y) ? 12 : 4));
        }
        return FieldGrid.Inside(d, x, y) && d.U8(At(FieldGrid.Owner + Int16Math.S(x * 6) + y)) != d.U8(FieldGrid.CurrentPlayer);
    }

    /// <summary>
    /// 0609:0EA1 – a move costs one time unit if the time limit is on: none left ends the player's turn (0EDD, AL = 0),
    /// otherwise one unit is taken (1B72(−1)). AL = 1 in all other cases.
    /// </summary>
    // [ORIGINAL] 0609:0EA1
    public static bool UseTime(Dgroup d, IFieldOutput output) => UseTime(d, output, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:0EA1 instruction count: without time 8, without a limit 10; out of time 17 + 0EDD (21 + 21BA 9 + 21AF:045E
    // 9 + 1854); else 20 + 1B72
    public static bool UseTime(Dgroup d, IFieldOutput output, LogicCost? cost)
    {
        if (d.U8(NoTime) == 1)
        {
            cost?.Charge(8);
            return true;
        }
        if (d.U8(TimeLimit) == 0)
        {
            cost?.Charge(10);
            return true;
        }
        if (d.S16(At(TimeLeft + 2 * P(d))) == 0)
        {
            cost?.Charge(17 + FieldPictureCost.OutOfTime(d));
            OutOfTime(d, output);
            return false;
        }
        cost?.Charge(20);
        TimeBar(d, -1, output, cost);
        return true;
    }

    /// <summary>0609:0EDD – out of time: one finished player more, mode 6, cursor sprite off (21BA), rank icon drawn.</summary>
    // [ORIGINAL] 0609:0EDD
    public static void OutOfTime(Dgroup d, IFieldOutput output)
    {
        d.Set(Finished, unchecked((byte)(d.U8(Finished) - 1)));
        d.Set(At(Mode + P(d)), (byte)6);
        HideCursor(d);
        output.Emit(new FieldEvent(FieldEventKind.DrawRank, Int16Math.S((P(d) << 6) + 0x20), 6));
    }

    /// <summary>0609:21BA – 21AF:045E(player): clears the visible byte of the player's cursor sprite record.</summary>
    // [ORIGINAL] 0609:21BA
    // [ORIGINAL] 21AF:045E
    public static void HideCursor(Dgroup d) => d.Set(At(Sprite + Int16Math.S(P(d) * 0x1A)), (byte)0);

    /// <summary>
    /// 0609:1B72(step) – draws one cell of the time bar (cell index = time left, +1 when growing; colour from the player when
    /// growing, F1h when shrinking) and adds the step to the time left.
    /// </summary>
    // [ORIGINAL] 0609:1B72
    public static void TimeBar(Dgroup d, sbyte step, IFieldOutput output) => TimeBar(d, step, output, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:1B72 instruction count: 11 to the step test, growing 9, else 1; 23 with the call of 0A96:0030, 1 + 8 + 4
    public static void TimeBar(Dgroup d, sbyte step, IFieldOutput output, LogicCost? cost)
    {
        cost?.Charge(11 + (step == 1 ? 9 : 1) + 23 + 1 + 8 + 4);
        int p = P(d);
        short cell = d.S16(At(TimeLeft + 2 * p));
        short colour;
        if (step == 1)
        {
            cell = Int16Math.S(cell + 1);
            colour = Int16Math.S((p << 3) + 0xD1);
        }
        else colour = 0xF1;
        output.Emit(new FieldEvent(FieldEventKind.DrawCommand, 0x110, Int16Math.S(colour + cell % 8), 0x10, 1,
            Int16Math.S((p << 6) + 0x10), Int16Math.S(0x2F - cell)));
        int at = At(TimeLeft + 2 * P(d));
        d.Set(at, Int16Math.S(d.S16(at) + step));
    }

    /// <summary>
    /// 0609:215E – idle: a running blink counts down and sets the sprite frame (counter mod 2) · 2; otherwise random(200) = 0
    /// starts a new blink of 19 steps.
    /// </summary>
    // [ORIGINAL] 0609:215E
    public static void Idle(Dgroup d, OriginalRandom random) => Idle(d, random, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:215E instruction count: 7 to the blink test, a running blink 22 + 2; else 3 + 21FD:01BA(200) + 3, 4 to
    // start a blink, 2
    public static void Idle(Dgroup d, OriginalRandom random, LogicCost? cost)
    {
        int p = P(d);
        if (d.U8(At(Blink + p)) != 0)
        {
            cost?.Charge(7 + 22 + 2);
            d.Set(At(Blink + p), (byte)(d.U8(At(Blink + p)) - 1));
            int frame = d.U8(At(Blink + P(d))) % 2 * 2;
            d.Set(At(SpriteFrame + Int16Math.S(P(d) * 0x1A)), (short)frame);
            return;
        }
        cost?.Charge(7 + 3 + OriginalRandom.Cost(random.Seed, 200) + 3 + 2);
        if (random.Next(200) == 0)
        {
            cost?.Charge(4);
            d.Set(At(Blink + P(d)), (byte)0x13);
        }
    }
}
