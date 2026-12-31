using System.Globalization;
using System.Text;
using Traders.Core.Field;
using Traders.Core.Pixels;
using Traders.Core.Rules;
using Traders.Core.State;
using E = Traders.Core.Ending.EndingEventKind;
using F = Traders.Core.Field.FieldEventKind;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Ending;

/// <summary>
/// The rest of the end check 20B3:0005 from 20B3:0053 on (finding docs/routines/20B3_008E_ende.md): the closing picture of
/// the field 008E (the players' cursors march in, the winners leave the field), the end tune, the evening 0525 (every player
/// in the order of his rank, his place, name and wealth revealed in 5 × 5 cells), the ranking 0863 (the winner's walk, bow
/// and drink), DS:4B9A + 1, 0825:07C4, the report 0825:000A(0) and the any-key wait 27C6:00D2. Works on the data segment like
/// the original; drawing and sound are emitted as events in the original's order, every yielded <see cref="FieldWait"/> is
/// one frame. The evening reads pixels of its draw page; the core follows them on its rule page (<see cref="EndingPage"/>).
/// </summary>
public static class EndScreens
{
    // DS offsets (docs/analyse/DATENLAYOUT.md, section of lane ende R9).
    public const int FieldPictureNumber = 0x08CE;   // word, picture of the closing picture (V-ANBAU)
    public const int EveningPictureNumber = 0x08E0; // word, picture of the evening (V-ABEND)
    public const int RankPictureNumber = 0x08DC;    // word, picture of the ranking (V-ENDE)
    public const int FieldPalette = 0x00A8, EveningPalette = 0x1060, RankPalette = 0x1040;
    public const int Walk = 0x1080;      // word, position on the winner's walk (initialised data, kept between games)
    public const int BlinkTimer = 0x1082; // word, frames to the next step of the blinking 0986
    public const int BlinkStep = 0x1084;  // byte, 0…3, picture of the blinking
    public const int Bow1 = 0x1085, Bow2 = 0x1089; // words, frames of the two bows
    public const int Drink = 0x1087;      // word, frames of the drink (0…100)
    public const int ObjectFrames = 0x108B; // word[2], y of the object frames in the atlas of 0D0D(arg)
    public const int RankText = 0x108F;   // string in DS, the word before the place in the evening
    public const int CosTable = 0x0D17;   // word[91], 0B7D: cos(0…90°) scaled
    public const int RankState = 0x54D4;  // word, state of the ranking loop 0863 (0…7)
    public const int Winners = 0x54D6;    // byte, players with rank 0 (008E), the drinks left (0ADC)
    public const int MakeCount = 0x115D;  // byte, makes counted by the keyboard handler 27C6:0043

    /// <summary>Calls of the evening's reveal 069A per run and the size of its grid (random(23h), random(0Ch)).</summary>
    public const int RevealCells = 0x1D4, GridWidth = 0x23, GridHeight = 0x0C;

    private static int At(int offset) => Int16Math.U(offset);
    private static int P(Dgroup d) => d.S8(L.ActivePlayer);
    private static int Obj(int p) => Int16Math.U(Int16Math.S(p * Planting.ObjectSize));
    private static int Word(int table, int p) => At(table + Int16Math.S(p << 1));

    private static void Emit(IEndingHost h, F k, params short[] args) => h.Emit(new FieldEvent(k, args));

    /// <summary>Charges <paramref name="n"/> instructions of the original to the host's computing time (#429).</summary>
    private static void C(IEndingHost h, long n) => h.Cost?.Charge(n);
    private static void Emit(IEndingHost h, E k, params short[] args) => h.Emit(new EndingEvent(k, args));

    private static IEnumerable<FieldWait> ForPlayers(Dgroup d, Func<int, IEnumerable<FieldWait>> body)
    {
        for (d.Set(L.ActivePlayer, (sbyte)0); d.S8(L.ActivePlayer) < 4;
             d.Set(L.ActivePlayer, unchecked((sbyte)(d.S8(L.ActivePlayer) + 1))))
            foreach (var w in body(P(d))) yield return w;
    }

    /// <summary>
    /// 20B3:0053–0088 frame by frame: 008E, 218B:0094(2, 3), 0525, 0863, <c>inc word [4B9A]</c>, 0825:07C4, 0825:000A(0) and
    /// 27C6:00D2. <paramref name="images"/> gives the pixels of picture n (186C:0002(n)) for the evening's rule page.
    /// </summary>
    // [ORIGINAL] 20B3:0005 – rest 20B3:0053–0088
    // [ORIGINAL] 20B3:0005 instruction count from 0053 on: call 008E; 5 with the call of 218B:0094; 2 + 1 with the call of 0525; 1 for 0863;
    // inc and call 0825:07C4 (2); 3 with the call of 0825:000A; 1 + 1 with the call of 27C6:00D2; 4 to the return
    public static IEnumerable<FieldWait> Run(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page,
        Func<int, IndexedImage>? images = null)
    {
        C(host, 1);
        foreach (var w in Picture(d, random, host, page)) yield return w;
        C(host, 5);
        Emit(host, E.Music, 2, 3);
        C(host, 2 + 1);
        foreach (var w in Evening(d, random, host, page, images)) yield return w;
        C(host, 1);
        foreach (var w in Ranking(d, host, page)) yield return w;
        C(host, 2);
        d.Set(L.Week, Int16Math.S(d.S16(L.Week) + 1)); // 20B3:0071
        WealthHistoryRecord.Apply(d, host.Cost); // 0825:07C4
        C(host, 3);
        foreach (var w in host.Report(d, random)) yield return w; // 0825:000A(0)
        C(host, 1 + 1);
        foreach (var w in WaitKey(d, host)) yield return w;
        C(host, 4);
    }

    /// <summary>
    /// 0825:000A(0) for a game host: the report of lane bilanz (<see cref="Week.Report"/> with argument 0 – no opening, no
    /// wait loop) frame by frame; after every frame its events go to <paramref name="events"/>.
    /// </summary>
    // 0825:000A – Week.Report (lane bilanz), called from 20B3:007D with argument 0
    public static IEnumerable<FieldWait> Report(Dgroup d, OriginalRandom random, Action<IReadOnlyList<Week.WeekEvent>> events,
        Phases.LogicCost? cost = null)
    {
        var report = new Week.Report(d, random, Input.KeyboardOnlyDevices.Instance, 0) { Cost = cost };
        foreach (var w in report.Run())
        {
            events(report.DrainEvents());
            yield return w == Menus.MenuWait.Poll ? FieldWait.Poll : FieldWait.Retrace;
        }
        events(report.DrainEvents());
    }

    /// <summary>27C6:00D2 – DS:115D = 0, then a poll per frame until the keyboard handler has counted a make.</summary>
    // [ORIGINAL] 27C6:00D2
    public static IEnumerable<FieldWait> WaitKey(Dgroup d, IEndingHost host)
    {
        d.Set(MakeCount, (byte)0);
        Emit(host, E.WaitKey);
        while (d.U8(MakeCount) == 0) yield return FieldWait.Poll;
    }

    // ------------------------------------------------------------------ 008E closing picture

