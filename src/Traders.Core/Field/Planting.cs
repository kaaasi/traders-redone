using Traders.Core.Ai;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.Rules;
using Traders.Core.State;

namespace Traders.Core.Field;

/// <summary>
/// What the planting phase needs from outside the core's field layer: the helpers and computer hooks of lane anbau-ki
/// (0609:074D, 0609:100F, 135D:0AB3, 135D:0935), the controls (0E9E:037A), the pause check (21FD:0245) and the wait loop of
/// lane bilanz (21FD:0004). Until those lanes are merged the tests answer them from the RefEmu.
/// </summary>
public interface IPlantingHost : IFieldOutput
{
    /// <summary>0609:074D – AL ≠ 0 if an HQ may be built on the field (DS:2EB0, DS:2F00).</summary>
    bool CanPlaceHq(Dgroup d);

    /// <summary>
    /// The player at turn has no HQ and no free field is left to build one: the turn ends (<see cref="HqAnywhere.NoPlaceLeft"/>). Never in the original.
    /// </summary>
    bool NoPlaceForHq(Dgroup d) => false;

    /// <summary>0609:100F(x, y) – AL = 1 if a neighbour field belongs to the player at turn.</summary>
    bool HasOwnNeighbour(Dgroup d, short x, short y);

    /// <summary>135D:0AB3 – the computer at turn has built its HQ.</summary>
    void ComputerPlacedHq(Dgroup d);

    /// <summary>135D:0935 – the computer at turn has bought a free field.</summary>
    void ComputerBoughtField(Dgroup d);

    /// <summary>0E9E:037A – reads the controls and writes the actions DS:3308 (ControlReader.ReadActions).</summary>
    void ReadControls(Dgroup d);

    /// <summary>
    /// 21FD:0245 – pause key check; the frames it waits (<see cref="Planting.Pause"/> is the original's, a test host may
    /// record the call instead).
    /// </summary>
    IEnumerable<FieldWait> PauseCheck(Dgroup d);

    /// <summary>21FD:0004(mode) – wait loop of lane bilanz, frame by frame (retraces, random draws).</summary>
    IEnumerable<FieldWait> WaitLoop(Dgroup d, OriginalRandom random, short mode);

    /// <summary>Receiver of the computing time of the field loop (#429); null charges nothing.</summary>
    LogicCost? Cost => null;
}

/// <summary>
/// The texts of the second field round's notice (0609:0204 with DS:1582 = 1, from 0609:0080): zero-terminated strings in the
/// far text buffer, an explicit input like the text file of the program start. Only asked for non-null pointers.
/// </summary>
public interface IFieldTexts
{
    /// <summary>The bytes of the zero-terminated string at the far address (without the terminator).</summary>
    byte[] FarString(ushort offset, ushort segment);
}

/// <summary>What the planting phase waits for before it continues: a retrace (one frame) or a poll of the key table.</summary>
public enum FieldWait
{
    /// <summary>A retrace wait 0D73:00D3 (in a page flip, a fade or 21FD:0185): the phase continues in the next frame.</summary>
    Retrace,

    /// <summary>A busy key loop (pause 21FD:0245) reads the key table again; the key changes in a later frame.</summary>
    Poll,
}

/// <summary>
/// Planting phase 0609:0004 (finding docs/routines/0609_0004_anbau.md): preparation of the players, the field set-up
/// 0609:00D6, the field loop 0609:03E0 one pass at a time, the field actions 0609:064D with HQ, selling and planting, the cursor
/// movement 0609:1FE0 and the settlement of sold fields 0609:0FA9. Works on the data segment like the original; drawing and
/// sound are emitted as <see cref="FieldEvent"/>s in the original's order, the random draws of the border (0609:13C5) are
/// done here.
/// </summary>
public static class Planting
{
    // DS offsets (docs/analyse/DATENLAYOUT.md, section of lane anbau).
    public const int NoTime = FieldCursor.NoTime;        // byte, 1 = second field round of 0609:0080 (moves cost no time)
    public const int Mode = FieldCursor.Mode;            // byte[4]: 2 build HQ, 3 move, 4 choose kind, 5 free field, 6 done
    public const int Purchase = 0x43FA;                  // byte[4], 1 = may take one free field this round
    public const int SoldX = 0x3CAF;                     // sbyte[4], field marked for sale (−1 = none)
    public const int SoldY = 0x3CB3;                     // sbyte[4]
    public const int PlantCost = DgroupLayout.LimitHigh; // sbyte, stock units per planted field (0609:1178)
    public const int Players = FieldCursor.Finished;     // byte, players still on the field
    public const int Objects = FieldCursor.Sprite;       // object records of 1Ah bytes (core part: +0, +2, +14h, +16h, +18h)
    public const int ObjectSize = 0x1A;
    public const int ObjectX = Objects + 0x14, ObjectY = Objects + 0x16, ObjectFrame = Objects + 0x18, ObjectLayer = Objects + 2;
    public const int PictureNumber = 0x08CE;             // word, picture of the field (V-ANBAU)

    private static int P(Dgroup d) => d.S8(FieldGrid.CurrentPlayer);
    private static int At(int offset) => Int16Math.U(offset);
    private static int Cell(int x, int y) => Int16Math.U(Int16Math.S(x * 6) + y);
    private static int Obj(int p) => Int16Math.U(Int16Math.S(p * ObjectSize));

    private static void Emit(IFieldOutput o, FieldEventKind k, params short[] args) => o.Emit(new FieldEvent(k, args));
    private static void Sound(IFieldOutput o, short a, short b) => Emit(o, FieldEventKind.Sound, a, b);

    private static void ForPlayers(Dgroup d, Action<int> body)
    {
        for (d.Set(FieldGrid.CurrentPlayer, (sbyte)0); d.S8(FieldGrid.CurrentPlayer) < 4;
             d.Set(FieldGrid.CurrentPlayer, unchecked((sbyte)(d.S8(FieldGrid.CurrentPlayer) + 1))))
            body(P(d));
    }

    /// <summary>0609:0004 up to the call of 0609:00D6: objects off, mode 2 (no HQ yet) or 3, purchase flag, DS:1582 = 0.</summary>
    // [ORIGINAL] 0609:0004
    public static void Prepare(Dgroup d, IFieldOutput output)
    {
        InitObjects(d, output);
        ForPlayers(d, p =>
        {
            d.Set(At(Mode + p), (byte)(d.S8(At(DgroupLayout.HqX + p)) == -1 ? 2 : 3));
            bool free = d.U8(At(DgroupLayout.FatMikeFlag + p)) == 0 && d.S8(FieldGrid.FreeFields) > 0;
            d.Set(At(Purchase + p), (byte)(free ? 1 : 0));
        });
        d.Set(NoTime, (byte)0);
    }

    /// <summary>21AF:000D, core part: all eight objects inactive (+0 = 0); tables and restore records are the output's.</summary>
    // [ORIGINAL] 21AF:000D – core part only (object records +0)
    public static void InitObjects(Dgroup d, IFieldOutput output)
    {
        Emit(output, FieldEventKind.InitObjects);
        for (int i = 0; i < 8; i++) d.Set(At(Objects + i * ObjectSize), (byte)0);
    }

    /// <summary>
    /// 0609:00D6 up to the field loop: picture, objects, palette, ranks, start positions, the board with its border draws,
    /// status and panels, cursor objects, the wait loop when DS:1582 = 0, an empty list. The frames are drained (see
    /// <see cref="SetupFrames"/>).
    /// </summary>
    public static void Setup(Dgroup d, OriginalRandom random, IPlantingHost host) => Drain(SetupFrames(d, random, host));

