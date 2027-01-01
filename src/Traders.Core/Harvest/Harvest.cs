using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Rules;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.Core.Week;

namespace Traders.Core.Harvest;

/// <summary>
/// Harvest of the week 22A3:02D3 (call 16 of the week loop; finding docs/routines/22A3_02D3_ernte.md): the field is shown
/// again, the weather notice is typed, then every player's cursor walks over his fields in reading order (column by column
/// within a row) and collects the yield of DS:48F4 (computed by 22A3:0003) into the stock DS:3CF4, capped at 999. A human
/// player advances with "right" (action 0) or, after "fire" (action 0Ah), automatically like the computer. Works on the
/// data segment like the original; drawing and sound are emitted as events in the original's order (<see cref="IHarvestHost"/>),
/// the random draws of the field border (0609:13C5) are done here. Every yielded <see cref="FieldWait"/> is one frame.
/// </summary>
public static class Harvest
{
    // DS offsets (docs/analyse/DATENLAYOUT.md, section of lane ernte).
    public const int Counter = 0x57E8;     // word[4], frames of the running collection (the bar grows by one per frame)
    public const int Automatic = 0x57F4;   // byte[4], 1 = advance without a key (computer, or after action 0Ah)
    public const int Yield = DgroupLayout.ProductionResult; // byte[x·1Ah + y], yield per field (22A3:0003)
    public const int Kind = DgroupLayout.LoopWare;          // word, kind of the field being collected (also the loop of 0340)
    public const int WeatherLines = 0x3BA4;                 // far pointer[6][3], weather notice (text entries F6h + 3·weather)
    public const int ColourOfPlayer = 0x00C8;               // word[4], colour of the player's bar

    /// <summary>Modes DS:43B2 of the harvest: 7 waiting for the next field, 8 collecting, 6 done.</summary>
    public const byte Waiting = 7, Collecting = 8, Done = 6;

    /// <summary>Upper bound of a stock (3E7h).</summary>
    public const short StockLimit = 999;

    private static int P(Dgroup d) => d.S8(FieldGrid.CurrentPlayer);
    private static int At(int offset) => Int16Math.U(offset);
    private static int Cell(int x, int y) => Int16Math.U(Int16Math.S(x * 6) + y);
    private static int YieldCell(int x, int y) => Int16Math.U(Int16Math.S(x * 0x1A) + y);
    private static int StockOf(int p, int kind) => At(DgroupLayout.Stock + Int16Math.S((p << 3) + Int16Math.S(kind << 1)));
    private static short PanelX(int p, int add) => Int16Math.S((p << 6) + add);

    private static void Emit(IHarvestHost h, FieldEventKind k, params short[] args) => h.Emit(new FieldEvent(k, args));
    private static void Emit(IHarvestHost h, HarvestEventKind k, params short[] args) => h.Emit(new HarvestEvent(k, args));

    private static void ForPlayers(Dgroup d, Action<int> body)
    {
        for (d.Set(FieldGrid.CurrentPlayer, (sbyte)0); d.S8(FieldGrid.CurrentPlayer) < 4;
             d.Set(FieldGrid.CurrentPlayer, unchecked((sbyte)(d.S8(FieldGrid.CurrentPlayer) + 1))))
            body(P(d));
    }

    private static IEnumerable<FieldWait> ForPlayersFrames(Dgroup d, Func<int, IEnumerable<FieldWait>> body)
    {
        for (d.Set(FieldGrid.CurrentPlayer, (sbyte)0); d.S8(FieldGrid.CurrentPlayer) < 4;
             d.Set(FieldGrid.CurrentPlayer, unchecked((sbyte)(d.S8(FieldGrid.CurrentPlayer) + 1))))
            foreach (var w in body(P(d))) yield return w;
    }