    /// <summary>
    /// 20B3:008E – the closing picture: V-ANBAU, the cursor objects 0609:1F2D, fade-out, palette and weather colours, the scene
    /// 015B, the marchers 0267, fade-in, the march 047B, 150 retraces; every player with rank 0 leaves the field (0304, 034F,
    /// 03BF, 03E5, 20 retraces, 0432) and is counted in DS:54D6; 50 retraces, fade-out, all cursors hidden (0609:21BA).
    /// </summary>
    // [ORIGINAL] 20B3:008E
    // [ORIGINAL] 20B3:008E instruction count: 4 with the call of 186C:0002; 2 with the call of 0609:1F2D; 3 with 21FD:037D; 5
    // with 21FD:026C; 3 with 0609:11E7; one call each for 015B, 0267, 21FD:0329, 047B; 5 with 21FD:0185(150); 5 to the player
    // loop, per test 2; per player 5 to the rank test, rank above 0 then 1 (inc); a winner 1 + 1 + 1 + 1, 5 with 0185(20), 2,
    // 1 for 0432, 1 + 1 (inc, inc); 5 with 0185(50), 2 + 3 with 21FD:037D, 1 + 2 to the second loop, per player 1 with the
    // call of 0609:21BA (9, with 21AF:045E 9), 1 and the test 2; 2 for the return
    public static IEnumerable<FieldWait> Picture(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page)
    {
        C(host, 4);
        Load(d, host, page, null, FieldPictureNumber);
        C(host, 2);
        CursorObjects(d, host); // 0609:1F2D
        C(host, 3);
        foreach (var w in FadeOut(d, host)) yield return w;
        C(host, 1 + 4);
        Emit(host, F.BasePalette, FieldPalette);
        if (host.Cost is { } c) c.Charge(Planting.PaletteCopyCost + 2 + 1 + Planting.WeatherColoursCost(d));
        Planting.WeatherColours(d, host); // 0609:11E7
        C(host, 1);
        foreach (var w in Scenery(d, random, host, page)) yield return w;
        C(host, 1);
        foreach (var w in Marchers(d, host, page)) yield return w;
        C(host, 1);
        foreach (var w in FadeIn(d, host)) yield return w;
        C(host, 1);
        foreach (var w in March(d, host, page)) yield return w;
        C(host, 5);
        foreach (var w in Delay(host, 0x96)) yield return w;
        C(host, 2 + 3 + 2);
        d.Set(Winners, (byte)0);
        foreach (var w in ForPlayers(d, p => Winner(d, host, page, p))) yield return w;
        C(host, 5);
        foreach (var w in Delay(host, 0x32)) yield return w;
        C(host, 2 + 3);
        foreach (var w in FadeOut(d, host)) yield return w;
        C(host, 1 + 2 + 2);
        foreach (var _ in ForPlayers(d, p =>
                 {
                     C(host, 1 + 9);
                     HideObject(d, host, (short)p); // 0609:21BA → 21AF:045E(37AA)
                     C(host, 1 + 2);
                     return [];
                 })) { }
        C(host, 2);
    }

    private static IEnumerable<FieldWait> Winner(Dgroup d, IEndingHost host, EndingPage page, int p)
    {
        C(host, 5);
        if (d.U8(At(L.Rank + p)) != 0)
        {
            C(host, 1 + 2);
            yield break;
        }
        C(host, 1);
        foreach (var w in Leave(d, host, page, p)) yield return w;
        C(host, 1);
        foreach (var w in Return(d, host, page, p)) yield return w;
        C(host, 1);
        foreach (var w in Walk3(d, host, page, p)) yield return w;
        C(host, 1);
        foreach (var w in Stripes(d, host, page)) yield return w;
        C(host, 5);
        foreach (var w in Delay(host, 0x14)) yield return w;
        C(host, 2 + 1);
        foreach (var w in Vanish(d, host, page, p)) yield return w;
        C(host, 1 + 1 + 2);
        d.Set(Winners, unchecked((byte)(d.U8(Winners) + 1)));
    }

    /// <summary>0609:1F2D with its computing time: the cursor objects (<see cref="Planting.CursorObjects"/>).</summary>
    // [ORIGINAL] 0609:1F2D instruction count: 5, per player 2 for the test and 1 for the jump, 7 with the call of 21AF:04CD, 19
    // with 21AF:022B, 1 + 2 and the frame tests 2, per frame 25 with 21AF:00CA, 2 and the test 2, 1 (inc); the last test 2 and
    // 3 for the return. The bodies of 21AF:022B and 00CA (ObjectRoutineCost); 04CD is the output's.
    private static void CursorObjects(Dgroup d, IEndingHost host)
    {
        if (host.Cost is { } c)
        {
            long n = 5 + 2 + 3;
            for (int p = 0; p < L.PlayerCount; p++)
            {
                short row = Int16Math.S(p * 10);
                n += 2 + 1 + 7 + 19 + ObjectRoutineCost.Buffers(d, 0x120, row, 0x120, Int16Math.S(row + 0x28)) + 1 + 2 + 2 + 1;
                for (short f = 0; f < 9; f++)
                    n += 25 + ObjectRoutineCost.Image(d, Int16Math.S((f << 4) + 0x30), Int16Math.S(row + 0xC6)) + 2 + 2;
            }
            c.Charge(n);
        }
        Planting.CursorObjects(d, host);
    }

    /// <summary>
    /// 20B3:015B – the scene of the closing picture: background tiles, frame (0, 0, 140h, 36h), the field border
    /// 0609:13C5(30h, 64h, E0h, 42h) with its random draws, three tiled areas, a masked blit and a blit; list executed, page copy.
    /// </summary>
    // [ORIGINAL] 20B3:015B
    // [ORIGINAL] 20B3:015B instruction count: 3 with the call of 0A96:001B; 1 for 0609:1ED9 (22); 9 for 1256 (166, 1F04 18);
    // 1 + 9 for 13C5; 1 + 17 for each 0A96:0267 (three) and 013B, 1 + 13 for 0030, 1 + 1 for 06A8, 2 for 0C3F, 3 for the return
    public static IEnumerable<FieldWait> Scenery(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page)
    {
        C(host, 3);
        Clear(host, page);
        C(host, 1);
        Emit(host, F.DrawBackground);
        C(host, Week.ReportCost.Background + 9);
        Emit(host, F.DrawFrame, 0, 0, 0x140, 0x36);
        C(host, Week.ReportCost.Border + 1 + 9);
        Planting.Border(0x30, 0x64, 0xE0, 0x42, random, host, host.Cost);
        C(host, 1 + 17);
        Emit(host, E.Tile, 0xA0, 0x42, 0x20, 0x16, 0x30, 0x64, 0xE0, 0x42);
        C(host, 1 + 17);
        Emit(host, E.Tile, 0x120, 0xD0, 0x20, 0x16, 0x70, 0x64, 0xA1, 0x16);
        C(host, 1 + 17);
        Emit(host, E.Tile, 0x120, 0xE6, 0x20, 0x16, 0x70, 0x90, 0xA1, 0x16);
        C(host, 1 + 17);
        Emit(host, E.MaskedBlit, 0xD5, 0xE3, 0xD0, 0x1E, 0x3B, 0x1C, 0x4A, 0x54);
        C(host, 1 + 13);
        Blit(host, page, 0x90, 0xEE, 0x3B, 0x12, 0x2E, 0x7B);
        C(host, 1 + 1);
        Execute(host, page);
        C(host, 2);
        // [ORIGINAL] 0A96:0C3F – 21FD:051F first when DS:090E = 2 or 63h, then the page copy (output)
        Emit(host, F.ShowPage);
        if (d.S16(Planting.CardMode) is 2 or 0x63)
        {
            page.Page.Flip();
            foreach (var w in Planting.Flip(d)) yield return w;
        }
        C(host, 3);
    }

    /// <summary>
    /// 20B3:0267 – the marchers: list emptied; per player his emblem (x = 40h·p + 20h, y = 6, rank 1), the cursor object at
    /// (FAh, 6·p + 78h) moving left (DS:4BCA = 1) for 32h frames (DS:3022), start frame DS:4BD2 = 0, shown (0609:1FCC); then
    /// 21FD:060D.
    /// </summary>
    // [ORIGINAL] 20B3:0267
    // [ORIGINAL] 20B3:0267 instruction count: 3 with the call of 0A96:001B, 2 to the loop; per test 2 and 1 for the jump into
    // the body; per player 11 with the call of 0609:1879, 1, 34 and 1 with the call of 1FCC (12, 21AF:0412 32), 1 (inc); 1 for
    // 21FD:060D (5 before its flip, 3 after), 2 for the return
    public static IEnumerable<FieldWait> Marchers(Dgroup d, IEndingHost host, EndingPage page)
    {
        C(host, 3);
        Clear(host, page);
        C(host, 2);
        foreach (var _ in ForPlayers(d, p =>
                 {
                     C(host, 2 + 1 + 11);
                     Emblem(d, host, p, 1);
                     C(host, 1 + 34 + 1 + Week.WaitLoop.ShowCursorCost + 1);
                     d.Set(Word(FieldCursor.MoveFrame, p), (short)0);
                     d.Set(At(Planting.ObjectX + Obj(p)), (short)0xFA);
                     d.Set(At(Planting.ObjectY + Obj(p)), Int16Math.S(p * 6 + 0x78));
                     d.Set(Word(FieldCursor.Direction, p), (short)1);
                     d.Set(Word(FieldCursor.MoveTimer, p), (short)0x32);
                     Planting.ShowCursor(d, host); // 0609:1FCC
                     return [];
                 })) { }
        C(host, 2 + 1);
        foreach (var w in BothPages(d, host, page)) yield return w;
        C(host, 2);
    }