    /// <summary>
    /// 0609:00D6 up to the field loop, frame by frame: the fade-out 21FD:037D, the fade-in 21FD:0329, the flip of
    /// 21FD:060D and the wait loop yield their retraces (<see cref="Fade"/>, <see cref="Flip"/>).
    /// </summary>
    // [ORIGINAL] 0609:00D6
    // [ORIGINAL] 0609:00D6 instruction count after the fade-out: 1 + 4 for the call of 21FD:026C, 2 + 1 for 11E7, 1 for 0825:06CB,
    // the sold marks 2 + 4 * 7 + 2, 1 for 0160, 1 for 1BE5, 1 for 21FD:0329, 1 for 0204, 1 for 1EA3, 1 for 032A; 2 for the
    // round test, in the first round 3 for the wait loop and 1 after it; 1 for 0A96:001B and 1 for the field loop
    // [APPROX] Not counted: the load 186C:0002 and 0609:1F2D before the fade-out (a load pause, A064)
    public static IEnumerable<FieldWait> SetupFrames(Dgroup d, OriginalRandom random, IPlantingHost host)
    {
        var c = host.Cost;
        Emit(host, FieldEventKind.LoadImage, d.S16(PictureNumber));
        CursorObjects(d, host);
        Emit(host, FieldEventKind.FadeOut, 0x666);
        foreach (var w in Fade(d, FadeOutRetraces)) yield return w;
        c?.Charge(1 + 4 + PaletteCopyCost + 2 + 1);
        Emit(host, FieldEventKind.BasePalette, 0xA8);
        if (c is not null) c.Charge(WeatherColoursCost(d) + 1);
        WeatherColours(d, host);
        Ranking.Apply(d, c);
        c?.Charge(2 + 4 * 7 + 2 + 1);
        ForPlayers(d, p => d.Set(At(SoldX + p), (sbyte)-1));
        if (c is not null) c.Charge(StartPositionsCost(d) + 1);
        StartPositions(d);
        foreach (var w in BoardFrames(d, random, host, c)) yield return w;
        c?.Charge(1);
        Emit(host, FieldEventKind.FadeIn);
        foreach (var w in Fade(d, FadeInRetraces)) yield return w;
        c?.Charge(1);
        foreach (var w in StatusFrames(d, host, c)) yield return w;
        c?.Charge(1);
        foreach (var w in PanelsFrames(d, host, c)) yield return w;
        if (c is not null) c.Charge(1 + PlaceCursorsCost(d) + 2);
        PlaceCursors(d, host);
        if (d.U8(NoTime) == 0)
        {
            c?.Charge(3);
            foreach (var w in host.WaitLoop(d, random, 1)) yield return w;
            c?.Charge(1);
        }
        c?.Charge(1 + 1 + FieldLoopEntryCost);
        Emit(host, FieldEventKind.ClearList);
    }

    /// <summary>[ORIGINAL] 0609:03E0 instruction count from its entry to the call of the first flip: 3, 2 for the test, 1.</summary>
    public const long FieldLoopEntryCost = 3 + 2 + 1;

    /// <summary>[ORIGINAL] 21FD:026C instruction count (no branch: 10, 256 times 19 + 2, 2, 4).</summary>
    public const long PaletteCopyCost = 10 + 256 * (19 + 2) + 2 + 4;

    /// <summary>Instructions of 0609:11E7 with three calls of 21FD:02C9 (45 each) for weather 3 or 5.</summary>
    // [ORIGINAL] 0609:11E7 instruction count: 4 to the weather-3 test, 22 for its three colours; 2 to the weather-5 test, 21
    // for its colours; 2 for the return
    public static long WeatherColoursCost(Dgroup d) => d.U8(DgroupLayout.Weather) switch
    {
        3 => 4 + 22 + 3 * 45 + 2,
        5 => 4 + 2 + 21 + 3 * 45 + 2,
        _ => 4 + 2 + 2,
    };

    /// <summary>
    /// The whole planting phase 0609:0004 frame by frame: preparation, set-up 0609:00D6, the passes of the field loop
    /// 0609:03E0 while players are on the field, the last frame 21FD:0665 and the settlement 0609:0FA9. Every yielded wait is
    /// one frame of the phase machine.
    /// </summary>
    // [ORIGINAL] 0609:0004
    public static IEnumerable<FieldWait> Run(Dgroup d, OriginalRandom random, IPlantingHost host)
    {
        Prepare(d, host);
        foreach (var w in SetupFrames(d, random, host)) yield return w;
        while (Running(d))
            foreach (var w in PassFrames(d, random, host)) yield return w;
        Emit(host, FieldEventKind.LastFrame);
        foreach (var w in Flip(d)) yield return w;
        // [ORIGINAL] 0609:03E0, 00D6 and 0004 instruction count after the last frame 21FD:0665: 2 + 2 for the returns of 03E0 and
        // 00D6, 1 with the call of 0FA9, 2 for the return of 0004; then the week loop's call of the next routine (1777:023B)
        host.Cost?.Charge(2 + 2 + 1 + 2 + 1);
        Settle(d, host.Cost);
    }

    // Retrace waits per stage of the fades 21FD:037D (0185(4)) and 21FD:0329 (0185(3)), without the one in 2295:00C5.
    private const int FadeOutRetraces = 4, FadeInRetraces = 3;

    /// <summary>Display mode DS:090E (1 VGA; 2 and 63h Tandy).</summary>
    public const int CardMode = 0x090E;

    /// <summary>Key table entries read by the frame routines: keypad plus 4Eh, keypad minus 4Ah, P 19h.</summary>
    private const int KeypadPlus = DgroupLayout.KeyState + 0x4E, KeypadMinus = DgroupLayout.KeyState + 0x4A,
        PauseKey = DgroupLayout.KeyState + 0x19;

    /// <summary>
    /// The retraces of a fade 21FD:037D/0329/0353/03B4: eight stages, each with the retrace of 2295:00C5 (only in mode 1, from
    /// 21FD:03EB) and then 21FD:0185(<paramref name="perStage"/>).
    /// </summary>
    // [ORIGINAL] 21FD:037D – eight stages 03EB + 0185(4); 21FD:0329 – eight stages 03EB + 0185(3)
    // [ORIGINAL] 21FD:03EB – 2295:00C5 (one retrace) only when DS:090E = 1
    public static IEnumerable<FieldWait> Fade(Dgroup d, int perStage)
    {
        int stage = (d.S16(CardMode) == 1 ? 1 : 0) + perStage;
        for (int i = 0; i < 8 * stage; i++) yield return FieldWait.Retrace;
    }

    /// <summary>
    /// 21FD:051F – page flip: the new page is shown with a retrace (0B67:0238 → 0196/01B5), then one more (0B67:028F) unless
    /// keypad plus is held (DS:3D95), and 21FD:0185(4) with keypad minus held (DS:3D91); each key is read after the retrace
    /// before it.
    /// </summary>
    // [ORIGINAL] 21FD:051F
    public static IEnumerable<FieldWait> Flip(Dgroup d)
    {
        yield return FieldWait.Retrace;
        if (d.U8(KeypadPlus) == 0) yield return FieldWait.Retrace;
        if (d.U8(KeypadMinus) == 0) yield break;
        for (int i = 0; i < 4; i++) yield return FieldWait.Retrace;
    }