    /// <summary>
    /// The whole harvest 22A3:02D3 frame by frame: picture, cursor objects, fade-out to 007h, the board 0609:1BE5 with its
    /// border draws, four players on the field, palette, fade-in, the weather notice 22A3:08C1, the panels 22A3:0340, sound
    /// (0, 17h), the collection loop 22A3:0426, sound (0, 0).
    /// </summary>
    // [ORIGINAL] 22A3:02D3
    // [ORIGINAL] 22A3:02D3 instruction count: 9 to the call of 21FD:037D (with the load 186C:0002 and 0609:1F2D, a load pause,
    // not counted); pop, call 1BE5 (2); mov, push ds, mov, push, call 21FD:026C, pop, pop, call 11E7 (8); call 0329 (1);
    // call 08C1, call 0340 (1 each); call 0A96:001B, mov, push, xor, push, call 21A7:0054 (6), pop, pop, call 0426 (3); xor,
    // push, xor, push, call 21A7:0054 (5), pop, pop, pop bp, retf (4)
    public static IEnumerable<FieldWait> Run(Dgroup d, OriginalRandom random, IHarvestHost host)
    {
        var c = host.Cost;
        var field = new FieldOutput(host);
        c?.Charge(9);
        Emit(host, FieldEventKind.LoadImage, d.S16(Planting.PictureNumber));
        Planting.CursorObjects(d, field);
        Emit(host, FieldEventKind.FadeOut, 7);
        foreach (var w in Planting.Fade(d, 4)) yield return w;
        c?.Charge(2);
        foreach (var w in Planting.BoardFrames(d, random, field, c)) yield return w;
        if (c is not null) c.Charge(8 + Planting.PaletteCopyCost + Planting.WeatherColoursCost(d) + 1);
        d.Set(Planting.Players, (byte)4);
        Emit(host, FieldEventKind.BasePalette, 0xA8);
        Planting.WeatherColours(d, field);
        Emit(host, FieldEventKind.FadeIn);
        foreach (var w in Planting.Fade(d, 3)) yield return w;
        c?.Charge(1);
        foreach (var w in NoticeFrames(d, host)) yield return w;
        c?.Charge(1);
        foreach (var w in PanelsFrames(d, host)) yield return w;
        c?.Charge(6);
        Emit(host, FieldEventKind.ClearList);
        c?.ChargeSound(SoundCost.Effect(d));
        Emit(host, FieldEventKind.Sound, 0, 0x17);
        c?.Charge(3);
        foreach (var w in CollectFrames(d, host)) yield return w;
        // the stop (0, 0) is no effect command of the host's sound: counted without a point in the work
        if (c is not null) c.Charge(5 + SoundCost.Effect(d) + 4);
        Emit(host, FieldEventKind.Sound, 0, 0);
    }