    /// <summary>
    /// 20B3:047B – the march: per frame flip, restore, 3 retraces, every player with a running move (DS:3022 &gt; 0) one step
    /// (0609:1FE0), objects drawn; until no move runs; then 21FD:0665.
    /// </summary>
    // [ORIGINAL] 20B3:047B
    // [ORIGINAL] 20B3:047B instruction count: 3; per frame 1 with the call of 21FD:051F, 2 with 23CD:071C, 6 with 21FD:0185(3),
    // 5 to the player loop and its test 2; per player 6 to the timer test, running 1 + 0609:1FE0 + 1 + 1, else 1 + 1, the test
    // 2; 2 with 23CD:06E9 and 3 for the test of si; then 1 with 21FD:0665 and 3 for the return
    public static IEnumerable<FieldWait> March(Dgroup d, IEndingHost host, EndingPage page)
    {
        int running;
        C(host, 3);
        do
        {
            C(host, 1);
            foreach (var w in Flip(d, host, page)) yield return w;
            C(host, 2);
            Emit(host, F.RestoreObjects);
            C(host, 6);
            foreach (var w in Delay(host, 3)) yield return w;
            C(host, 5 + 2);
            running = 4;
            foreach (var _ in ForPlayers(d, p =>
                     {
                         C(host, 6);
                         if (d.S16(Word(FieldCursor.MoveTimer, p)) > 0)
                         {
                             C(host, 1);
                             Planting.Move(d, host, host.Cost);
                             C(host, 1 + 1 + 2);
                         }
                         else
                         {
                             running--;
                             C(host, 1 + 1 + 2);
                         }
                         return [];
                     })) { }
            C(host, 2);
            Emit(host, F.DrawObjects);
            C(host, 3);
        }
        while (running != 0);
        C(host, 1);
        foreach (var w in LastFrame(d, host, page)) yield return w;
        C(host, 3);
    }

    /// <summary>
    /// 20B3:04DE – the move of player DS:37AA to its end: per frame flip, restore, a step (0609:1FE0), objects, 3 retraces;
    /// then 21FD:0665.
    /// </summary>
    // [ORIGINAL] 20B3:04DE
    // [ORIGINAL] 20B3:04DE instruction count: 3, the timer test 6; per frame 1 with the call of 21FD:051F, 2 with 23CD:071C, 2
    // with 0609:1FE0, 2 with 23CD:06E9, 6 with 21FD:0185(3), 2 and the test 6; then 1 with 21FD:0665 and 2 for the return
    public static IEnumerable<FieldWait> MoveOut(Dgroup d, IEndingHost host, EndingPage page, int p)
    {
        C(host, 3 + 6);
        while (d.S16(Word(FieldCursor.MoveTimer, p)) > 0)
        {
            C(host, 1);
            foreach (var w in Flip(d, host, page)) yield return w;
            C(host, 2);
            Emit(host, F.RestoreObjects);
            C(host, 2);
            Planting.Move(d, host, host.Cost);
            C(host, 2);
            Emit(host, F.DrawObjects);
            C(host, 6);
            foreach (var w in Delay(host, 3)) yield return w;
            C(host, 2 + 6);
        }
        C(host, 1);
        foreach (var w in LastFrame(d, host, page)) yield return w;
        C(host, 2);
    }

    /// <summary>
    /// 20B3:0304 – a winner steps out: 10 frames left (DS:3022), the move 04DE; 21FD:0620, his emblem with rank 0, 21FD:0634,
    /// 100 retraces.
    /// </summary>
    // [ORIGINAL] 20B3:0304
    // [ORIGINAL] 20B3:0304 instruction count: 7 and 1 with the call of 04DE, 1 for 21FD:0620, 11 with 0609:1879, 1 + 1 with
    // 21FD:0634, 5 with 21FD:0185(100), 4 for the return
    public static IEnumerable<FieldWait> Leave(Dgroup d, IEndingHost host, EndingPage page, int p)
    {
        C(host, 7 + 1);
        d.Set(Word(FieldCursor.MoveTimer, p), (short)0x0A);
        foreach (var w in MoveOut(d, host, page, p)) yield return w;
        C(host, 1);
        RestoreAndClear(host, page);
        C(host, 11);
        Emblem(d, host, p, 0);
        C(host, 1 + 1);
        foreach (var w in ListAndObjectsOnBothPages(d, host, page)) yield return w;
        C(host, 5);
        foreach (var w in Delay(host, 0x64)) yield return w;
        C(host, 4);
    }

    /// <summary>
    /// 20B3:034F – to row 78h: si = 78h − y; si ≥ 0: si/2 frames down (direction 3), else −si/2 frames up (2); the move 04DE.
    /// </summary>
    // [ORIGINAL] 20B3:034F
    // [ORIGINAL] 20B3:034F instruction count: 13 to the sign test, 17 for either branch, 1 with the call of 04DE, 3 for the
    // return
    public static IEnumerable<FieldWait> Return(Dgroup d, IEndingHost host, EndingPage page, int p)
    {
        C(host, 13 + 17 + 1);
        short si = Int16Math.S(0x78 - d.S16(At(Planting.ObjectY + Obj(p))));
        if (si >= 0)
        {
            d.Set(Word(FieldCursor.MoveTimer, p), Int16Math.Div(si, 2));
            d.Set(Word(FieldCursor.Direction, p), (short)3);
        }
        else
        {
            d.Set(Word(FieldCursor.MoveTimer, p), Int16Math.Div(Int16Math.S(-si), 2));
            d.Set(Word(FieldCursor.Direction, p), (short)2);
        }
        foreach (var w in MoveOut(d, host, page, p)) yield return w;
        C(host, 3);
    }

    /// <summary>20B3:03BF: 15h frames to the left, then the move 04DE.</summary>
    // [ORIGINAL] 20B3:03BF – DS:3022 = 15h, DS:4BCA = 1, then 20B3:04DE
    // [ORIGINAL] 20B3:03BF instruction count: 12 and 1 with the call of 04DE, 2 for the return
    private static IEnumerable<FieldWait> Walk3(Dgroup d, IEndingHost host, EndingPage page, int p)
    {
        C(host, 12 + 1);
        d.Set(Word(FieldCursor.MoveTimer, p), (short)0x15);
        d.Set(Word(FieldCursor.Direction, p), (short)1);
        foreach (var w in MoveOut(d, host, page, p)) yield return w;
        C(host, 2);
    }

    /// <summary>20B3:03E5 – 20 stripes: per stripe 21FD:0620, blit (CDh, E3h + i, 8, 1) to (63h, 70h + i), 21FD:0634, 1 retrace.</summary>
    // [ORIGINAL] 20B3:03E5
    // [ORIGINAL] 20B3:03E5 instruction count: 5 and the test 2; per stripe 1 with the call of 21FD:0620, 15 with 0A96:0030, 1 +
    // 1 with 21FD:0634, 5 with 21FD:0185(1), 3 and the test 2; 3 for the return
    public static IEnumerable<FieldWait> Stripes(Dgroup d, IEndingHost host, EndingPage page)
    {
        C(host, 5 + 2);
        for (short si = 0; si <= 0x13; si++)
        {
            C(host, 1);
            RestoreAndClear(host, page);
            C(host, 15);
            Blit(host, page, 0xCD, Int16Math.S(si + 0xE3), 8, 1, 0x63, Int16Math.S(si + 0x70));
            C(host, 1 + 1);
            foreach (var w in ListAndObjectsOnBothPages(d, host, page)) yield return w;
            C(host, 5);
            foreach (var w in Delay(host, 1)) yield return w;
            C(host, 3 + 2);
        }
        C(host, 3);
    }