    /// <summary>
    /// 0609:0204, its frames: the status lines are drawn (event <see cref="FieldEventKind.DrawStatus"/>, the whole call is the
    /// scene's), then 21FD:060D flips the pages. In the second round (DS:1582 = 1) the free-field notice is typed first: font 1,
    /// 0A69:0288(0, 1Bh, 140h, DS:37E0, 2 lines, colour 9, wait 5) – per character of a non-null line 21FD:060D (a flip),
    /// the key click 21A7:0054(1, 16h) except for blanks (event <see cref="FieldEventKind.Sound"/>), 21FD:0245 and
    /// 21FD:0185(5) –, font 0, 21FD:0185(50); then the area (10h, 6, 120h, 2Ch) instead of the lines.
    /// </summary>
    // [ORIGINAL] 0609:0204 – frames and the key clicks; the drawing and the fonts are the scene's
    public static IEnumerable<FieldWait> StatusFrames(Dgroup d, IFieldOutput output) => StatusFrames(d, output, null);

    /// <summary>The same, charging the own instructions of the original to <paramref name="c"/> (#429).</summary>
    // [ORIGINAL] 0609:0204 instruction count in the first round: 4 to the round test, 76 to the call of 21FD:060D (with the
    // calls of 0A96:001B, 0A69:004D twice and 0A69:011B twice), 2 for the return; 21FD:060D 5 before its flip and 3 after it.
    // In the second round (rechenzeit-folge, A083): 4 to the round test, mov, push, call 21FD:05DB (3, its own 21), pop (1),
    // 16 with the call of 0A69:0288 (TypewriterCost; the key click 21A7:0054 with its point in the work),
    // add, xor, push, call 05DB (4), pop (1), xor, mov, push, push, call 21FD:0185 (5), pop, pop, call 0A96:001B (3), 8 + 1
    // with the call of 0609:1F04 (18), add, call 21FD:060D (2), jmp, pop bp, retf (3)
    public static IEnumerable<FieldWait> StatusFrames(Dgroup d, IFieldOutput output, LogicCost? c)
    {
        Emit(output, FieldEventKind.DrawStatus);
        if (d.U8(NoTime) == 0) c?.Charge(4 + 76 + 5);
        if (d.U8(NoTime) == 1)
        {
            c?.Charge(4 + 3 + Week.ReportCost.FontCost + 1 + 16 + TypewriterCost.Entry);
            for (short i = 0; i < 2; i++)
            {
                c?.Charge(TypewriterCost.Line);
                int at = At(SecondRoundLines + (i << 2));
                ushort offset = d.U16(at), segment = d.U16(At(at + 2));
                if (offset == 0 && segment == 0)
                {
                    c?.Charge(TypewriterCost.NullLine);
                    continue;
                }
                c?.Charge(TypewriterCost.LineStart(segment));
                var texts = output as IFieldTexts
                    ?? throw new InvalidOperationException("0609:0204 in the second round needs the texts (IFieldTexts).");
                byte[] text = texts.FarString(offset, segment);
                for (int k = 0; k < text.Length; k++)
                {
                    c?.Charge(TypewriterCost.BeforeFlip(segment));
                    foreach (var w in Flip(d)) yield return w;
                    c?.Charge(TypewriterCost.AfterFlip);
                    if (text[k] != (byte)' ')
                    {
                        c?.Charge(TypewriterCost.ClickBefore);
                        c?.ChargeSound(SoundCost.Effect(d));
                        Sound(output, 1, 0x16);
                        c?.Charge(TypewriterCost.ClickAfter);
                    }
                    c?.Charge(TypewriterCost.PauseCall + PauseCheckCost + TypewriterCost.DelayCall);
                    foreach (var w in Pause(d)) yield return w;
                    foreach (var w in Retraces(5, 0)) yield return w;
                    c?.Charge(TypewriterCost.AfterDelay);
                }
                c?.Charge(TypewriterCost.LineEnd(segment));
            }
            c?.Charge(TypewriterCost.Exit + 4 + Week.ReportCost.FontCost + 1 + 5);
            foreach (var w in Retraces(50, 0)) yield return w;
            c?.Charge(3 + 9 + Harvest.Harvest.BorderTileCost + 2 + 5);
        }
        foreach (var w in Flip(d)) yield return w;
        c?.Charge(3 + (d.U8(NoTime) == 0 ? 2 : 3));
    }

    /// <summary>DS:37E0 – far pointers to the two lines of the second round's notice (text table DS:37CC, entries 5 and 6).</summary>
    public const int SecondRoundLines = 0x37E0;

    /// <summary>21FD:0185(n) – n retraces, n a long (low, high); none when n ≤ 0 (signed compare of the high word).</summary>
    // [ORIGINAL] 21FD:0185
    public static IEnumerable<FieldWait> Retraces(short low, short high)
    {
        if (high < 0) yield break;
        long n = ((long)high << 16) | (ushort)low;
        for (long i = 0; i < n; i++) yield return FieldWait.Retrace;
    }

    /// <summary>21FD:0245 – with P held (DS:3D60): wait for its release, the next press and that release (busy loops).</summary>
    // [ORIGINAL] 21FD:0245
    public static IEnumerable<FieldWait> Pause(Dgroup d)
    {
        if (d.U8(PauseKey) == 0) yield break;
        while (d.U8(PauseKey) != 0) yield return FieldWait.Poll;
        while (d.U8(PauseKey) == 0) yield return FieldWait.Poll;
        while (d.U8(PauseKey) != 0) yield return FieldWait.Poll;
    }

    private static void Drain(IEnumerable<FieldWait> frames)
    {
        foreach (var _ in frames) { }
    }

    /// <summary>0609:1F2D: per player object layer +2 = 0Ah, restore records, save buffers and the nine cursor frames.</summary>
    // [ORIGINAL] 0609:1F2D
    public static void CursorObjects(Dgroup d, IFieldOutput output)
    {
        ForPlayers(d, p =>
        {
            d.Set(At(ObjectLayer + Obj(p)), (short)0x0A);
            Emit(output, FieldEventKind.ResetObjectRestore);
            short row = Int16Math.S(p * 10);
            Emit(output, FieldEventKind.ObjectBuffers, (short)p, 0x120, row, 0x120, Int16Math.S(row + 0x28));
            for (short f = 0; f < 9; f++)
                Emit(output, FieldEventKind.ObjectImage, (short)p, f, Int16Math.S((f << 4) + 0x30), Int16Math.S(row + 0xC6),
                    (short)(f << 4), row);
        });
    }

    /// <summary>0609:11E7: three colours of the base palette for weather 3 (764h/642h/420h) and 5 (666h/555h/333h).</summary>
    // [ORIGINAL] 0609:11E7
    public static void WeatherColours(Dgroup d, IFieldOutput output)
    {
        short[]? colours = d.U8(DgroupLayout.Weather) switch
        {
            3 => [0x764, 0x642, 0x420],
            5 => [0x666, 0x555, 0x333],
            _ => null,
        };
        if (colours is null) return;
        Emit(output, FieldEventKind.PaletteColour, 1, colours[0]);
        Emit(output, FieldEventKind.PaletteColour, 3, colours[1]);
        Emit(output, FieldEventKind.PaletteColour, 4, colours[2]);
    }