    /// <summary>
    /// 22A3:08C1: font 1, the three lines of the weather notice typed at (0, 14h) centred in 140h (colour 9, five retraces
    /// per character), font 0, 50h retraces, then the notice area (10h, 6, 120h, 2Bh) tiled over and shown on both pages.
    /// </summary>
    // [ORIGINAL] 22A3:08C1
    // [ORIGINAL] 22A3:08C1 instruction count: push, mov, mov, push, call 21FD:05DB (5), pop (1), the arguments of 0A69:0288
    // with its call (22); add, xor, push, call 05DB (4), pop (1); xor, mov, push, push, call 21FD:0185 (5); pop, pop, call 0A96:001B
    // (3), the arguments of 0609:1F04 with its call (9), add, call 21FD:060D (2); pop bp, retf (2). 21FD:05DB: 21 without
    // 23CD:05B6 and 0A96:000A (the output's); 0609:1F04 18; 21FD:060D 5 before its flip and 3 after it
    public static IEnumerable<FieldWait> NoticeFrames(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        c?.Charge(5 + ReportCost.FontCost);
        Emit(host, HarvestEventKind.SetFont, 1);
        c?.Charge(1 + 22);
        short lines = Int16Math.S(WeatherLines + Int16Math.S(Int16Math.S(d.S8(DgroupLayout.Weather) * 3) << 2));
        foreach (var w in TypeLines(d, host, 0, 0x14, 0x140, lines, 3, 9, 5)) yield return w;
        c?.Charge(4 + ReportCost.FontCost + 1);
        Emit(host, HarvestEventKind.SetFont, 0);
        c?.Charge(5);
        Emit(host, FieldEventKind.Delay, 0x50, 0);
        foreach (var w in Planting.Retraces(0x50, 0)) yield return w;
        c?.Charge(3 + 9 + BorderTileCost + 2 + 5);
        Emit(host, FieldEventKind.ClearList);
        Emit(host, HarvestEventKind.TileArea, 0x10, 6, 0x120, 0x2B);
        Emit(host, FieldEventKind.ListOnBothPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        c?.Charge(3 + 2);
    }

    /// <summary>Own instructions of 0609:1F04 (one tile area, its list entry not counted).</summary>
    // [ORIGINAL] 0609:1F04 instruction count: 18
    public const long BorderTileCost = 18;

    /// <summary>
    /// 0A69:0288(x, y, w, lines, count, colour, wait) with the far pointer array in the data segment: for line i = 0 … count − 1
    /// (signed) 0A69:0243 types it centred (0A69:01AD): per character the list is emptied, the character drawn, 21FD:060D
    /// shows it on both pages, a key click (1, 16h) unless it is a blank, the pause check 21FD:0245 and 21FD:0185(wait). A
    /// null line is skipped; the final wait of 0243 is −1 (none).
    /// </summary>
    // [ORIGINAL] 0A69:0288 – frames and sound; positions (0A69:0243 centring with DS:3CA8, line step from DS:34A4) are the scene's
    // [ORIGINAL] 0A69:0243
    // [ORIGINAL] 0A69:01AD
    // [ORIGINAL] 0A69:0288 – instruction counts in TypewriterCost
    public static IEnumerable<FieldWait> TypeLines(Dgroup d, IHarvestHost host, short x, short y, short w, short lines, short count,
        short colour, short wait)
    {
        var c = host.Cost;
        c?.Charge(TypewriterCost.Entry);
        Emit(host, HarvestEventKind.TypeLines, x, y, w, lines, unchecked((short)DgroupLayout.Segment), count, colour, wait);
        for (short i = 0; i < count; i = Int16Math.S(i + 1))
        {
            c?.Charge(TypewriterCost.Line);
            int at = Int16Math.U(lines + Int16Math.S(i << 2));
            ushort offset = d.U16(at), segment = d.U16(At(at + 2));
            if (offset == 0 && segment == 0)
            {
                c?.Charge(TypewriterCost.NullLine);
                continue;
            }
            c?.Charge(TypewriterCost.LineStart(segment));
            byte[] text = host.FarString(offset, segment);
            for (int k = 0; k < text.Length; k++)
            {
                c?.Charge(TypewriterCost.BeforeFlip(segment));
                Emit(host, FieldEventKind.ClearList);
                Emit(host, HarvestEventKind.TypeCharacter, text[k], i, (short)k, (short)text.Length);
                Emit(host, FieldEventKind.ListOnBothPages);
                foreach (var f in Planting.Flip(d)) yield return f;
                c?.Charge(TypewriterCost.AfterFlip);
                if (text[k] != (byte)' ')
                {
                    c?.Charge(TypewriterCost.ClickBefore);
                    c?.ChargeSound(SoundCost.Effect(d));
                    c?.Charge(TypewriterCost.ClickAfter);
                    Emit(host, FieldEventKind.Sound, 1, 0x16);
                }
                c?.Charge(TypewriterCost.PauseCall + Planting.PauseCheckCost + TypewriterCost.DelayCall);
                foreach (var f in host.PauseCheck(d)) yield return f;
                short high = (short)(wait < 0 ? -1 : 0); // cwd
                Emit(host, FieldEventKind.Delay, wait, high);
                foreach (var f in Planting.Retraces(wait, high)) yield return f;
                c?.Charge(TypewriterCost.AfterDelay);
            }
            c?.Charge(TypewriterCost.LineEnd(segment));
        }
        c?.Charge(TypewriterCost.Exit);
    }

    /// <summary>
    /// 22A3:0340: per player the panel – emblem 0609:1854, time bar 0609:1AC0, cursor shown (0609:1FCC), move delay cleared,
    /// empty selection panel, the four goods with their stocks – the cursor put before the first field (x = −1, y = 0) and
    /// moved to the first own field with a yield (22A3:04F7), counter 0, automatic for computers; then 21FD:060D.
    /// </summary>
    // [ORIGINAL] 22A3:0340
    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    // [ORIGINAL] 22A3:0340 instruction count: push, mov, mov, jmp (4); per test of the player loop cmp, jnl, jmp (3), the last
    // 2; per player 24 with the calls of 0A96:001B, 0609:1854, 1AC0, 1FCC (44) and 18E5 (22), the goods loop (per test cmp,
    // jng (2), per kind 14 with the call of 0609:1912 (19), add, call 0874 (2), inc (1)), 8 with the call of 04F7, 5, cmp, jnz
    // (5 with the loads), the computer flag 2 or 1, 6 with the call of 21FD:060D (5 before its flip, 3 after it), inc (1); pop
    // bp, retf (2)
    public static IEnumerable<FieldWait> PanelsFrames(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        var field = new FieldOutput(host);
        c?.Charge(4 + 3);
        foreach (var w in ForPlayersFrames(d, p => Panel(d, host, field, p))) yield return w;
        c?.Charge(2 + 2);
    }

    /// <summary>Own instructions of 0609:18E5 (the empty selection panel).</summary>
    // [ORIGINAL] 0609:18E5 instruction count: 22
    public const long EmptyPanelCost = 22;

    /// <summary>Own instructions of 0609:1912 (one goods picture).</summary>
    // [ORIGINAL] 0609:1912 instruction count: 19
    public const long GoodsCost = 19;

    /// <summary>Instructions of 22A3:0874 (the stock as a number; 0A96:057A is the output's).</summary>
    // [ORIGINAL] 22A3:0874 instruction count: 37 (no branch)
    public const long ShowStockCost = 37;

    private static IEnumerable<FieldWait> Panel(Dgroup d, IHarvestHost host, FieldOutput field, int p)
    {
        var c = host.Cost;
        if (c is not null) c.Charge(1 + 9 + FieldPictureCost.Rank(d) + 3 + Planting.PlayerPictureCost(d) + 1 + WaitLoop.ShowCursorCost + 7 + 1 + EmptyPanelCost + 2);
        Emit(host, FieldEventKind.ClearList);
        Emit(host, FieldEventKind.DrawRank, PanelX(p, 0x20), 6);
        Emit(host, FieldEventKind.DrawPlayer);
        Planting.ShowCursor(d, field);
        d.Set(At(FieldCursor.MoveDelay + 4 * P(d)), 0);
        Emit(host, HarvestEventKind.DrawEmptyPanel);
        for (d.Set(Kind, (short)0); d.S16(Kind) <= 3; d.Set(Kind, Int16Math.S(d.S16(Kind) + 1)))
        {
            c?.Charge(2 + 14 + GoodsCost + 2 + ShowStockCost + 1);
            short k = d.S16(Kind);
            Emit(host, HarvestEventKind.DrawGoods, k, PanelX(P(d), 0x20), Int16Math.S((k << 3) + 0x0D));
            ShowStock(d, host);
        }
        c?.Charge(2 + 8 + 1);
        d.Set(At(FieldCursor.CursorX + P(d)), (sbyte)-1);
        d.Set(At(FieldCursor.CursorY + P(d)), (sbyte)0);
        NextField(d, host);
        c?.Charge(10 + (d.U8(At(DgroupLayout.IsComputer + P(d))) == 1 ? 2 : 1) + 6 + 1 + 5);
        d.Set(At(Counter + 2 * P(d)), (short)0);
        d.Set(At(Automatic + P(d)), (byte)(d.U8(At(DgroupLayout.IsComputer + P(d))) == 1 ? 1 : 0));
        Emit(host, FieldEventKind.ListOnBothPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        // 21FD:060D after its flip, inc, the loop test (the last one 2: charged by PanelsFrames)
        c?.Charge(3 + 1 + (P(d) < 3 ? 3 : 0));
    }

    /// <summary>One pass of the collection loop 22A3:0426 with its frames drained (see <see cref="PassFrames"/>).</summary>
    public static void Pass(Dgroup d, IHarvestHost host)
    {
        foreach (var _ in PassFrames(d, host)) { }
    }

    /// <summary>
    /// 22A3:0426: passes while players are on the field (DS:3CE6 ≠ 0), then the last frame 21FD:0665.
    /// </summary>
    // [ORIGINAL] 22A3:0426
    // [ORIGINAL] 21FD:0665 – 21FD:051F, 23CD:071C, 0A96:06A8, 23CD:06E9
    // [ORIGINAL] 22A3:0426 instruction count: push, mov, jmp (3); per test of DS:3CE6 cmp, jnz (2); a pass: call 21FD:051F (1),
    // xor, mov, push, push, call 21FD:0185 (5), pop, pop, push, call 23CD:071C, pop, calls of 0A96:06A8, 001B and 0E9E:037A
    // (8), call 21FD:0245 (1, 6 without a pause), mov, jmp (2), per test of the player loop cmp, jl (2, five), per player 7
    // to the mode tests, mode 7 2 with the call of 04B1, mode 8 2 + 2 with the call of 062E, else 2 + 1, inc (1); call 06A8,
    // push, call 23CD:06E9, pop (4); after the loop call 21FD:0665 (1), pop bp, retf (2)
    public static IEnumerable<FieldWait> CollectFrames(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        c?.Charge(3);
        while (d.U8(Planting.Players) != 0)
        {
            c?.Charge(2 + 1);
            foreach (var w in PassFrames(d, host)) yield return w;
        }
        c?.Charge(2 + 1);
        Emit(host, FieldEventKind.LastFrame);
        foreach (var w in Planting.Flip(d)) yield return w;
        c?.Charge(2);
    }

    /// <summary>
    /// One pass of 22A3:0426: flip, one retrace, restore, list, controls, pause, then per player mode 7 → 22A3:04B1, mode 8 →
    /// 22A3:062E (the mode as unsigned byte); list and objects.
    /// </summary>
    public static IEnumerable<FieldWait> PassFrames(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        Emit(host, FieldEventKind.FlipPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        c?.Charge(5);
        Emit(host, FieldEventKind.Delay, 1, 0);
        foreach (var w in Planting.Retraces(1, 0)) yield return w;
        c?.Charge(8);
        Emit(host, FieldEventKind.RestoreObjects);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.ClearList);
        host.ReadControls(d);
        c?.Charge(1 + Planting.PauseCheckCost);
        foreach (var w in host.PauseCheck(d)) yield return w;
        c?.Charge(2 + 5 * 2);
        ForPlayers(d, p =>
        {
            c?.Charge(7 + 1);
            switch (d.U8(At(FieldCursor.Mode + p)))
            {
                case Waiting:
                    c?.Charge(2);
                    Advance(d, host);
                    break;
                case Collecting:
                    c?.Charge(4);
                    Collect(d, host);
                    break;
                default:
                    c?.Charge(3);
                    break;
            }
        });
        c?.Charge(4);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.DrawObjects);
    }

    /// <summary>22A3:04B1: waiting – with action 0 (right) or automatic the cursor goes on (22A3:04F7); then 22A3:04DA.</summary>
    // [ORIGINAL] 22A3:04B1
    // [ORIGINAL] 22A3:04B1 instruction count: 7 to the action test, 5 to the automatic test (action ≠ 0), call 04F7 (1), call
    // 04DA (1), pop bp, retf (2)
    public static void Advance(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        int p = P(d);
        bool right = d.U8(At(FieldCursor.Action + p)) == 0;
        c?.Charge(7 + (right ? 0 : 5));
        if (right || d.U8(At(Automatic + p)) == 1)
        {
            c?.Charge(1);
            NextField(d, host);
        }
        c?.Charge(1);
        CheckAutomatic(d, c);
        c?.Charge(2);
    }

    /// <summary>22A3:04DA: action 0Ah (fire) switches the player at turn to automatic.</summary>
    // [ORIGINAL] 22A3:04DA
    public static void CheckAutomatic(Dgroup d) => CheckAutomatic(d, null);

    /// <summary>The same, charging its computing time to <paramref name="c"/> (#429).</summary>
    // [ORIGINAL] 22A3:04DA instruction count: 7 to the test, 4 to set the flag, pop bp, retf (2)
    public static void CheckAutomatic(Dgroup d, LogicCost? c)
    {
        bool fire = d.U8(At(FieldCursor.Action + P(d))) == 0x0A;
        c?.Charge(7 + (fire ? 4 : 0) + 2);
        if (fire) d.Set(At(Automatic + P(d)), (byte)1);
    }

    /// <summary>
    /// 22A3:04F7: the bar area of the player is cleared once (22A3:0806), then the cursor steps on – x + 1, after the last column
    /// x = 0 and y + 1 (8-bit cursor, signed 16-bit compare with columns − 1 / rows − 1) – until it stands on an own field
    /// (owner byte = DS:37AA) with a yield ≠ 0: the cursor object is put there (x·20h + origin + 8, y·16h + origin + 0Ch), the
    /// move delay set to 7D0h and the mode to 8 (collecting). After the last row the cursor is hidden (0609:21BA), one
    /// player fewer is on the field and the mode is 6.
    /// </summary>
    // [ORIGINAL] 22A3:04F7
    // [ORIGINAL] 22A3:04F7 instruction count: push, mov, call 0806 (3, 0806 20); per step 16 to the column test, past the last
    // column 20 more to the row test, past the last row 27 to the return (with 0609:21BA 18); 22 to the owner test (another:
    // jmp 1), 11 to the yield test (none: jmp 1); 49 to the return
    public static void NextField(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        c?.Charge(3);
        ClearBar(d, host);
        while (true)
        {
            int p = P(d);
            c?.Charge(16);
            sbyte x = unchecked((sbyte)(d.S8(At(FieldCursor.CursorX + p)) + 1));
            d.Set(At(FieldCursor.CursorX + p), x);
            if (x > Int16Math.S(d.S16(FieldGrid.Columns) - 1))
            {
                c?.Charge(20);
                d.Set(At(FieldCursor.CursorX + p), (sbyte)0);
                sbyte y = unchecked((sbyte)(d.S8(At(FieldCursor.CursorY + p)) + 1));
                d.Set(At(FieldCursor.CursorY + p), y);
                if (y > Int16Math.S(d.S16(FieldGrid.Rows) - 1))
                {
                    c?.Charge(27);
                    FieldCursor.HideCursor(d);
                    d.Set(Planting.Players, unchecked((byte)(d.U8(Planting.Players) - 1)));
                    d.Set(At(FieldCursor.Mode + P(d)), Done);
                    return;
                }
            }
            c?.Charge(22);
            d.Set(DgroupLayout.LoopX, d.S8(At(FieldCursor.CursorX + P(d))));
            d.Set(DgroupLayout.LoopY, d.S8(At(FieldCursor.CursorY + P(d))));
            int cx = d.S8(DgroupLayout.LoopX), cy = d.S8(DgroupLayout.LoopY);
            if (d.U8(At(FieldGrid.Owner + Cell(cx, cy))) != d.U8(FieldGrid.CurrentPlayer))
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(11);
            if (d.U8(At(Yield + YieldCell(cx, cy))) == 0)
            {
                c?.Charge(1);
                continue;
            }
            c?.Charge(49);
            p = P(d);
            short ox = Int16Math.S((d.S8(At(FieldCursor.CursorX + p)) << 5) + d.S16(MenuOrigin.X) + 8);
            d.Set(At(Planting.ObjectX + Int16Math.S(p * Planting.ObjectSize)), ox);
            short oy = Int16Math.S(Int16Math.S(d.S8(At(FieldCursor.CursorY + p)) * 0x16) + d.S16(MenuOrigin.Y) + 0x0C);
            d.Set(At(Planting.ObjectY + Int16Math.S(p * Planting.ObjectSize)), oy);
            d.Set(At(FieldCursor.MoveDelay + 4 * p), 0x7D0);
            d.Set(At(FieldCursor.Mode + p), Collecting);
            return;
        }
    }

    /// <summary>
    /// 22A3:062E: collecting – 22A3:04DA, the field under the cursor gives the kind (DS:45D0 = kind byte, signed); the counter
    /// counts up; while it is ≤ yield / 2 the bar grows (22A3:07C2) and the stock is shown as stock + 2·counter (22A3:082F);
    /// then the whole yield is added to the stock (capped at 999 when above, signed), the stock shown (22A3:0874), the
    /// counter cleared and the mode is 7 (waiting).
    /// </summary>
    // [ORIGINAL] 22A3:062E
    // [ORIGINAL] 22A3:062E instruction count: push, mov, push cs, call 04DA (4); 53 to the comparison with half the yield;
    // growing 26 with the calls of 07C2 (34) and 082F (33, 34 above 999) and the return; else 25, above 999 10 more, 1 with
    // the call of 0874 (37), 9, pop bp, retf (2)
    public static void Collect(Dgroup d, IHarvestHost host)
    {
        var c = host.Cost;
        c?.Charge(4);
        CheckAutomatic(d, c);
        c?.Charge(53);
        int p = P(d);
        d.Set(DgroupLayout.LoopX, d.S8(At(FieldCursor.CursorX + p)));
        d.Set(DgroupLayout.LoopY, d.S8(At(FieldCursor.CursorY + p)));
        int x = d.S8(DgroupLayout.LoopX), y = d.S8(DgroupLayout.LoopY);
        d.Set(Kind, (short)d.S8(At(FieldGrid.Kind + Cell(x, y))));
        int counterAt = At(Counter + 2 * p);
        short counter = Int16Math.S(d.S16(counterAt) + 1);
        d.Set(counterAt, counter);
        byte amount = d.U8(At(Yield + YieldCell(x, y)));
        if (counter <= amount / 2)
        {
            Bar(d, host);
            short running = Int16Math.S(d.S16(StockOf(P(d), d.S16(Kind))) + Int16Math.S(d.S16(At(Counter + 2 * P(d))) << 1));
            c?.Charge(26 + BarCost + RunningStockCost + (running > StockLimit ? 1 : 0));
            ShowRunningStock(d, host, running);
            return;
        }
        int stock = StockOf(p, d.S16(Kind));
        d.Set(stock, Int16Math.S(d.S16(stock) + amount));
        bool capped = d.S16(stock) > StockLimit;
        if (capped) d.Set(StockOf(P(d), d.S16(Kind)), StockLimit);
        c?.Charge(25 + (capped ? 10 : 0) + 1 + ShowStockCost + 9 + 2);
        ShowStock(d, host);
        d.Set(At(Counter + 2 * P(d)), (short)0);
        d.Set(At(FieldCursor.Mode + P(d)), Waiting);
    }

    /// <summary>Instructions of 22A3:07C2 (0A96:0433 is the output's).</summary>
    // [ORIGINAL] 22A3:07C2 instruction count: 34 (no branch)
    public const long BarCost = 34;

    /// <summary>Instructions of 22A3:082F up to a value of 999 (above: 1 more; 0A96:057A is the output's).</summary>
    // [ORIGINAL] 22A3:082F instruction count: 33, one more for a value above 999
    public const long RunningStockCost = 33;

    /// <summary>Instructions of 22A3:0806 (0A96:04D7 is the output's).</summary>
    // [ORIGINAL] 22A3:0806 instruction count: 20 (no branch)
    public const long ClearBarCost = 20;

    /// <summary>22A3:07C2: one line of the player's bar at height 2Ah − counter (x = p·40h + 46h … + 3, colour DS:00C8[p]).</summary>
    // [ORIGINAL] 22A3:07C2
    public static void Bar(Dgroup d, IHarvestHost host)
    {
        int p = P(d);
        short x = PanelX(p, 0x46), y = Int16Math.S(0x2A - d.S16(At(Counter + 2 * p)));
        Emit(host, HarvestEventKind.Line, x, y, Int16Math.S(x + 3), y, d.S16(At(ColourOfPlayer + 2 * p)));
    }

    /// <summary>22A3:0806: the bar area (p·40h + 46h, 0Ch, 4, 1Eh) filled with colour 5.</summary>
    // [ORIGINAL] 22A3:0806
    public static void ClearBar(Dgroup d, IHarvestHost host)
    {
        host.Cost?.Charge(ClearBarCost);
        Emit(host, HarvestEventKind.FillRect, PanelX(P(d), 0x46), 0x0C, 4, 0x1E, 5);
    }

    /// <summary>
    /// 22A3:082F(v): the running stock min(v, 999) (signed) as three digits in colour 2 at the goods row DS:45D0. A stock above 999
    /// was shown with four digits (<see cref="ShowStock"/>), which are wiped first.
    /// </summary>
    // [ORIGINAL] 22A3:082F
    // [APPROX] 22A3:082F – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): nothing to wipe, the stock was cut to three digits.
    public static void ShowRunningStock(Dgroup d, IHarvestHost host, short value)
    {
        if (value > StockLimit) value = StockLimit;
        if (d.S16(StockOf(P(d), d.S16(Kind))) > StockLimit)
            Emit(host, HarvestEventKind.FillRect, PanelX(P(d), LongNumberX), Int16Math.S((d.S16(Kind) << 3) + 0x0E), 0x17, 5, 5);
        Emit(host, HarvestEventKind.Number, PanelX(P(d), 0x32), Int16Math.S((d.S16(Kind) << 3) + 0x12), value,
            (short)(value < 0 ? -1 : 0), 3, 2, 5);
    }

    /// <summary>x of a stock of four digits: between the goods picture and the player's bar (46h, 22A3:0806).</summary>
    private const int LongNumberX = 0x2F;

    /// <summary>
    /// 22A3:0874: the stock of the goods DS:45D0 as three digits in colour 0Dh; four at <see cref="LongNumberX"/> from 1,000 on,
    /// which Fat Mike's gift 1DEF:0751 leaves for a harvest or more.
    /// </summary>
    // [ORIGINAL] 22A3:0874
    // [APPROX] 22A3:0874 – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): three digits always.
    public static void ShowStock(Dgroup d, IHarvestHost host)
    {
        short value = d.S16(StockOf(P(d), d.S16(Kind)));
        Emit(host, HarvestEventKind.Number, PanelX(P(d), value > StockLimit ? LongNumberX : 0x32), Int16Math.S((d.S16(Kind) << 3) + 0x12),
            value, (short)(value < 0 ? -1 : 0), NumberFields.Digits(value, NumberFields.StockDigits), 0x0D, 5);
    }

    /// <summary>The field layer's outputs of the shared routines (board, cursor objects, palette) go to the harvest's host.</summary>
    private sealed class FieldOutput(IHarvestHost host) : IFieldOutput
    {
        public void ComputerTurn(Dgroup d, short x, short y) =>
            throw new InvalidOperationException("The harvest has no computer turn.");

        public void Emit(FieldEvent e) => host.Emit(e);
    }
}