    /// <summary>20B3:0432 – the winner's cursor hidden (21AF:045E), restore, objects, 51 flips, restore, objects.</summary>
    // [ORIGINAL] 20B3:0432
    // [ORIGINAL] 20B3:0432 instruction count: 7 with the call of 21AF:045E (9), 3 with 23CD:071C, 3 with 06E9, 3 and the test
    // 2; per flip 1 with the call of 21FD:051F, 1 and the test 2; 2 with 071C, 3 with 06E9, 4 for the return
    public static IEnumerable<FieldWait> Vanish(Dgroup d, IEndingHost host, EndingPage page, int p)
    {
        C(host, 7);
        HideObject(d, host, (short)p);
        C(host, 3);
        Emit(host, F.RestoreObjects);
        C(host, 3);
        Emit(host, F.DrawObjects);
        C(host, 3 + 2);
        for (int i = 0; i < 0x33; i++)
        {
            C(host, 1);
            foreach (var w in Flip(d, host, page)) yield return w;
            C(host, 1 + 2);
        }
        C(host, 2);
        Emit(host, F.RestoreObjects);
        C(host, 3);
        Emit(host, F.DrawObjects);
        C(host, 4);
    }

    // ------------------------------------------------------------------ 0525 evening

    /// <summary>
    /// 20B3:0525 – the evening: V-ABEND, object 0 with the frames of row 0 (0D0D(0)), the picture (0, 0, 140h, C8h) and a
    /// black rectangle (0, 8Fh, 5, 14h) on both pages, palette DS:1060, fade-in, 100 retraces, the places 05B4, the orbit 07BA,
    /// 50 retraces.
    /// </summary>
    // [ORIGINAL] 20B3:0525
    // [ORIGINAL] 20B3:0525 instruction count: 4 with the call of 186C:0002, 4 with 0D0D(0), 2 with 0A96:001B, 13 with 0030, 1 +
    // 11 with 04D7, 1 + 1 with 21FD:060D, 4 with 026C, 2 + 1 with 0329, 5 with 0185(100), 2 + 1 with 05B4, 1 with 07BA, 5
    // with 0185(50), 4 for the return
    public static IEnumerable<FieldWait> Evening(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page,
        Func<int, IndexedImage>? images = null)
    {
        C(host, 4);
        Load(d, host, page, images, EveningPictureNumber);
        C(host, 1 + 3);
        ObjectFrameSet(d, host, 0);
        C(host, 2);
        Clear(host, page);
        C(host, 13);
        Blit(host, page, 0, 0, 0x140, 0xC8, 0, 0);
        C(host, 1 + 11);
        FillRect(host, page, 0, 0x8F, 5, 0x14, 0);
        C(host, 1 + 1);
        foreach (var w in BothPages(d, host, page)) yield return w;
        C(host, 4);
        Emit(host, F.BasePalette, EveningPalette);
        C(host, Planting.PaletteCopyCost + 2 + 1);
        foreach (var w in FadeIn(d, host)) yield return w;
        C(host, 5);
        foreach (var w in Delay(host, 0x64)) yield return w;
        C(host, 2 + 1);
        foreach (var w in Places(d, random, host, page)) yield return w;
        C(host, 1);
        foreach (var w in Orbit(d, host, page)) yield return w;
        C(host, 5);
        foreach (var w in Delay(host, 0x32)) yield return w;
        C(host, 4);
    }

    /// <summary>
    /// 20B3:05B4 – for the places 0…3 every player with that rank (DS:3D42) in player order: the grid (0, 6, 24h, 0Dh) in colour
    /// 9, the text DS:108F at (0, 0Ah), the place + 1 at (1Eh, 0Ah), the wealth DS:2F06 as "$" and 5 digits at (0, 12h), all in
    /// colour 1, executed; the reveal 069A; 200 retraces. At the end one more reveal 069A (DS:37AA = 4).
    /// </summary>
    // [ORIGINAL] 20B3:05B4
    // [ORIGINAL] 20B3:05B4 instruction count: 5 and the place test 2; per place 1 (jmp), 2 and the player test 2; per player 1
    // (jmp) and 7 to the rank test, another rank 1 + 1 (jmp, inc), this place 1 with 0A96:001B, 11 with 04D7, 1 + 12 with
    // 0525, 1 + 16 with 057A, 1 + 18 with 05FB, 1 + 1 with 06A8, 1 with 069A, 5 with 21FD:0185(200), 2 + 1 (inc); the player
    // test 2; per place 1 (inc) and the place test 2; 1 with 069A, 3 for the return
    public static IEnumerable<FieldWait> Places(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page)
    {
        C(host, 5 + 2);
        for (short si = 0; si <= 3; si++)
        {
            short place = si;
            C(host, 1 + 2 + 2);
            foreach (var w in ForPlayers(d, p => Place(d, random, host, page, p, place))) yield return w;
            C(host, 1 + 2);
        }
        C(host, 1);
        Reveal(d, random, host, page);
        C(host, 3);
    }

    private static IEnumerable<FieldWait> Place(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page, int p,
        short place)
    {
        C(host, 1 + 7);
        if (d.U8(At(L.Rank + p)) != place)
        {
            C(host, 1 + 1 + 2);
            yield break;
        }
        C(host, 1);
        Clear(host, page);
        C(host, 11);
        FillRect(host, page, 0, 6, 0x24, 0x0D, 9);
        C(host, 1 + 12);
        Emit(host, E.Text, 0, 0x0A, RankText, unchecked((short)L.Segment), 1, -1);
        page.SelectFont(d);
        page.Text(0, 0x0A, d.Bytes.AsSpan(RankText, Strlen(d, RankText)).ToArray(), 1);
        short n = Int16Math.S(place + 1);
        C(host, 1 + 16);
        Emit(host, E.Number, 0x1E, 0x0A, n, (short)(n < 0 ? -1 : 0), 1, 1, -1);
        page.Text(0x1E, 0x0A, NumberText(d, (uint)(int)n, 1, false), 1);
        uint wealth = d.U32(At(L.CurrentWealth + Int16Math.S(p << 2)));
        C(host, 1 + 18);
        Emit(host, E.Money, 0, 0x12, unchecked((short)wealth), unchecked((short)(wealth >> 16)), 5, 1, -1);
        page.Text(0, 0x12, NumberText(d, wealth, 5, true), 1);
        C(host, 1 + 1);
        Execute(host, page);
        C(host, 1);
        Reveal(d, random, host, page);
        C(host, 5);
        foreach (var w in Delay(host, 0xC8)) yield return w;
        C(host, 2 + 1 + 2);
    }