    /// <summary>
    /// 0609:0160: cursors of players still playing start on their HQ, without an HQ in the corner of the player
    /// (x = 0 for even players, columns − 1 for odd; y = 0 for players 0 and 1, rows − 1 for 2 and 3; 8-bit arithmetic).
    /// </summary>
    /// <summary>Instructions of 0609:0160 for the data segment before the call (computing time, #429).</summary>
    // [ORIGINAL] 0609:0160 instruction count: 4, per player 2 + 1 for the test, 5 to the mode test (done: 1), 5 to the HQ test,
    // no HQ 26, else 20, 1 for the increment; 2 for the last test and 2 for the return
    public static long StartPositionsCost(Dgroup d)
    {
        long n = 4 + 2 + 2;
        for (int p = 0; p < 4; p++)
            n += 2 + 1 + 5 + (d.U8(At(Mode + p)) == 6 ? 1 : 5 + (d.S8(At(DgroupLayout.HqX + p)) == -1 ? 26 : 20)) + 1;
        return n;
    }

    // [ORIGINAL] 0609:0160
    public static void StartPositions(Dgroup d)
    {
        ForPlayers(d, p =>
        {
            if (d.U8(At(Mode + p)) == 6) return;
            if (d.S8(At(DgroupLayout.HqX + p)) == -1)
            {
                byte x = p % 2 == 0 ? (byte)0 : unchecked((byte)(d.U8(FieldGrid.Columns) - 1));
                byte y = p > 1 ? unchecked((byte)(d.U8(FieldGrid.Rows) - 1)) : (byte)0;
                d.Set(At(FieldCursor.CursorX + p), x);
                d.Set(At(FieldCursor.CursorY + p), y);
            }
            else
            {
                d.Set(At(FieldCursor.CursorX + p), d.U8(At(DgroupLayout.HqX + p)));
                d.Set(At(FieldCursor.CursorY + p), d.U8(At(DgroupLayout.HqY + p)));
            }
        });
    }

    /// <summary>
    /// 0609:1BE5: background, frame, the field border 0609:13C5 with its random draws, then every field with the loop
    /// variables DS:2F00 (row, outer) and DS:2EB0 (column, inner), then the page is shown.
    /// </summary>
    public static void Board(Dgroup d, OriginalRandom random, IFieldOutput output) => Drain(BoardFrames(d, random, output));

    /// <summary>0609:1BE5 frame by frame: 0A96:0C3F flips the pages (21FD:051F) only in modes 2 and 63h.</summary>
    // [ORIGINAL] 0609:1BE5
    // [ORIGINAL] 0A96:0C3F – 21FD:051F when DS:090E = 2 or 63h, then the page copy (output)
    public static IEnumerable<FieldWait> BoardFrames(Dgroup d, OriginalRandom random, IFieldOutput output) =>
        BoardFrames(d, random, output, null);

    /// <summary>The same, charging the own instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:1BE5 instruction count: 29 with the calls of 1ED9 (22), 1256 (166 with 1F04 18) and 13C5, 2; per row 6 for
    // the test, 2, per field 6 for the test and 12 with 1C83, 6 for the last field test and 1; 6 for the last row test, 5 with
    // the call of 0A96:0C3F and the return
    public static IEnumerable<FieldWait> BoardFrames(Dgroup d, OriginalRandom random, IFieldOutput output, LogicCost? c)
    {
        c?.Charge(29 + 22 + 166 + 18 + 2 + 6 + 5);
        Emit(output, FieldEventKind.ClearList);
        Emit(output, FieldEventKind.DrawBackground);
        Emit(output, FieldEventKind.DrawFrame, 0, 0, 0x140, 0x36);
        Border(d.S16(MenuOrigin.X), d.S16(MenuOrigin.Y), Int16Math.S(d.S16(FieldGrid.Columns) << 5),
            Int16Math.S(d.S16(FieldGrid.Rows) * 0x16), random, output, c);
        Emit(output, FieldEventKind.RunList);
        for (d.Set(DgroupLayout.LoopY, (sbyte)0); d.S8(DgroupLayout.LoopY) <= Int16Math.S(d.S16(FieldGrid.Rows) - 1);
             d.Set(DgroupLayout.LoopY, unchecked((sbyte)(d.S8(DgroupLayout.LoopY) + 1))))
        {
            c?.Charge(6 + 2 + 6 + 1);
            for (d.Set(DgroupLayout.LoopX, (sbyte)0); d.S8(DgroupLayout.LoopX) <= Int16Math.S(d.S16(FieldGrid.Columns) - 1);
                 d.Set(DgroupLayout.LoopX, unchecked((sbyte)(d.S8(DgroupLayout.LoopX) + 1))))
            {
                Emit(output, FieldEventKind.ClearList);
                if (c is not null) c.Charge(6 + 12 + FieldPictureCost.Field(d, d.S8(DgroupLayout.LoopX), d.S8(DgroupLayout.LoopY)));
                Emit(output, FieldEventKind.DrawField, d.S8(DgroupLayout.LoopX), d.S8(DgroupLayout.LoopY));
                Emit(output, FieldEventKind.RunList);
            }
        }
        Emit(output, FieldEventKind.ShowPage);
        if (d.S16(CardMode) is 2 or 0x63)
            foreach (var w in Flip(d)) yield return w;
    }

    /// <summary>
    /// 0609:13C5(x, y, w, h), core part: per 20h-wide column of the border (i = 0 … w/20h − 1, signed) one random(1) for the
    /// upper and one for the lower edge. random(1) yields 0 or 1 and picks the piece of the edge, so the results go with the
    /// drawing request: <see cref="FieldEventKind.DrawBorder"/>(x, y, w, h, top 0, bottom 0, top 1, bottom 1, …).
    /// </summary>
    // [ORIGINAL] 0609:13C5 – core part (random draws); the drawing part is the scene's
    public static void Border(short x, short y, short w, short h, OriginalRandom random, IFieldOutput output) =>
        Border(x, y, w, h, random, output, null);

    /// <summary>The same, charging the own instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:13C5 instruction count: 74 to the loop, per column 7 + 1 for the test and 51 with two calls of
    // 21FD:01BA(1); 7 for the last test, 39 for the side pieces and the return
    public static void Border(short x, short y, short w, short h, OriginalRandom random, IFieldOutput output, LogicCost? c)
    {
        var args = new List<short> { x, y, w, h };
        c?.Charge(74 + 7 + 39);
        for (short i = 0; Int16Math.S(Int16Math.Div(w, 0x20) - 1) >= i; i++)
        {
            if (c is not null) c.Charge(7 + 1 + 51 + OriginalRandom.Cost(random.Seed, 1));
            args.Add(random.Next(1));
            if (c is not null) c.Charge(OriginalRandom.Cost(random.Seed, 1));
            args.Add(random.Next(1));
        }
        output.Emit(new FieldEvent(FieldEventKind.DrawBorder, [.. args]));
    }

    /// <summary>0609:1EA3: emblem and panel of every player still playing, then shown on both pages.</summary>
    public static void Panels(Dgroup d, IFieldOutput output) => Drain(PanelsFrames(d, output));

    /// <summary>0609:1EA3 frame by frame: 21FD:060D executes the list, flips the pages (<see cref="Flip"/>) and executes it again.</summary>
    // [ORIGINAL] 0609:1EA3
    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    public static IEnumerable<FieldWait> PanelsFrames(Dgroup d, IFieldOutput output) => PanelsFrames(d, output, null);