    /// <summary>
    /// 20B3:069A – the reveal in 1D4h steps: per step a cell (x = random(23h) ∈ 0…35, y = random(0Ch) ∈ 0…12, 468 cells) whose pixel (x, y + 6) on the
    /// draw page (23CD:06DE) is not the target (2 on card 1 (DS:090E), else 6), drawn anew until it is not; a pixel 1 copies
    /// the black block (0, 5·DS:37AA + 8Fh), any other the picture's own cell (5x + 88h, 5y + 14h), 5 × 5 to (5x + 88h,
    /// 5y + 14h) on the page shown (0B67:01D4/0206); then the pixel (x, y + 6) in colour 2 on the draw page. At the end the
    /// grid in colour 9 again. No frame: the steps run within one frame. The number of draws depends on the pixels read.
    /// </summary>
    // [ORIGINAL] 20B3:069A
    // [ORIGINAL] 20B3:069A instruction count: 7 to the mode test, 2 (VGA) or 1, 2 and the loop test 2; per step 1 (jmp); per
    // draw 3 with 21FD:01BA, 5 with the second, 7 with 23CD:06DE (Catastrophes.PixelReadCost), 5 to the target test, the target
    // 1 (jmp back), else 1 (jmp) and 2 for the colour test, colour 1 8, else 10; 1 with 0B67:01D4, 1 with 0A96:001B, 17 with
    // 0030, 1 + 1 with 06A8, 1 with 0B67:0206, 1 with 001B, 7 with 03FB, 1 + 1 with 06A8, 1 (inc) and the loop test 2; then 1
    // with 001B, 11 with 04D7, 1 + 1 with 06A8 and 5 for the return
    public static void Reveal(Dgroup d, OriginalRandom random, IEndingHost host, EndingPage page)
    {
        short target = (short)(d.S16(Planting.CardMode) == 1 ? 2 : 6);
        C(host, 7 + (target == 2 ? 2 : 1) + 2 + 2);
        for (short count = 0; count < RevealCells; count++)
        {
            short x, y, v;
            C(host, 1);
            do
            {
                if (host.Cost is { } c) c.Charge(3 + OriginalRandom.Cost(random.Seed, GridWidth));
                x = random.Next(GridWidth);
                if (host.Cost is { } c2) c2.Charge(5 + OriginalRandom.Cost(random.Seed, GridHeight));
                y = random.Next(GridHeight);
                C(host, 7 + Disasters.Catastrophes.PixelReadCost + 5);
                v = host.ReadPixel(page.Page, x, Int16Math.S(y + 6));
                Emit(host, E.ReadPixel, x, Int16Math.S(y + 6), v);
                if (v == target) C(host, 1);
            }
            while (v == target);
            short sx, sy;
            C(host, 1 + 2);
            if (v == 1)
            {
                C(host, 8);
                sx = 0;
                sy = Int16Math.S(d.S8(L.ActivePlayer) * 5 + 0x8F);
            }
            else
            {
                C(host, 10);
                sx = Int16Math.S(x * 5 + 0x88);
                sy = Int16Math.S(y * 5 + 0x14);
            }
            C(host, 1);
            Emit(host, E.DrawShownPage);
            page.DrawOnShown();
            C(host, 1);
            Clear(host, page);
            C(host, 17);
            Blit(host, page, sx, sy, 5, 5, Int16Math.S(x * 5 + 0x88), Int16Math.S(y * 5 + 0x14));
            C(host, 1 + 1);
            Execute(host, page);
            C(host, 1);
            Emit(host, E.DrawHiddenPage);
            page.DrawOnHidden();
            C(host, 1);
            Clear(host, page);
            C(host, 7);
            Emit(host, E.Pixel, x, Int16Math.S(y + 6), 2);
            page.SetPixel(x, Int16Math.S(y + 6), 2);
            C(host, 1 + 1);
            Execute(host, page);
            C(host, 1 + 2);
        }
        C(host, 1);
        Clear(host, page);
        C(host, 11);
        FillRect(host, page, 0, 6, 0x24, 0x0D, 9);
        C(host, 1 + 1);
        Execute(host, page);
        C(host, 5);
    }

    /// <summary>
    /// 20B3:07BA – the orbit: object 0 shown with frame 5; for si = 120 down to 0 per frame flip, restore, 2 retraces, position
    /// (sin si / 8 + A0h, 64h − cos si / 11) and below 50 every tenth step (si mod 10 = 9) frame si / 10, objects; then object 0
    /// hidden, restore, flip.
    /// </summary>
    // [ORIGINAL] 20B3:07BA
    // [ORIGINAL] 20B3:07BA instruction count: 4 with the call of 0D65, 3 with 0D77, 3 and the test 2; per step 1 with 21FD:051F,
    // 2 with 23CD:071C, 6 with 21FD:0185(2), 4 with 0BF0, 8 with 0B7D, 9 to the test of si &lt; 50, then 6 to the test of the tenth
    // and with it 6 with 0D77 and 1; 2 with 06E9, 2 and the test 2; 3 with 21AF:045E, 3 with 071C, 2 with 051F, 3 for the return
    public static IEnumerable<FieldWait> Orbit(Dgroup d, IEndingHost host, EndingPage page)
    {
        C(host, 4);
        ShowObject0(d, host);
        C(host, 3 + FrameCost);
        Frame(d, 5);
        C(host, 3 + 2);
        for (short si = 0x78; si >= 0; si--)
        {
            C(host, 1);
            foreach (var w in Flip(d, host, page)) yield return w;
            C(host, 2);
            Emit(host, F.RestoreObjects);
            C(host, 6);
            foreach (var w in Delay(host, 2)) yield return w;
            C(host, 4 + SinCost(si) + 8 + CosCost(si) + 9);
            d.Set(At(Planting.ObjectX), Int16Math.S(Int16Math.Div(Sin(d, si), 8) + 0xA0));
            d.Set(At(Planting.ObjectY), Int16Math.S(0x64 - Int16Math.Div(Cos(d, si), 0x0B)));
            if (si < 0x32)
            {
                C(host, 6);
                if (Int16Math.Mod(si, 0x0A) == 9)
                {
                    C(host, 6 + FrameCost + 1);
                    Frame(d, Int16Math.Div(si, 0x0A));
                }
            }
            C(host, 2);
            Emit(host, F.DrawObjects);
            C(host, 2 + 2);
        }
        C(host, 3);
        HideObject(d, host, 0);
        C(host, 3);
        Emit(host, F.RestoreObjects);
        C(host, 2);
        foreach (var w in Flip(d, host, page)) yield return w;
        C(host, 3);
    }

    // ------------------------------------------------------------------ 0863 ranking

    /// <summary>
    /// 20B3:0863 – the ranking: V-ENDE, fade-out, object 0 with the frames of row 1 (0D0D(1)), the picture (0, 14h, 140h, C8h)
    /// to (0, 0) on both pages, frame DS:1080 / 13, object shown, palette DS:1040, fade-in; then per frame flip, restore, list,
    /// the blinking 0986 and the state DS:54D4 (0 400 frames, 1 and 5 the walk 09D4, 2 and 4 the bows 0A9F/0B40, 3 the drink
    /// 0ADC, 6 750 frames), list and objects, until state 7; 21FD:0665 and the wipe 0C05.
    /// </summary>
    // [ORIGINAL] 20B3:0863
    // [ORIGINAL] 20B3:0863 instruction count: 8 with the call of 186C:0002, 4 with 21FD:037D, 4 with 0D0D(1), 2 with 0A96:001B,
    // 13 with 0030, 1 + 1 with 21FD:060D, 6 with 0D77, 1 + 1 with 0D65, 4 with 026C, 2 + 1 with 0329, 2 with 001B, 1 (jmp)
    // and the state test 2; per frame 1 (jmp), 1 with 21FD:051F, 2 with 23CD:071C, 2 with 06A8, 1 with 001B, 1 with 0986, 3 to
    // the state range test, then 2 for the table jump: state 0 and 6 5, 1 at 0, 1 (jmp); 1–5 1 with the call, 1 (jmp); 1
    // with 06A8, 2 with 23CD:06E9, 1 and the state test 2; 1 with 21FD:0665, 1 with 0C05, 4 for the return
    public static IEnumerable<FieldWait> Ranking(Dgroup d, IEndingHost host, EndingPage page)
    {
        short di = 0x190, si = 0x2EE;
        C(host, 8);
        Load(d, host, page, null, RankPictureNumber);
        C(host, 4);
        foreach (var w in FadeOut(d, host)) yield return w;
        C(host, 1 + 3);
        ObjectFrameSet(d, host, 1);
        C(host, 2);
        Clear(host, page);
        C(host, 13);
        Blit(host, page, 0, 0x14, 0x140, 0xC8, 0, 0);
        C(host, 1 + 1);
        foreach (var w in BothPages(d, host, page)) yield return w;
        C(host, 6 + FrameCost);
        Frame(d, Int16Math.Div(d.S16(Walk), 0x0D));
        C(host, 1 + 1);
        ShowObject0(d, host);
        C(host, 4);
        Emit(host, F.BasePalette, RankPalette);
        C(host, Planting.PaletteCopyCost + 2 + 1);
        foreach (var w in FadeIn(d, host)) yield return w;
        C(host, 2);
        d.Set(RankState, (short)0);
        Clear(host, page);
        C(host, 1 + 2);
        while (d.S16(RankState) != 7)
        {
            C(host, 1 + 1);
            foreach (var w in Flip(d, host, page)) yield return w;
            C(host, 2);
            Emit(host, F.RestoreObjects);
            C(host, 2);
            Execute(host, page);
            C(host, 1);
            Clear(host, page);
            C(host, 1);
            Blink(d, host, page);
            C(host, 3);
            ushort state = d.U16(RankState);
            if (state <= 6) C(host, 2);
            switch (state)
            {
                case 0:
                    di = Int16Math.S(di - 1);
                    C(host, 5 + (di == 0 ? 1 : 0) + 1);
                    if (di == 0) d.Set(RankState, (short)1);
                    break;
                case 1:
                case 5:
                    C(host, 1);
                    WinnerWalk(d, host);
                    C(host, 1);
                    break;
                case 2:
                    C(host, 1);
                    Bow(d, host, Bow1, 7, 3);
                    C(host, 1);
                    break;
                case 3:
                    C(host, 1);
                    Toast(d, host, page);
                    C(host, 1);
                    break;
                case 4:
                    C(host, 1);
                    Bow(d, host, Bow2, 5, 5);
                    C(host, 1);
                    break;
                case 6:
                    si = Int16Math.S(si - 1);
                    C(host, 5 + (si == 0 ? 1 : 0) + 1);
                    if (si == 0) d.Set(RankState, (short)7);
                    break;
            }
            C(host, 1);
            Execute(host, page);
            C(host, 2);
            Emit(host, F.DrawObjects);
            C(host, 1 + 2);
        }
        C(host, 1);
        foreach (var w in LastFrame(d, host, page)) yield return w;
        C(host, 1);
        foreach (var w in Wipe(d, host, page)) yield return w;
        C(host, 4);
    }

    /// <summary>20B3:0986 – the blinking: DS:1082 counts down; at 0 the next of four pictures (DS:1084) at (D6h, A1h), timer 6.</summary>
    // [ORIGINAL] 20B3:0986
    // [ORIGINAL] 20B3:0986 instruction count: 7 to the timer test, running 1 + 2; else 5 to the picture test, 1 above 3, 16 with
    // the call of 0A96:0030, 2 + 2 for the return
    public static void Blink(Dgroup d, IEndingHost host, EndingPage page)
    {
        C(host, 7);
        d.Set(BlinkTimer, Int16Math.S(d.S16(BlinkTimer) - 1));
        if (d.S16(BlinkTimer) > 0)
        {
            C(host, 1 + 2);
            return;
        }
        d.Set(BlinkStep, unchecked((byte)(d.U8(BlinkStep) + 1)));
        C(host, 5);
        if (d.S8(BlinkStep) > 3)
        {
            C(host, 1);
            d.Set(BlinkStep, (byte)0);
        }
        C(host, 16);
        Blit(host, page, Int16Math.S(d.S8(BlinkStep) << 4), 0xEB, 0x10, 0x15, 0xD6, 0xA1);
        C(host, 2 + 2);
        d.Set(BlinkTimer, (short)6);
    }

    /// <summary>
    /// 20B3:09D4 – the winner's walk: DS:1080 one up in state 1, one down otherwise. Below 0: object 0 hidden, state 6. Below
    /// 44h: straight at (1080 + 11h, 73h), frame 1080 / 11 where 1080 mod 11 = 5. Below 1D9h: on a circle, angle
    /// s = B4h − 2·(1080 − 44h), at (sin s / 21h + 55h, 69h − cos s / 21h − 14h). Below 1ECh: straight at (1080 − 166h, 55h).
    /// Otherwise state 2.
    /// </summary>
    // [ORIGINAL] 20B3:09D4
    // [ORIGINAL] 20B3:09D4 instruction count: 5, state 1 2 else 1; per range test 2; below 0 3 with 21AF:045E and 3; below 44h
    // 10, at the fifth step 6 with 0D77 and 1, 1 (jmp); below 1D9h 8 with 0BF0, 8 with 0B7D, 9; below 1ECh 5; else 1; 3 for
    // the return
    public static void WinnerWalk(Dgroup d, IEndingHost host)
    {
        C(host, 5 + (d.S16(RankState) == 1 ? 2 : 1) + 2 + 3);
        d.Set(Walk, Int16Math.S(d.S16(Walk) + (d.S16(RankState) == 1 ? 1 : -1)));
        short w = d.S16(Walk);
        if (w < 0)
        {
            C(host, 3);
            HideObject(d, host, 0);
            C(host, 3);
            d.Set(RankState, (short)6);
        }
        else if (w < 0x44)
        {
            C(host, 2 + 10 + 1);
            d.Set(At(Planting.ObjectX), Int16Math.S(w + 0x11));
            d.Set(At(Planting.ObjectY), (short)0x73);
            if (Int16Math.Mod(w, 0x0B) == 5)
            {
                C(host, 6 + FrameCost + 1);
                Frame(d, Int16Math.Div(w, 0x0B));
            }
        }
        else if (w < 0x1D9)
        {
            short s = Int16Math.S(0xB4 - Int16Math.S(Int16Math.S(w - 0x44) << 1));
            C(host, 2 + 2 + 8 + SinCost(s) + 8 + CosCost(s) + 9);
            d.Set(At(Planting.ObjectX), Int16Math.S(Int16Math.Div(Sin(d, s), 0x21) + 0x55));
            d.Set(At(Planting.ObjectY), Int16Math.S(0x69 - Int16Math.Div(Cos(d, s), 0x21) - 0x14));
        }
        else if (w < 0x1EC)
        {
            C(host, 2 + 2 + 2 + 5);
            d.Set(At(Planting.ObjectX), Int16Math.S(w - 0x166));
            d.Set(At(Planting.ObjectY), (short)0x55);
        }
        else
        {
            C(host, 2 + 2 + 2 + 1);
            d.Set(RankState, (short)2);
        }
    }

    /// <summary>
    /// 20B3:0A9F (counter DS:1085, frames 6 and 7, next state 3) and 20B3:0B40 (counter DS:1089, frames 6 and 5, next state 5):
    /// the counter one down; at 10 frame 6, at 5 the second frame, at 0 the next state.
    /// </summary>
    // [ORIGINAL] 20B3:0A9F, 20B3:0B40
    // [ORIGINAL] 20B3:0A9F, 20B3:0B40 instruction count: 7 to the test of 10, there 3 with 0D77 and 2; else 2 to the test of 5,
    // there 3 with 0D77 and 2; else 2, at 0 1; 2 for the return
    public static void Bow(Dgroup d, IEndingHost host, int counter, short second, short next)
    {
        d.Set(counter, Int16Math.S(d.S16(counter) - 1));
        short c = d.S16(counter);
        if (c == 0x0A)
        {
            C(host, 7 + 3 + FrameCost + 2 + 2);
            Frame(d, 6);
        }
        else if (c == 5)
        {
            C(host, 7 + 2 + 3 + FrameCost + 2 + 2);
            Frame(d, second);
        }
        else
        {
            C(host, 7 + 2 + 2 + (c == 0 ? 1 : 0) + 2);
            if (c == 0) d.Set(RankState, next);
        }
    }