    /// <summary>The same, charging the own instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:1EA3 instruction count: 5, per player 2 + 5, playing 4 with the calls of 1AC0 and 1A03, 1; 2, 3 with
    // the call of 21FD:060D and the return; 21FD:060D 5 before its flip and 3 after it
    public static IEnumerable<FieldWait> PanelsFrames(Dgroup d, IFieldOutput output, LogicCost? c)
    {
        c?.Charge(5 + 2 + 1 + 5);
        Emit(output, FieldEventKind.ClearList);
        ForPlayers(d, p =>
        {
            c?.Charge(2 + 5 + 1);
            if (d.U8(At(Mode + p)) == 6) return;
            if (c is not null) c.Charge(4 + PlayerPictureCost(d));
            Emit(output, FieldEventKind.DrawPlayer);
            if (c is not null) c.Charge(PanelCost(d));
            Emit(output, FieldEventKind.DrawPanel);
        });
        Emit(output, FieldEventKind.ListOnBothPages);
        foreach (var w in Flip(d)) yield return w;
        c?.Charge(3 + 2);
    }

    /// <summary>Own instructions of 0609:1AC0 (the player's picture and time bar; list entries are the output's).</summary>
    // [ORIGINAL] 0609:1AC0 instruction count: 5 to the time limit test, with it 6, else 1; 71 with three list calls and the return
    public static long PlayerPictureCost(Dgroup d) => 5 + (d.U8(FieldCursor.TimeLimit) == 1 ? 6 : 1) + 71;

    /// <summary>
    /// 0609:032A: counts the players still playing (DS:3CE6), clears the move delay of all and, for those playing, the move
    /// timer and places the cursor object on the cursor field (x·20h + origin + 8, y·16h + origin + 0Ch); in the second
    /// round (DS:1582 = 1) the cursor object is shown at once (0609:1FCC).
    /// </summary>
    /// <summary>Instructions of 0609:032A for the data segment before the call (computing time, #429).</summary>
    // [ORIGINAL] 0609:032A instruction count: 5, per player 2 + 1 for the test, 12 to the mode test, done 1, else 44 (second
    // round 1 + 0609:1FCC more), 1 for the increment; 2 for the last test and 2 for the return
    public static long PlaceCursorsCost(Dgroup d)
    {
        long n = 5 + 2 + 2;
        for (int p = 0; p < 4; p++)
            n += 2 + 1 + 12 + (d.U8(At(Mode + p)) == 6 ? 1 : 44 + (d.U8(NoTime) == 1 ? 1 + Traders.Core.Week.WaitLoop.ShowCursorCost : 0)) + 1;
        return n;
    }

    // [ORIGINAL] 0609:032A
    public static void PlaceCursors(Dgroup d, IFieldOutput output)
    {
        d.Set(Players, (byte)0);
        ForPlayers(d, p =>
        {
            d.Set(At(FieldCursor.MoveDelay + 4 * p), 0);
            if (d.U8(At(Mode + p)) == 6) return;
            d.Set(At(FieldCursor.MoveTimer + 2 * p), (short)0);
            short x = Int16Math.S((d.S8(At(FieldCursor.CursorX + p)) << 5) + d.S16(MenuOrigin.X) + 8);
            d.Set(At(ObjectX + Obj(p)), x);
            short y = Int16Math.S(Int16Math.S(d.S8(At(FieldCursor.CursorY + p)) * 0x16) + d.S16(MenuOrigin.Y) + 0x0C);
            d.Set(At(ObjectY + Obj(p)), y);
            d.Set(Players, unchecked((byte)(d.U8(Players) + 1)));
            if (d.U8(NoTime) == 1) ShowCursor(d, output);
        });
    }

    /// <summary>0609:1FCC: 21AF:0412(player, 0) – core part: frame 0 and active; the restore records are the output's.</summary>
    // [ORIGINAL] 0609:1FCC
    // [ORIGINAL] 21AF:0412 – core part only (object records +0, +18h)
    public static void ShowCursor(Dgroup d, IFieldOutput output) => ShowCursor(d, output, P(d));

    /// <summary>0609:1FCC for player <paramref name="p"/> (the wait loop 21FD:0004 calls it with DS:37AA = p).</summary>
    public static void ShowCursor(Dgroup d, IFieldOutput output, int p)
    {
        Emit(output, FieldEventKind.ShowObject, (short)p, 0);
        d.Set(At(ObjectFrame + Obj(p)), (short)0);
        d.Set(At(Objects + Obj(p)), (byte)1);
    }

    /// <summary>One pass of the field loop 0609:03E0 with its frames drained (see <see cref="PassFrames"/>).</summary>
    public static void Pass(Dgroup d, OriginalRandom random, IPlantingHost host) => Drain(PassFrames(d, random, host));