    /// <summary>
    /// 20B3:0ADC – the drink: pixels (DS:1087 / 20 + 91h, 5Bh) in colour 0 and (… + 90h, 5Bh) in colour 1; DS:1087 one up; above
    /// 100 one winner less (DS:54D6): while some are left DS:1087 = 0, else state 4.
    /// </summary>
    // [ORIGINAL] 20B3:0ADC
    // [ORIGINAL] 20B3:0ADC instruction count: 13 with the call of 0A96:03FB, 1 + 11 with the second, 1 + 5 to the test of 100;
    // above 5, 2 with winners left, else 1; 2 for the return
    public static void Toast(Dgroup d, IEndingHost host, EndingPage page)
    {
        short x = Int16Math.Div(d.S16(Drink), 0x14);
        C(host, 13);
        Emit(host, E.Pixel, Int16Math.S(x + 0x91), 0x5B, 0);
        page.SetPixel(Int16Math.S(x + 0x91), 0x5B, 0);
        C(host, 1 + 11);
        Emit(host, E.Pixel, Int16Math.S(x + 0x90), 0x5B, 1);
        page.SetPixel(Int16Math.S(x + 0x90), 0x5B, 1);
        C(host, 1 + 5 + 2);
        d.Set(Drink, Int16Math.S(d.S16(Drink) + 1));
        if (d.S16(Drink) <= 0x64) return;
        d.Set(Winners, unchecked((byte)(d.U8(Winners) - 1)));
        if (d.S8(Winners) > 0)
        {
            C(host, 5 + 2);
            d.Set(Drink, (short)0);
        }
        else
        {
            C(host, 5 + 1);
            d.Set(RankState, (short)4);
        }
    }

    /// <summary>
    /// 20B3:0C05 – the wipe: drawing on the page shown (21FD:0590); 60 pairs of vertical lines from the sides (no frame); 200
    /// steps of four lines in colour 0, from step 80 on every 16th with a palette step 21FD:03EB(0, n); blend colour 0, flip,
    /// object restore records cleared (21AF:04CD).
    /// </summary>
    // [ORIGINAL] 20B3:0C05
    // [ORIGINAL] 20B3:0C05 instruction count: 6 with the call of 21FD:0590, 2 and the test 2; per pair 1 with 0A96:001B, 8 with
    // 0A69:002C, 1 + 10 with the second, 1 + 1 with 06A8, 1 and the test 2; 2 and the test 2; per step 1 (jmp), 1 with 001B,
    // 10 with 0A96:0433, 1 + 12 with each of the other three, 1 + 2 to the test of 50h, from it on 6 to the test of the 16th
    // and there 7 with 21FD:03EB and 2; 1 with 06A8, 1 and the test 2; 3 with 21FD:04DA, 1 + 1 with 051F, 1 with 21AF:04CD, 4
    // for the return
    public static IEnumerable<FieldWait> Wipe(Dgroup d, IEndingHost host, EndingPage page)
    {
        short di = 0;
        C(host, 6);
        Emit(host, E.DrawOnShownPage);
        page.Page.DrawOnShownPage();
        yield return FieldWait.Retrace; // 0B67:0238
        yield return FieldWait.Retrace; // 0B67:028F
        C(host, 2 + 2);
        for (short si = 0; si <= 0x3B; si++)
        {
            C(host, 1);
            Clear(host, page);
            C(host, 8);
            Emit(host, E.VerticalLine, si, 0, 0xC8, 0);
            C(host, 1 + 10);
            Emit(host, E.VerticalLine, Int16Math.S(0x13F - si), 0, 0xC8, 0);
            C(host, 1 + 1);
            Execute(host, page);
            C(host, 1 + 2);
        }
        C(host, 2 + 2);
        for (short si = 0; si <= 0xC7; si++)
        {
            C(host, 1 + 1);
            Clear(host, page);
            C(host, 10);
            Emit(host, E.Line, 0x3C, 0, 0x103, si, 0);
            C(host, 1 + 12);
            Emit(host, E.Line, 0x103, 0, Int16Math.S(0x103 - si), 0xC7, 0);
            C(host, 1 + 12);
            Emit(host, E.Line, 0x103, 0xC7, 0x3C, Int16Math.S(0xC7 - si), 0);
            C(host, 1 + 12);
            Emit(host, E.Line, 0x3C, 0xC7, Int16Math.S(si + 0x3C), 0, 0);
            C(host, 1 + 2);
            if (si >= 0x50)
            {
                C(host, 6);
                if (Int16Math.Mod(si, 0x10) == 0)
                {
                    di = Int16Math.S(di + 1);
                    C(host, 7);
                    Emit(host, E.PaletteStep, 0, di);
                    // [ORIGINAL] 21FD:03EB – 2295:00C5 (one retrace) only when DS:090E = 1
                    if (d.S16(Planting.CardMode) == 1) yield return FieldWait.Retrace;
                    C(host, 2);
                }
            }
            C(host, 1);
            Execute(host, page);
            C(host, 1 + 2);
        }
        C(host, 3);
        Emit(host, E.BlendColor, 0);
        C(host, 1 + 1);
        foreach (var w in Flip(d, host, page)) yield return w;
        C(host, 1);
        Emit(host, F.ResetObjectRestore);
        C(host, 4);
    }

    // ------------------------------------------------------------------ objects and helpers

    /// <summary>
    /// 20B3:0D0D(arg) – object 0 on layer 7 (DS:330E), buffers (0, 120h, 0, 120h, 7), eight frames i at (10h·i, DS:108B[arg])
    /// with masks (10h·i, 37h).
    /// </summary>
    // [ORIGINAL] 20B3:0D0D
    // [ORIGINAL] 20B3:0D0D instruction count: 4, 11 with the call of 21AF:022B, 1 + 2 and the test 2; per frame 17 with 21AF:00CA,
    // 2 and the test 2; 3 for the return (the bodies of 022B and 00CA: ObjectRoutineCost)
    public static void ObjectFrameSet(Dgroup d, IEndingHost host, short arg)
    {
        d.Set(At(Planting.ObjectLayer), (short)7);
        short y = d.S16(Word(ObjectFrames, arg));
        if (host.Cost is { } c)
        {
            long n = 4 + 11 + ObjectRoutineCost.Buffers(d, 0x120, 0, 0x120, 7) + 1 + 2 + 2 + 3;
            for (short si = 0; si <= 7; si++) n += 17 + ObjectRoutineCost.Image(d, Int16Math.S(si << 4), y) + 2 + 2;
            c.Charge(n);
        }
        Emit(host, F.ObjectBuffers, 0, 0x120, 0, 0x120, 7);
        for (short si = 0; si <= 7; si++)
            Emit(host, F.ObjectImage, 0, si, Int16Math.S(si << 4), y, Int16Math.S(si << 4), 0x37);
    }

    /// <summary>20B3:0D65 – 21AF:0412(0, 0): object 0 shown with frame 0 (core part).</summary>
    // [ORIGINAL] 20B3:0D65
    // [ORIGINAL] 20B3:0D65 instruction count: 7 with the call of 21AF:0412 (32), 4 for the return
    public static void ShowObject0(Dgroup d, IEndingHost host)
    {
        C(host, 7 + 32 + 4);
        Planting.ShowCursor(d, host, 0);
    }

    /// <summary>20B3:0D77(n) – frame of object 0 (DS:3324).</summary>
    // [ORIGINAL] 20B3:0D77
    public static void Frame(Dgroup d, short n) => d.Set(At(Planting.ObjectFrame), n);

    /// <summary>Instructions of 20B3:0D77 (#429).</summary>
    // [ORIGINAL] 20B3:0D77 instruction count: push, mov, mov, mov, pop, retf
    private const long FrameCost = 6;

    /// <summary>Instructions of 20B3:0B7D(<paramref name="a"/>) (#429).</summary>
    // [ORIGINAL] 20B3:0B7D instruction count: 5, the test of 360 2 and per reduction 3 + 2, 1 (jmp), the test of 0 2 and per
    // raise 3 + 2, 2 for the test of 90: below 4; else 2 for the test of 180: below 8; else 2 for the test of 270: below 5, else 7;
    // 3 for the return
    private static long CosCost(short a)
    {
        long n = 5 + 2 + 1 + 2 + 2 + 3;
        short si = a;
        while (si >= 0x168)
        {
            si = Int16Math.S(si - 0x168);
            n += 5;
        }
        while (si < 0)
        {
            si = Int16Math.S(si + 0x168);
            n += 5;
        }
        return n + (si < 0x5A ? 4 : si < 0xB4 ? 2 + 8 : si < 0x10E ? 2 + 2 + 5 : 2 + 2 + 7);
    }

    /// <summary>Instructions of 20B3:0BF0(<paramref name="a"/>) with its call of 0B7D(a + 90) (#429).</summary>
    // [ORIGINAL] 20B3:0BF0 instruction count: 7 with the call of 0B7D, 5 for the return
    private static long SinCost(short a) => 7 + CosCost(Int16Math.S(a + 0x5A)) + 5;

    /// <summary>20B3:0B7D(a) – cos a from the table DS:0D17 (a reduced to 0…359 by steps of 360; signs by quadrant).</summary>
    // [ORIGINAL] 20B3:0B7D
    public static short Cos(Dgroup d, short a)
    {
        short si = a;
        while (si >= 0x168) si = Int16Math.S(si - 0x168);
        while (si < 0) si = Int16Math.S(si + 0x168);
        if (si < 0x5A) return d.S16(Word(CosTable, si));
        if (si < 0xB4) return Int16Math.S(-d.S16(Word(CosTable, Int16Math.S(0x5A - (si - 0x5A)))));
        if (si < 0x10E) return Int16Math.S(-d.S16(At(0x0BAF + Int16Math.S(si << 1))));
        return d.S16(Word(CosTable, Int16Math.S(0x5A - (si - 0x10E))));
    }

    /// <summary>20B3:0BF0(a) – sin a = −cos(a + 90).</summary>
    // [ORIGINAL] 20B3:0BF0
    public static short Sin(Dgroup d, short a) => Int16Math.S(-Cos(d, Int16Math.S(a + 0x5A)));

    /// <summary>21AF:045E(object): the object's visible byte cleared (core part of the event).</summary>
    // [ORIGINAL] 21AF:045E
    private static void HideObject(Dgroup d, IEndingHost host, short obj)
    {
        C(host, Robots.Lineup.Lineup.HideObjectCost);
        Emit(host, E.HideObject, obj);
        d.Set(At(FieldCursor.Sprite + Obj(obj)), (byte)0);
    }

    /// <summary>0609:1879(40h·p + 20h, 6, rank) for player <paramref name="p"/> (= DS:37AA).</summary>
    private static void Emblem(Dgroup d, IEndingHost host, int p, short rank)
    {
        Emit(host, E.Emblem, Int16Math.S((p << 6) + 0x20), 6, rank, (short)P(d));
        C(host, Week.ReportCost.Emblem(rank));
    }

    private static void Load(Dgroup d, IEndingHost host, EndingPage page, Func<int, IndexedImage>? images, int picture)
    {
        short n = d.S16(picture);
        Emit(host, F.LoadImage, n);
        page.Atlas = images?.Invoke(n);
    }

    private static void Clear(IEndingHost host, EndingPage page)
    {
        Emit(host, F.ClearList);
        page.Clear();
    }

    private static void Execute(IEndingHost host, EndingPage page)
    {
        Emit(host, F.RunList);
        page.Run();
    }

    private static void Blit(IEndingHost host, EndingPage page, short sx, short sy, short w, short h, short dx, short dy)
    {
        Emit(host, F.DrawCommand, sx, sy, w, h, dx, dy);
        page.Blit(sx, sy, w, h, dx, dy);
    }

    private static void FillRect(IEndingHost host, EndingPage page, short x, short y, short w, short h, short colour)
    {
        Emit(host, E.FillRect, x, y, w, h, colour);
        page.FillRect(x, y, w, h, colour);
    }

    /// <summary>21FD:0620 – 23CD:071C, 0A96:001B.</summary>
    // [ORIGINAL] 21FD:0620
    // [ORIGINAL] 21FD:0620 instruction count: 4 with the call of 23CD:071C, 2 with 0A96:001B, 2 for the return
    private static void RestoreAndClear(IEndingHost host, EndingPage page)
    {
        C(host, 4);
        Emit(host, F.RestoreObjects);
        C(host, 2);
        Clear(host, page);
        C(host, 2);
    }

    /// <summary>21FD:0634 – list, objects, flip, restore, list, objects.</summary>
    // [ORIGINAL] 21FD:0634
    // [ORIGINAL] 21FD:0634 instruction count: 3 with the call of 0A96:06A8, 2 with 23CD:06E9, 3 with 21FD:051F, 2 with 071C, 2
    // with 06A8, 2 with 06E9, 3 for the return
    private static IEnumerable<FieldWait> ListAndObjectsOnBothPages(Dgroup d, IEndingHost host, EndingPage page)
    {
        C(host, 3);
        Execute(host, page);
        C(host, 2);
        Emit(host, F.DrawObjects);
        C(host, 3);
        foreach (var w in Flip(d, host, page)) yield return w;
        C(host, 2);
        Emit(host, F.RestoreObjects);
        C(host, 2);
        Execute(host, page);
        C(host, 2);
        Emit(host, F.DrawObjects);
        C(host, 3);
    }

    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    // [ORIGINAL] 21FD:060D instruction count of its own (the list and the flip are the output's): 5 before the flip, 3 after it
    private static IEnumerable<FieldWait> BothPages(Dgroup d, IEndingHost host, EndingPage page)
    {
        Emit(host, F.ListOnBothPages);
        page.RunOnBothPages();
        C(host, 5);
        foreach (var w in Planting.Flip(d)) yield return w;
        C(host, 3);
    }

    private static IEnumerable<FieldWait> Flip(Dgroup d, IEndingHost host, EndingPage page)
    {
        Emit(host, F.FlipPages);
        page.Page.Flip();
        return Planting.Flip(d);
    }

    /// <summary>21FD:0665 – flip, restore, list, objects.</summary>
    // [ORIGINAL] 21FD:0665
    private static IEnumerable<FieldWait> LastFrame(Dgroup d, IEndingHost host, EndingPage page)
    {
        Emit(host, F.LastFrame);
        page.Page.Flip();
        page.Run();
        return Planting.Flip(d);
    }

    private static IEnumerable<FieldWait> Delay(IEndingHost host, short n)
    {
        Emit(host, F.Delay, n, 0);
        return Planting.Retraces(n, 0);
    }

    private static IEnumerable<FieldWait> FadeOut(Dgroup d, IEndingHost host)
    {
        Emit(host, F.FadeOut, 0);
        return Planting.Fade(d, 4);
    }

    private static IEnumerable<FieldWait> FadeIn(Dgroup d, IEndingHost host)
    {
        Emit(host, F.FadeIn);
        return Planting.Fade(d, 3);
    }

    private static int Strlen(Dgroup d, int offset)
    {
        int n = 0;
        while (d.U8(At(offset + n)) != 0) n++;
        return n;
    }

    /// <summary>
    /// The text of 0A96:057A/05FB: 2295:0001(number, digits) – "%*lu", leading blanks and zeros (at most digits − 1) replaced
    /// by DS:1126 – with a leading "$" for 05FB; negative amounts of 05FB as <see cref="AmountText.Negative"/>.
    /// </summary>
    // [ORIGINAL] 2295:0001 – as IncidentText.FormatNumber (widths 1 and 5 here)
    private static byte[] NumberText(Dgroup d, uint number, int width, bool dollar)
    {
        if (dollar && unchecked((int)number) < 0)
            return Encoding.Latin1.GetBytes(AmountText.Negative(unchecked((int)number), width, true, (char)d.U8(Events.IncidentText.NumberFill)));
        string s = number.ToString(CultureInfo.InvariantCulture).PadLeft(width);
        var digits = s.Select(c => (byte)c).ToArray();
        for (int i = 0; width - 1 > i; i++)
        {
            if (digits[i] is (byte)' ' or (byte)'0') digits[i] = d.U8(Events.IncidentText.NumberFill);
            else break;
        }
        var text = digits.AsSpan(0, width).ToArray();
        return dollar ? [(byte)'$', .. text] : text;
    }
}