    /// <summary>
    /// One pass of the field loop 0609:03E0 (the loop runs while DS:3CE6 ≠ 0), frame by frame: flip (<see cref="Flip"/>),
    /// restore, list, the delay of 5 − DS:2E8E retraces, controls, pause, then every player still playing moves (0609:1FE0) or
    /// takes a cursor step (0609:047B) and its action (0609:064D); list and objects.
    /// </summary>
    // [ORIGINAL] 0609:03E0
    // [ORIGINAL] 0609:03E0 instruction count of a pass: 1 for the call of the flip; 11 from the flip to the call of the delay
    // 21FD:0185; 2 + 1 + 1 for the calls of 0E9E:037A and 21FD:0245 with 6 for its body (not paused), 2 to the player loop;
    // per player 5 to the mode test, mode 6 then 2, else 6 + 3 with the call of 1FE0 or of 047B and 064D; 2 per loop test
    // (five); 4 for the list and the objects, 2 for the test of DS:3CE6 and 1 for the jump back
    public static IEnumerable<FieldWait> PassFrames(Dgroup d, OriginalRandom random, IPlantingHost host)
    {
        var c = host.Cost;
        c?.Charge(1);
        Emit(host, FieldEventKind.FlipPages);
        foreach (var w in Flip(d)) yield return w;
        c?.Charge(11);
        Emit(host, FieldEventKind.RestoreObjects);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.ClearList);
        short low = Int16Math.S(5 - d.S16(DgroupLayout.ComputerIq)), high = (short)(low < 0 ? -1 : 0); // 16-bit sub, cwd
        Emit(host, FieldEventKind.Delay, low, high);
        foreach (var w in Retraces(low, high)) yield return w;
        c?.Charge(2 + 1);
        host.ReadControls(d);
        c?.Charge(1 + PauseCheckCost + 2);
        foreach (var w in host.PauseCheck(d)) yield return w;
        c?.Charge(2 * 5);
        ForPlayers(d, p =>
        {
            c?.Charge(5);
            if (d.U8(At(Mode + p)) == 6)
            {
                c?.Charge(2);
                return;
            }
            if (host.NoPlaceForHq(d))
            {
                FieldCursor.OutOfTime(d, host);
                return;
            }
            c?.Charge(6 + 3);
            if (d.S16(At(FieldCursor.MoveTimer + 2 * p)) != 0) Move(d, host, c);
            else
            {
                FieldCursor.Step(d, random, host, c);
                Action(d, host, c);
            }
        });
        c?.Charge(4 + 2 + 1);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.DrawObjects);
    }

    /// <summary>[ORIGINAL] 21FD:0245 instruction count without a pause (P not held), its return included.</summary>
    public const long PauseCheckCost = 6;

    /// <summary>True while the field loop 0609:03E0 runs another pass (DS:3CE6 ≠ 0).</summary>
    public static bool Running(Dgroup d) => d.U8(Players) != 0;

    /// <summary>
    /// 0609:1FE0: one frame of a running move – the timer counts down; while it runs the object moves 2 pixels in the
    /// direction DS:4BCA with the two frames of that direction alternating, the start frame DS:4BD2 counts down and redraws
    /// the panel when it reaches 0; at the end the frame is 0. Each frame plays sound (2, 0Fh).
    /// </summary>
    // [ORIGINAL] 0609:1FE0
    public static void Move(Dgroup d, IFieldOutput output) => Move(d, output, null);

    /// <summary>The same, charging its computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:1FE0 instruction count: 25 to the test of the timer; at 0: 2; else 9 to the direction's case, there 2 for
    // the frame test, 2 (first frame) or 1 (second), 1, 16 (right, down) or 15 (left, up) and 1 for the jump, 6 for the start
    // frame test, 15 more when it counts down and 2 for the call of 1A03 when it reaches 0 (its body not counted: the panel's
    // drawing); 6 to store the frame, 4 + 1 for the sound call (with 21A7:0054), 2 + 4 for the return
    public static void Move(Dgroup d, IFieldOutput output, LogicCost? cost)
    {
        cost?.Charge(MoveCost(d));
        MoveCore(d, output, cost);
    }

    /// <summary>Instructions of 0609:1FE0 before its sound call for the data segment before the move.</summary>
    private static long MoveCost(Dgroup d)
    {
        int p = P(d);
        long n = 25 + 6 + 4 + 1 + 2 + 4;
        if (d.S16(At(FieldCursor.MoveTimer + 2 * p)) - 1 == 0) return n + 2;
        n += 9;
        short frame = d.S16(At(ObjectFrame + Obj(p)));
        ushort direction = d.U16(At(FieldCursor.Direction + 2 * p));
        if (direction > 3) return n;
        short first = direction switch { 0 => 7, 1 => 5, 2 => 3, _ => 1 };
        n += 2 + (frame == first ? 2 : 1) + 1 + (direction is 0 or 3 ? 16 : 15) + 1 + 6;
        short start = d.S16(At(FieldCursor.MoveFrame + 2 * p));
        if (start > 0) n += 15 + (start - 1 == 0 ? 2 : 0);
        return n;
    }

    /// <summary>
    /// Own instructions of 0609:1A03 with 1A61 (the panel; the list entries 0A96:0030 and 0311 are charged by the output),
    /// return included (computing time, #429).
    /// </summary>
    // [ORIGINAL] 0609:1A03 instruction count: 40 to the call of 0A96:0030, 5 with the call of 1A61 and the return; 1A61: 7 to
    // the purchase test, with the marker 15 to the call of 0A96:0311 and 1, 2 for the return
    public static long PanelCost(Dgroup d) => 45 + 7 + (d.U8(At(Purchase + P(d))) == 1 ? 15 + 1 : 0) + 2;

    private static void MoveCore(Dgroup d, IFieldOutput output, LogicCost? cost)
    {
        int p = P(d);
        int obj = Obj(p);
        short frame = d.S16(At(ObjectFrame + obj));
        int timer = At(FieldCursor.MoveTimer + 2 * p);
        d.Set(timer, Int16Math.S(d.S16(timer) - 1));
        short next;
        if (d.S16(timer) == 0) next = 0;
        else
        {
            switch (d.U16(At(FieldCursor.Direction + 2 * p)))
            {
                case 0: next = Step(d, ObjectX + obj, frame, 7, +2); break;
                case 1: next = Step(d, ObjectX + obj, frame, 5, -2); break;
                case 2: next = Step(d, ObjectY + obj, frame, 3, -2); break;
                case 3: next = Step(d, ObjectY + obj, frame, 1, +2); break;
                default:
                    // [APPROX] direction > 3 is never written (0609:047B sets 0..3); the original then stores SI as it came
                    // from the caller, which the port cannot know.
                    throw new InvalidOperationException($"0609:1FE0: direction {d.U16(At(FieldCursor.Direction + 2 * p))}");
            }
            int start = At(FieldCursor.MoveFrame + 2 * p);
            if (d.S16(start) > 0)
            {
                d.Set(start, Int16Math.S(d.S16(start) - 1));
                if (d.S16(start) == 0)
                {
                    cost?.Charge(PanelCost(d));
                    Emit(output, FieldEventKind.DrawPanel);
                }
            }
        }
        d.Set(At(ObjectFrame + Obj(P(d))), next);
        cost?.ChargeSound(SoundCost.Effect(d));
        Sound(output, 2, 0x0F);
    }

    private static short Step(Dgroup d, int coordinate, short frame, short first, int delta)
    {
        int at = At(coordinate);
        d.Set(at, Int16Math.S(d.S16(at) + delta));
        return frame == first ? (short)(first + 1) : first;
    }

    /// <summary>0609:064D: with action 0Ah (fire) the handler of the mode: 2 → 069F, 3 → 07D6, 4 → 096A, 5 → 0AEF.</summary>
    // [ORIGINAL] 0609:064D
    public static void Action(Dgroup d, IPlantingHost host) => Action(d, host, null);

    /// <summary>The same, charging its own computing time to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0609:064D instruction count: 7 to the action test, without fire 2 for the return; with fire 10 to the mode
    // test, a mode outside 2..5 then 2, else 2 + 1 for the call of the handler, 1 for the jump and 2 for the return.
    public static void Action(Dgroup d, IPlantingHost host, LogicCost? cost)
    {
        int p = P(d);
        if (d.S8(At(FieldCursor.Action + p)) != 0x0A)
        {
            cost?.Charge(7 + 2);
            return;
        }
        cost?.Charge(7 + 10 + ((byte)(d.U8(At(Mode + p)) - 2) > 3 ? 2 : 2 + 1 + 1 + 2));
        switch (d.U8(At(Mode + p)))
        {
            case 2: BuildHq(d, host, cost); break;
            case 3: FieldAction(d, host, cost); break;
            case 4: Plant(d, host, cost); break;
            case 5: TakeFreeField(d, host, cost); break;
        }
    }

    /// <summary>
    /// 0609:069F: HQ on the cursor field if 0609:074D allows it (DS:2EB0/2F00 = cursor): field kind 4, HQ position, field
    /// redrawn, sound (0, 7), mode 3; a computer is told (135D:0AB3).
    /// </summary>
    // [ORIGINAL] 0609:069F
    public static void BuildHq(Dgroup d, IPlantingHost host) => BuildHq(d, host, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:069F instruction count: 15 with the call of 074D, not allowed 1 + 2; else 58 with the calls of 10D2, 1C83
    // and 21A7:0054, for a computer 1 + 135D:0AB3, 2 for the return
    public static void BuildHq(Dgroup d, IPlantingHost host, LogicCost? c)
    {
        int p = P(d);
        d.Set(DgroupLayout.LoopX, d.U8(At(FieldCursor.CursorX + p)));
        d.Set(DgroupLayout.LoopY, d.U8(At(FieldCursor.CursorY + p)));
        if (c is not null) c.Charge(15 + PlantingAiHelpers.CanPlantCost(d) + 2);
        if (!host.CanPlaceHq(d))
        {
            c?.Charge(1);
            return;
        }
        p = P(d);
        c?.Charge(58 + FieldGrid.SetCost(d, d.S8(DgroupLayout.LoopX), d.S8(DgroupLayout.LoopY), (short)p, 4));
        FieldGrid.Set(d, d.S8(DgroupLayout.LoopX), d.S8(DgroupLayout.LoopY), (short)p, 4);
        p = P(d);
        d.Set(At(DgroupLayout.HqX + p), d.U8(At(FieldCursor.CursorX + p)));
        d.Set(At(DgroupLayout.HqY + p), d.U8(At(FieldCursor.CursorY + p)));
        short x = d.S8(DgroupLayout.LoopX), y = d.S8(DgroupLayout.LoopY);
        int ground = At(DgroupLayout.FieldQuality + Cell(x, y));
        if (d.S8(ground) == 3)
        {
            if (c is not null) c.Charge(FieldPictureCost.Field(d, x, y));
            Emit(host, FieldEventKind.DrawField, x, y);
        }
        else // only without an allowed place (HqAnywhere); the ground's picture follows its neighbours
        {
            d.Set(ground, (sbyte)3);
            if (c is not null) c.Charge(FieldPictureCost.FieldAndNeighbours(d, x, y));
            Emit(host, FieldEventKind.DrawFieldAndNeighbours, x, y);
        }
        if (c is not null) c.ChargeSound(SoundCost.Effect(d));
        Sound(host, 0, 7);
        p = P(d);
        d.Set(At(Mode + p), (byte)3);
        if (d.U8(At(DgroupLayout.IsComputer + p)) == 1)
        {
            if (c is not null) c.Charge(1 + PlantingAi.ChooseWantKindCost(d));
            host.ComputerPlacedHq(d);
        }
    }

    /// <summary>
    /// 0609:07D6 on the cursor field: own field – on the HQ the player ends (0EDD), sound (0, 8), rank, and cash grows by
    /// cash / 50 (LDIV); elsewhere mode 4 with no kind chosen (a sale mark on this field is taken back), sound (0, 9),
    /// selection drawn. Foreign field – a free field next to an own one is taken with its kind if the purchase flag is set:
    /// sound (0, 0Ah), field and neighbours drawn, flag cleared, marker drawn, a computer is told (135D:0935).
    /// </summary>
    // [ORIGINAL] 0609:07D6
    public static void FieldAction(Dgroup d, IPlantingHost host) => FieldAction(d, host, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:07D6 instruction count: 23 to the owner test (foreign: 1 more); own: 7 to each HQ coordinate test, on
    // the HQ 41 with 0EDD, 21A7:0054, 1854 and LDIV 0000:4F89, 1; else 15 to the sale mark test, 7 for its row, 9 with 1C83 for
    // a mark taken back, 9 with 21A7:0054 and 0C73; foreign: 7 with 100F (none: done), 6 for the owner test, 5 for the purchase
    // test, 36 with 10D2, 21A7:0054, 1CB1 and 1A97, for a computer 1 + 135D:0935; 4 for the return
    public static void FieldAction(Dgroup d, IPlantingHost host, LogicCost? c)
    {
        int p = P(d);
        short x = d.S8(At(FieldCursor.CursorX + p)), y = d.S8(At(FieldCursor.CursorY + p));
        int cell = Cell(x, y);
        c?.Charge(23 + 4);
        if (d.U8(At(FieldGrid.Owner + cell)) == d.U8(FieldGrid.CurrentPlayer))
        {
            c?.Charge(7);
            bool hq = d.S8(At(DgroupLayout.HqX + p)) == x;
            if (hq)
            {
                c?.Charge(7);
                hq = d.S8(At(DgroupLayout.HqY + p)) == y;
            }
            if (hq)
            {
                if (c is not null) c.Charge(41 + 1 + FieldPictureCost.OutOfTime(d));
                FieldCursor.OutOfTime(d, host);
                if (c is not null) c.ChargeSound(SoundCost.Effect(d));
                Sound(host, 0, 8);
                p = P(d);
                if (c is not null) c.Charge(FieldPictureCost.Rank(d));
                Emit(host, FieldEventKind.DrawRank, Int16Math.S((p << 6) + 0x20), 6);
                int cash = At(DgroupLayout.Cash + 4 * P(d));
                if (c is not null) c.Charge(LongMath.DivCost(d.S32(cash), 50));
                d.Set(cash, d.S32(cash) + LongMath.Div(d.S32(cash), 50));
                return;
            }
            c?.Charge(15 + 9);
            d.Set(At(Mode + p), (byte)4);
            d.Set(At(FieldCursor.Selection + P(d)), (sbyte)-1);
            p = P(d);
            bool mark = d.S8(At(SoldX + p)) == x;
            if (mark)
            {
                c?.Charge(7);
                mark = d.S8(At(SoldY + p)) == y;
            }
            if (mark)
            {
                c?.Charge(9);
                d.Set(At(SoldX + p), (sbyte)-1);
                if (c is not null) c.Charge(FieldPictureCost.Field(d, x, y));
                Emit(host, FieldEventKind.DrawField, x, y);
            }
            if (c is not null) c.ChargeSound(SoundCost.Effect(d));
            Sound(host, 0, 9);
            if (c is not null) c.Charge(FieldCursor.SelectionCost(d));
            Emit(host, FieldEventKind.DrawSelection);
            return;
        }
        if (c is not null) c.Charge(1 + 7 + PlantingAiHelpers.HasOwnNeighbourCost(d, x, y));
        if (!host.HasOwnNeighbour(d, x, y)) return;
        c?.Charge(6);
        if (d.S8(At(FieldGrid.Owner + cell)) != -1) return;
        c?.Charge(5);
        if (d.U8(At(Purchase + P(d))) != 1) return;
        if (c is not null) c.Charge(36 + FieldGrid.SetCost(d, x, y, d.S8(FieldGrid.CurrentPlayer), d.S8(At(FieldGrid.Kind + cell))));
        FieldGrid.Set(d, x, y, d.S8(FieldGrid.CurrentPlayer), d.S8(At(FieldGrid.Kind + cell)));
        if (c is not null) c.ChargeSound(SoundCost.Effect(d));
        Sound(host, 0, 0x0A);
        if (c is not null) c.Charge(FieldPictureCost.FieldAndNeighbours(d, x, y));
        Emit(host, FieldEventKind.DrawFieldAndNeighbours, x, y);
        d.Set(At(Purchase + P(d)), (byte)0);
        c?.Charge(FieldPictureCost.PurchaseUsed);
        Emit(host, FieldEventKind.DrawPurchaseUsed);
        if (d.U8(At(DgroupLayout.IsComputer + P(d))) == 1)
        {
            if (c is not null) c.Charge(1 + PlantingAi.CommitCandidateCost(d));
            host.ComputerBoughtField(d);
        }
    }

    /// <summary>
    /// 0609:096A with the chosen kind DS:2E94: none (−1) – sound (0, 0Bh); 4 – the cursor field is marked for sale (the old
    /// mark and the new field are redrawn); 3 (rocket base) – costs one rocket, not on terrain 3; 0–2 – costs DS:48A2 units
    /// of ware (kind + 1) mod 3, nothing without enough stock. A planted field gets the kind, is drawn, sound (0, 0Ch). Except
    /// when the cost cannot be paid: panel drawn and mode 3.
    /// </summary>
    // [ORIGINAL] 0609:096A
    public static void Plant(Dgroup d, IPlantingHost host) => Plant(d, host, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:096A instruction count: 22 to the test for no kind, then 8 with 21A7:0054; 5 to the test for kind 4, 29
    // with 1C83, an old mark 6 with 1C83 (none: 1); 5 to the test for kind 3: 7 (no rocket: done), 6 + 8 (terrain 3: done),
    // 7 + 6; else 9 (ware 3: 1 more), 15 (not enough: done), 14 + 13; 25 with 10D2, 1C83 and 21A7:0054; 5 with 1A03; 5 for
    // the return
    public static void Plant(Dgroup d, IPlantingHost host, LogicCost? c)
    {
        int p = P(d);
        short x = d.S8(At(FieldCursor.CursorX + p)), y = d.S8(At(FieldCursor.CursorY + p));
        short kind = d.S8(At(FieldCursor.Selection + p));
        c?.Charge(22 + 5);
        if (kind == -1)
        {
            if (c is not null) c.ChargeSound(8 + SoundCost.Effect(d));
            Sound(host, 0, 0x0B);
        }
        else if (kind == 4)
        {
            short oldX = d.S8(At(SoldX + p)), oldY = d.S8(At(SoldY + p));
            d.Set(At(SoldX + p), unchecked((byte)x));
            d.Set(At(SoldY + P(d)), unchecked((byte)y));
            if (c is not null) c.Charge(5 + 29 + FieldPictureCost.Field(d, x, y));
            Emit(host, FieldEventKind.DrawField, x, y);
            if (oldX != -1)
            {
                if (c is not null) c.Charge(6 + FieldPictureCost.Field(d, oldX, oldY));
                Emit(host, FieldEventKind.DrawField, oldX, oldY);
            }
            else c?.Charge(1);
        }
        else
        {
            c?.Charge(5 + 5);
            if (kind == 3)
            {
                int rockets = At(DgroupLayout.Rockets + 2 * p);
                if (d.S16(rockets) == 0)
                {
                    c?.Charge(7);
                    return;
                }
                if (d.U8(At(FieldCursor.Terrain + Cell(x, y))) == 3)
                {
                    c?.Charge(6 + 8);
                    return;
                }
                c?.Charge(6 + 7 + 6);
                d.Set(rockets, Int16Math.S(d.S16(rockets) - 1));
            }
            else
            {
                int ware = Int16Math.S(kind + 1);
                c?.Charge(9 + (ware == 3 ? 1 : 0));
                if (ware == 3) ware = 0;
                int stock = At(Int16Math.S((p << 3) + (ware << 1)) + DgroupLayout.Stock);
                short cost = d.S8(PlantCost);
                if (d.S16(stock) < cost)
                {
                    c?.Charge(15);
                    return;
                }
                c?.Charge(14 + 13);
                d.Set(stock, Int16Math.S(d.S16(stock) - cost));
            }
            p = P(d);
            c?.Charge(25 + FieldGrid.SetCost(d, x, y, (short)p, d.S8(At(FieldCursor.Selection + p))));
            FieldGrid.Set(d, x, y, (short)p, d.S8(At(FieldCursor.Selection + p)));
            if (c is not null) c.Charge(FieldPictureCost.Field(d, x, y));
            Emit(host, FieldEventKind.DrawField, x, y);
            if (c is not null) c.ChargeSound(SoundCost.Effect(d));
            Sound(host, 0, 0x0C);
        }
        if (c is not null) c.Charge(5 + PanelCost(d));
        Emit(host, FieldEventKind.DrawPanel);
        d.Set(At(Mode + P(d)), (byte)3);
    }

    /// <summary>
    /// 0609:0AEF (second round 0609:0080): on the own HQ the player ends; a free field is taken with its kind (sound (0, 0Dh),
    /// field and neighbours drawn, purchase flag cleared) and the player ends; on any other field nothing happens.
    /// </summary>
    // [ORIGINAL] 0609:0AEF
    public static void TakeFreeField(Dgroup d, IFieldOutput output) => TakeFreeField(d, output, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="c"/> (computing time, #429).</summary>
    // [ORIGINAL] 0609:0AEF instruction count: 23 to the HQ column test, 7 for its row, on the HQ 2 with 0EDD; else 7 for the
    // owner test (owned: done), 6 + 31 with 21A7:0054, 10D2, 1CB1 and 0EDD; 4 for the return
    public static void TakeFreeField(Dgroup d, IFieldOutput output, LogicCost? c)
    {
        int p = P(d);
        short x = d.S8(At(FieldCursor.CursorX + p)), y = d.S8(At(FieldCursor.CursorY + p));
        c?.Charge(23 + 4);
        bool hq = d.S8(At(DgroupLayout.HqX + p)) == x;
        if (hq)
        {
            c?.Charge(7);
            hq = d.S8(At(DgroupLayout.HqY + p)) == y;
        }
        if (hq)
        {
            if (c is not null) c.Charge(2 + FieldPictureCost.OutOfTime(d));
            FieldCursor.OutOfTime(d, output);
            return;
        }
        int cell = Cell(x, y);
        if (d.S8(At(FieldGrid.Owner + cell)) != -1)
        {
            c?.Charge(7);
            return;
        }
        if (c is not null) c.ChargeSound(6 + 5 + SoundCost.Effect(d));
        Sound(output, 0, 0x0D);
        if (c is not null) c.Charge(31 - 5 + FieldGrid.SetCost(d, x, y, d.S8(FieldGrid.CurrentPlayer), d.S8(At(FieldGrid.Kind + cell))));
        FieldGrid.Set(d, x, y, d.S8(FieldGrid.CurrentPlayer), d.S8(At(FieldGrid.Kind + cell)));
        if (c is not null) c.Charge(FieldPictureCost.FieldAndNeighbours(d, x, y));
        Emit(output, FieldEventKind.DrawFieldAndNeighbours, x, y);
        d.Set(At(Purchase + P(d)), (byte)0);
        if (c is not null) c.Charge(FieldPictureCost.OutOfTime(d));
        FieldCursor.OutOfTime(d, output);
    }

    /// <summary>0609:0FA9: every field marked for sale becomes free and empty (−1, −2) and pays the land price DS:3746.</summary>
    // [ORIGINAL] 0609:0FA9
    // [ORIGINAL] 0609:0FA9 instruction count: 4 to the loop, 2 per player test, per player 5 and 1 (inc), 1 for no sale, else 18
    // with the call of 10D2 and 11 for the price; 2 for the return
    public static void Settle(Dgroup d, LogicCost? c = null)
    {
        c?.Charge(4 + 5 * 2 + 2);
        ForPlayers(d, p =>
        {
            c?.Charge(5 + 1);
            if (d.S8(At(SoldX + p)) == -1)
            {
                c?.Charge(1);
                return;
            }
            c?.Charge(18 + FieldGrid.SetCost(d, d.S8(At(SoldX + p)), d.S8(At(SoldY + p)), -1, -2) + 11);
            FieldGrid.Set(d, d.S8(At(SoldX + p)), d.S8(At(SoldY + p)), -1, -2);
            int cash = At(DgroupLayout.Cash + 4 * P(d));
            d.Set(cash, d.S32(cash) + d.S16(DgroupLayout.LandPrice));
        });
    }
}

/// <summary>Field origin DS:451E/4528 (set by the new game 192D:0058).</summary>
internal static class MenuOrigin
{
    public const int X = 0x451E, Y = 0x4528;
}
