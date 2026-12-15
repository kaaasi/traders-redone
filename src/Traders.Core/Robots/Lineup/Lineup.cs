using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.Robots.Field;
using Traders.Core.State;
using static Traders.Core.Robots.Lineup.LineupLayout;
using K = Traders.Core.Robots.Lineup.LineupEventKind;
using L = Traders.Core.State.DgroupLayout;
using A = Traders.Core.Ai.RobotLineupLayout;

namespace Traders.Core.Robots.Lineup;

/// <summary>
/// The lineup of the robot phase, segment 0535 without the battle's end 0535:06CE (R10 lane aufstellung, part 2; finding
/// docs/routines/0535_000A_aufstellung.md), with the panel helpers 0EDE:1EA8 and 0EDE:1F3F. Called from 1C68:000B after
/// 12C8:000B: the strength panels 0535:078A, the panel values 0535:08ED and the lineup 0535:000A. Every player first picks an
/// option in a small menu (mode 0Dh: markers, parts, blocks, done) and then places it with a pointer in the own quadrant of
/// the battle field (mode 0Eh); computers are steered by <see cref="RobotLineupAi"/> through the same control bits. Works on
/// the data segment like the original (player loops use DS:37AA); drawing and sound are emitted as <see cref="LineupEvent"/>s
/// and <see cref="FieldEvent"/>s in the original's order, every yielded <see cref="FieldWait"/> is one frame.
/// </summary>
public static class Lineup
{
    private static short P(Dgroup d) => d.S8(L.ActivePlayer);

    /// <summary>Address <c>table + index</c> with 16-bit wrap.</summary>
    private static int At(int table, int index) => Int16Math.U(table + index);

    private static int Byte4(int table, short p) => At(table, p);

    private static int Word4(int table, short p) => At(table, Int16Math.S(p << 1));

    private static int Dword4(int table, short p) => At(table, Int16Math.S(p << 2));

    private static int Object(short p) => Int16Math.S(p * Planting.ObjectSize);

    private static void Emit(ILineupOutput o, K k, params short[] args) => o.Emit(new LineupEvent(k, args));

    private static void Emit(ILineupOutput o, FieldEventKind k, params short[] args) => o.Emit(new FieldEvent(k, args));

    private static void ForPlayers(Dgroup d, Action<short> body)
    {
        for (d.Set(L.ActivePlayer, (sbyte)0); d.S8(L.ActivePlayer) < 4;
             d.Set(L.ActivePlayer, unchecked((sbyte)(d.S8(L.ActivePlayer) + 1))))
            body(P(d));
    }

    private static IEnumerable<FieldWait> ForPlayers(Dgroup d, Func<short, IEnumerable<FieldWait>> body)
    {
        for (d.Set(L.ActivePlayer, (sbyte)0); d.S8(L.ActivePlayer) < 4;
             d.Set(L.ActivePlayer, unchecked((sbyte)(d.S8(L.ActivePlayer) + 1))))
            foreach (var w in body(P(d))) yield return w;
    }

    private static short PanelX(Dgroup d, short p) => d.S16(Word4(LineupLayout.PanelX, p));

    private static short PanelY(Dgroup d, short p) => d.S16(Word4(LineupLayout.PanelY, p));

    private static short Add(short a, int b) => Int16Math.S(a + b);

    /// <summary>21FD:060D – list executed, page flip 21FD:051F (its frames), list executed.</summary>
    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    // [ORIGINAL] 21FD:060D instruction count of its own (the list and the flip are the output's): 5 before the flip, 3 after it
    private static IEnumerable<FieldWait> BothPages(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(5);
        Emit(o, FieldEventKind.ListOnBothPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        o.Cost?.Charge(3);
    }

    // ---------------------------------------------------------------- strength panels and values (before the lineup)

    /// <summary>0535:078A – empty list, the panel of every player (07CA at DS:0868/0870[p]), 21FD:060D.</summary>
    // [ORIGINAL] 0535:078A
    // [ORIGINAL] 0535:078A instruction count: 5 to the loop, 2 per player test, per player 14 with the call of 07CA (134), 1 with
    // the call of 21FD:060D (its own 5 and 3 in BothPages), 2 for the return
    public static IEnumerable<FieldWait> StrengthPanels(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(5 + 4 * (2 + 14 + PanelCost) + 2 + 1);
        Emit(o, FieldEventKind.ClearList);
        ForPlayers(d, p => Panel(d, o, PanelX(d, p), PanelY(d, p)));
        foreach (var w in BothPages(d, o)) yield return w;
        o.Cost?.Charge(2);
    }

    /// <summary>Instructions of 0535:07CA from its entry to its return (#429).</summary>
    // [ORIGINAL] 0535:07CA instruction count: 6 to the first rectangle; 12, 18, 18, 14, 14, 14, 14 and 20 with the calls of
    // 0A96:04D7, 0481, 0030 and 01AA; 4 for the return
    public const long PanelCost = 6 + 12 + 18 + 18 + 14 + 14 + 14 + 14 + 20 + 4;

    /// <summary>
    /// 0535:07CA(x, y) – panel of the player DS:37AA: rectangles (x + 4, y, 34h, 4Ch, 0Bh), (x + 5, y + 1, 32h, 5Bh, colour),
    /// (x + 7, y + 5Ch, 2Eh, 3, colour), (x + 6, y + 4, 2Eh, 46h, 0Bh), the option frame (x + 7, y + 3, 2Eh, 46h, 1), the bar
    /// (x + 1, y + 4, 3, 48h, 0Ch), the robot picture 0A96:0030(48h, 20h, 38h, 18h, x, y + 4Ch) and its outline in the panel
    /// colour 0A96:01AA(F0h, 4Bh, 38h, 13h, x, y + 4Ch); colour = DS:0864[p].
    /// </summary>
    // [ORIGINAL] 0535:07CA
    public static void Panel(Dgroup d, ILineupOutput o, short x, short y)
    {
        short colour = d.U8(Byte4(PanelColour, P(d)));
        Emit(o, K.FillRect, Add(x, 4), y, 0x34, 0x4C, 0x0B);
        Emit(o, K.FillRect, Add(x, 5), Add(y, 1), 0x32, 0x5B, colour);
        Emit(o, K.FillRect, Add(x, 7), Add(y, 0x5C), 0x2E, 3, colour);
        Emit(o, K.FillRect, Add(x, 6), Add(y, 4), 0x2E, 0x46, 0x0B);
        Emit(o, K.Frame, Add(x, 7), Add(y, 3), 0x2E, 0x46, 1);
        Emit(o, K.FillRect, Add(x, 1), Add(y, 4), 3, 0x48, 0x0C);
        Emit(o, K.Blit, 0x48, 0x20, 0x38, 0x18, x, Add(y, 0x4C));
        Emit(o, K.ColourBlit, 0xF0, 0x4B, 0x38, 0x13, x, Add(y, 0x4C), colour);
    }

    /// <summary>
    /// 0535:08ED – empty list; per player the blink counter DS:157A = 1, the seven markers DS:43FE + 7p cleared to FFh, the
    /// mark 0EDE:1F3F when Robot377C[p] = 0, the values 0EDE:1EA8(0) and 1EA8(1); then 21FD:060D.
    /// </summary>
    // [ORIGINAL] 0535:08ED
    // [ORIGINAL] 0535:08ED instruction count: 6 to the loop, 2 per player test; per player 7, 2 per marker test (eight), 7 per
    // marker, 5 for the mark test (+ 1 with the call of 0EDE:1F3F), 4 with each call of 1EA8, 1; 1 with the call of 21FD:060D
    // (its own 5 and 3 in BothPages), 3 for the return
    public static IEnumerable<FieldWait> PanelValues(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(6 + 2 + 1);
        Emit(o, FieldEventKind.ClearList);
        ForPlayers(d, p =>
        {
            o.Cost?.Charge(2 + 7 + (MarkerSlots + 1) * 2 + MarkerSlots * 7 + 5 + 4 + 4 + 1);
            d.Set(Word4(Blink, p), (short)1);
            for (int si = 0; si < MarkerSlots; si++)
                d.Set(At(MarkerX, Int16Math.S(p * MarkerSlots) + si), (byte)0xFF);
            if (d.U8(Byte4(L.Robot377C, p)) == 0)
            {
                o.Cost?.Charge(1 + PanelMarkCost);
                PanelMark(d, o);
            }
            o.Cost?.Charge(PanelValueCost(0) + PanelValueCost(1));
            PanelValue(d, o, 0);
            PanelValue(d, o, 1);
        });
        foreach (var w in BothPages(d, o)) yield return w;
        o.Cost?.Charge(3);
    }

    /// <summary>Instructions of 0EDE:1EA8(<paramref name="which"/>) from its entry to its return (#429).</summary>
    // [ORIGINAL] 0EDE:1EA8 instruction count: 4, 29 with the call of 0A96:057A, then 2 + 2 (which = 0) or 1 + 2
    public static long PanelValueCost(byte which) => 4 + 29 + (which == 0 ? 2 + 2 : 1 + 2);

    /// <summary>Instructions of 0EDE:1F3F from its entry to its return (#429).</summary>
    // [ORIGINAL] 0EDE:1F3F instruction count: 23 with the call of 0A96:04D7, 3
    public const long PanelMarkCost = 23 + 3;

    /// <summary>
    /// 0EDE:1EA8(which) – a value of the panel of DS:37AA: which = 0 → Robot376C[p] (3 digits, colour 8) at (x + 0Ch, y + 5Ah),
    /// otherwise Robot376E[p] (1 digit, colour 0Bh) at (x + 25h, y + 5Ah); shadow 1, high word 0 (x, y = DS:0868/0870[p]).
    /// </summary>
    // [ORIGINAL] 0EDE:1EA8
    public static void PanelValue(Dgroup d, ILineupOutput o, byte which)
    {
        short p = P(d);
        if (which == 0)
            Emit(o, K.Number, Add(PanelX(d, p), 0x0C), Add(PanelY(d, p), 0x5A), d.S16(Dword4(L.Robot376C, p)), 0, 3, 8, 1);
        else
            Emit(o, K.Number, Add(PanelX(d, p), 0x25), Add(PanelY(d, p), 0x5A), d.S16(Dword4(L.Robot376E, p)), 0, 1, 0x0B, 1);
    }

    /// <summary>0EDE:1F3F – small mark of the panel of DS:37AA: rectangle (x + 9, y + 56h, 2, 2, colour 1).</summary>
    // [ORIGINAL] 0EDE:1F3F
    public static void PanelMark(Dgroup d, ILineupOutput o)
    {
        short p = P(d);
        Emit(o, K.FillRect, Add(PanelX(d, p), 9), Add(PanelY(d, p), 0x56), 2, 2, 1);
    }

    // ---------------------------------------------------------------- the lineup 0535:000A

    /// <summary>
    /// 0535:000A – the lineup: sounds (0, 38h), (1, 39h), (2, 3Ah); the pointer objects 0BFD, the players 00B4, the pointers shown
    /// 0C88; four players placing (DS:3CE6); base palette 21FD:026C(DS:0E4C), weather colours 0B8D, fade-in 21FD:0329, an empty
    /// list, the loop 012B; then per player all objects off (21AF:0472) and the markers collected (063A); sounds (0, 0), (1, 0),
    /// (2, 0).
    /// </summary>
    // [ORIGINAL] 0535:000A
    // [ORIGINAL] 0535:000A instruction count: 23 with the three sound calls (each + 21A7:0054), 2 with the calls of 0BFD and 00B4,
    // 10 with the calls of 0C88, 21FD:026C (its body Battle.BasePaletteCost), 0B8D and 21FD:0329, 2 with the calls of 0A96:001B
    // and 012B; 2 + 2 per player test, per player 3 + 21AF:0472 + 063A; 23 with the three sound calls at the end. The bodies of
    // 21FD:02C9 in 0B8D are the output's.
    public static IEnumerable<FieldWait> Run(Dgroup d, ILineupHost host)
    {
        var c = host.Cost;
        c?.Charge(23 + 3 * SoundCost.Effect(d) + 2);
        Emit(host, FieldEventKind.Sound, 0, 0x38);
        Emit(host, FieldEventKind.Sound, 1, 0x39);
        Emit(host, FieldEventKind.Sound, 2, 0x3A);
        PointerObjects(d, host);
        foreach (var w in Players(d, host)) yield return w;
        c?.Charge(10);
        ShowPointers(d, host);
        c?.Charge(Combat.Battle.BasePaletteCost);
        d.Set(Placing, (byte)4);
        Emit(host, FieldEventKind.BasePalette, Palette);
        WeatherColours(d, host);
        Emit(host, FieldEventKind.FadeIn);
        foreach (var w in Planting.Fade(d, 3)) yield return w;
        c?.Charge(2);
        Emit(host, FieldEventKind.ClearList);
        foreach (var w in Loop(d, host)) yield return w;
        c?.Charge(2 + 2);
        ForPlayers(d, _ =>
        {
            c?.Charge(2 + 3 + HideObjectsCost);
            HideObjects(d);
            CollectMarkers(d, c);
        });
        c?.Charge(23 + 3 * SoundCost.Effect(d));
        Emit(host, FieldEventKind.Sound, 0, 0);
        Emit(host, FieldEventKind.Sound, 1, 0);
        Emit(host, FieldEventKind.Sound, 2, 0);
    }

    /// <summary>Instructions of 21AF:0472 (#429).</summary>
    // [ORIGINAL] 21AF:0472 instruction count: 5 + 3, 2 per test (nine), per object 5 + 21AF:045E
    public const long HideObjectsCost = 5 + 3 + 9 * 2 + 8 * (5 + HideObjectCost);

    /// <summary>21AF:0472 – all eight objects inactive (+0 = 0, 21AF:045E for objects 0..7).</summary>
    // [ORIGINAL] 21AF:0472
    public static void HideObjects(Dgroup d)
    {
        for (short i = 0; i < 8; i++) d.Set(At(Planting.Objects, Object(i)), (byte)0);
    }

    /// <summary>
    /// 0535:0BFD – per player the object layer (+2) = 0Ah, save buffers 21AF:022B(p, 20h·p, D0h, 20h·p, DAh) and the six frames
    /// 21AF:00CA(p, f, 10h·f + E0h, 0Ah·p, 10h·f + D0h, 3Ah).
    /// </summary>
    // [ORIGINAL] 0535:0BFD
    // [ORIGINAL] 0535:0BFD instruction count: 5 + 2 + 3, per player 2 + 27 + 1, 2 per frame test (seven), 24 per frame
    public static void PointerObjects(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(5 + 2 + 3 + 4 * (2 + 27 + 1 + 7 * 2 + 6 * 24));
        ForPlayers(d, p =>
        {
            d.Set(At(Planting.ObjectLayer, Object(p)), (short)0x0A);
            short x = Int16Math.S(p << 5);
            if (o.Cost is { } c)
            {
                c.Charge(ObjectRoutineCost.Buffers(d, x, 0xD0, x, 0xDA));
                for (short f = 0; f <= 5; f++) c.Charge(ObjectRoutineCost.Image(d, Add(Int16Math.S(f << 4), 0xE0), Int16Math.S(p * 10)));
            }
            Emit(o, FieldEventKind.ObjectBuffers, p, x, 0xD0, x, 0xDA);
            for (short f = 0; f <= 5; f++)
                Emit(o, FieldEventKind.ObjectImage, p, f, Add(Int16Math.S(f << 4), 0xE0), Int16Math.S(p * 10),
                    Add(Int16Math.S(f << 4), 0xD0), 0x3A);
        });
    }

    /// <summary>
    /// 0535:00B4 – per player: an empty list, option 0 shown (031E(0)), 21FD:060D, mode 0Eh, the pointer on the start cell
    /// (DS:0844/0848[p]); a computer (IsComputer = 1) is planned by 12C8:003B.
    /// </summary>
    // [ORIGINAL] 0535:00B4
    // [ORIGINAL] 0535:00B4 instruction count: 4 to the loop, 2 per player test, 2 for the return; per player 6 with the calls of
    // 0A96:001B, 031E and 21FD:060D before its flip, 31 after it (+ 1 with the call of 12C8:003B for a computer) and 1 (inc)
    public static IEnumerable<FieldWait> Players(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(4);
        foreach (var w in ForPlayers(d, p => Player(d, o))) yield return w;
        o.Cost?.Charge(2 + 2);
    }

    private static IEnumerable<FieldWait> Player(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(2 + 6);
        Emit(o, FieldEventKind.ClearList);
        ShowOption(d, o, 0);
        foreach (var w in BothPages(d, o)) yield return w;
        o.Cost?.Charge(31 + (d.U8(Byte4(L.IsComputer, P(d))) == 1 ? 1 : 0) + 1);
        short p = P(d);
        d.Set(Byte4(L.RobotPhaseMode, p), ModePlacing);
        d.Set(Word4(A.PointerX, p), (short)d.U8(Byte4(A.StartX, p)));
        d.Set(Word4(A.PointerY, p), (short)d.U8(Byte4(A.StartY, p)));
        if (d.U8(Byte4(L.IsComputer, p)) == 1) RobotLineupAi.Plan(d, o.Cost);
    }

    /// <summary>0535:0C88 – per player the pointer object placed (0CB3) and shown (21AF:0412(p, 0)).</summary>
    // [ORIGINAL] 0535:0C88
    // [ORIGINAL] 0535:0C88 instruction count: 4 + 2 + 2, per player 2 + 10 + 0CB3
    public static void ShowPointers(Dgroup d, ILineupOutput o)
    {
        o.Cost?.Charge(4 + 2 + 2 + 4 * (2 + 10 + PlacePointerCost + Combat.Moves.CombatMoves.ShowObjectCost));
        ForPlayers(d, p =>
        {
            PlacePointer(d);
            Planting.ShowCursor(d, o, p);
        });
    }

    /// <summary>
    /// 0535:0B8D – weather 3 (DS:40E6): base colours 4..7 from DS:0093; weather 5: colours 4..7 from DS:009B, colour 0 = 567h and
    /// colour 0Ch = 247h (21FD:02C9).
    /// </summary>
    // [ORIGINAL] 0535:0B8D
    // [ORIGINAL] 0535:0B8D instruction count: 5 + 2 + 3; weather 3: 2 + 2 per test (five) + 10 per colour; weather 5: the same
    // + 14
    public static void WeatherColours(Dgroup d, ILineupOutput o)
    {
        byte weather = d.U8(L.Weather);
        o.Cost?.Charge(5 + 2 + 3 + (weather == 3 ? 2 + 5 * 2 + 4 * 10 : 0) + (weather == 5 ? 2 + 5 * 2 + 4 * 10 + 14 : 0));
        if (weather == 3)
            for (short si = 0; si <= 3; si++) Emit(o, FieldEventKind.PaletteColour, Add(si, 4), d.S16(At(WeatherColours3, si << 1)));
        if (weather != 5) return;
        for (short si = 0; si <= 3; si++) Emit(o, FieldEventKind.PaletteColour, Add(si, 4), d.S16(At(WeatherColours5, si << 1)));
        Emit(o, FieldEventKind.PaletteColour, 0, 0x567);
        Emit(o, FieldEventKind.PaletteColour, 0x0C, 0x247);
    }

    /// <summary>
    /// 0535:063A – the markers of DS:37AA: every cell of the own quadrant (y outer from DS:085C to 0860[p], x inner from 0854 to
    /// 0858[p], signed words) whose battle field value / 8 is 4 is listed in DS:43FE/441A + 7p + n, n counting from 0 without a
    /// bound.
    /// </summary>
    // [ORIGINAL] 0535:063A
    public static void CollectMarkers(Dgroup d) => CollectMarkers(d, null);

    /// <summary><see cref="CollectMarkers(Dgroup)"/> charging the original's instructions to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0535:063A instruction count: 13 + 4, 7 per row test, per row 7 + 1 and 7 per cell test, per cell 12 + 1 (+ 15 for
    // a marker)
    public static void CollectMarkers(Dgroup d, LogicCost? cost)
    {
        short p = P(d);
        int si = 0;
        cost?.Charge(13 + 4 + 7);
        for (short y = d.U8(Byte4(A.QuadrantMinY, p)); d.U8(Byte4(A.QuadrantMaxY, p)) >= y; y++)
        {
            cost?.Charge(7 + 7 + 1 + 7);
            for (short x = d.U8(Byte4(A.QuadrantMinX, p)); d.U8(Byte4(A.QuadrantMaxX, p)) >= x; x++)
            {
                bool marker = d.U8(At(BattleFieldLayout.Grid, Int16Math.S(Int16Math.S(x * 26) + y))) / 8 == 4;
                cost?.Charge(12 + 1 + 7 + (marker ? 15 : 0));
                if (!marker) continue;
                int slot = Int16Math.S(Int16Math.S(p * MarkerSlots) + si);
                d.Set(At(MarkerX, slot), unchecked((byte)x));
                d.Set(At(MarkerY, slot), unchecked((byte)y));
                si = Int16Math.S(si + 1);
            }
        }
    }

    // ---------------------------------------------------------------- the lineup loop 0535:012B

    /// <summary>True while the lineup loop 0535:012B runs another pass (DS:3CE6 ≠ 0).</summary>
    public static bool Running(Dgroup d) => d.U8(Placing) != 0;

    /// <summary>0535:012B – passes while players are placing (tested first), then the last frame 21FD:0665.</summary>
    // [ORIGINAL] 0535:012B
    // [ORIGINAL] 21FD:0665 – 21FD:051F, 23CD:071C, 0A96:06A8, 23CD:06E9
    public static IEnumerable<FieldWait> Loop(Dgroup d, ILineupHost host)
    {
        // [ORIGINAL] 0535:012B instruction count: 3, 2 per test of DS:3CE6 (+ 1 for the jump back), 1 + 2 around 21FD:0665
        var c = host.Cost;
        c?.Charge(3);
        while (Running(d))
        {
            c?.Charge(2 + 1);
            foreach (var w in PassFrames(d, host)) yield return w;
        }
        c?.Charge(2 + 1);
        Emit(host, FieldEventKind.LastFrame);
        foreach (var w in Planting.Flip(d)) yield return w;
        c?.Charge(2);
    }

    /// <summary>One pass of 0535:012B with its frames drained (see <see cref="PassFrames"/>).</summary>
    public static void Pass(Dgroup d, ILineupHost host)
    {
        foreach (var _ in PassFrames(d, host)) { }
    }

    /// <summary>
    /// One pass of 0535:012B: flip, restore, list, empty list, pause; the computers' control bits (12C8:0539), the controls
    /// (0E9E:000E); per player by mode: 0Dh menu – blink (0AE1(1Ah)), left 027A(−1), right 027A(1), fire 02C1; 0Eh placing –
    /// up 0360(0, −1), down (0, 1), left (−1, 0), right (1, 0), fire 041F; others nothing. The animation 0D04, list, objects.
    /// </summary>
    // [ORIGINAL] 0535:012B instruction count of a pass: 11 up to the player loop (calls included) and 6 for the body of 21FD:0245
    // (not paused); 3 per player test (2 for the last); per player 7, then other modes 2 + 1 + 1; menu 4 + 0AE1, 5 (+ 4 + 027A)
    // for left, right, 5 (+ 1 + 02C1) for fire, 1 + 1; placing 2, four times 5 (+ 7 + 0360), 5 (+ 1 + 041F) for fire, 1 + 1;
    // 5 + 0D04 after the loop
    public static IEnumerable<FieldWait> PassFrames(Dgroup d, ILineupHost host)
    {
        var c = host.Cost;
        c?.Charge(1);
        Emit(host, FieldEventKind.FlipPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        c?.Charge(10 + 6 + 2 + 5);
        Emit(host, FieldEventKind.RestoreObjects);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.ClearList);
        foreach (var w in host.PauseCheck(d)) yield return w;
        RobotLineupAi.Steer(d, c);
        host.ReadControls(d);
        ForPlayers(d, p =>
        {
            c?.Charge(3 + 7);
            switch (d.U8(Byte4(L.RobotPhaseMode, p)))
            {
                case ModeMenu:
                    c?.Charge(4 + 5 + 5 + 5 + 1 + 1);
                    BlinkStep(d, host, BlinkPeriod);
                    if (d.U8(Byte4(ControlReader.FlagLeft, P(d))) != 0)
                    {
                        c?.Charge(4);
                        StepOption(d, host, -1);
                    }
                    if (d.U8(Byte4(ControlReader.FlagRight, P(d))) != 0)
                    {
                        c?.Charge(4);
                        StepOption(d, host, 1);
                    }
                    if (d.U8(Byte4(ControlReader.FlagFire, P(d))) != 0)
                    {
                        c?.Charge(1);
                        TakeOption(d, host);
                    }
                    break;
                case ModePlacing:
                    c?.Charge(2 + 5 * 5 + 1 + 1);
                    if (d.U8(Byte4(ControlReader.FlagUp, P(d))) != 0) MovePointer(d, 0, -1, c);
                    if (d.U8(Byte4(ControlReader.FlagDown, P(d))) != 0) MovePointer(d, 0, 1, c);
                    if (d.U8(Byte4(ControlReader.FlagLeft, P(d))) != 0) MovePointer(d, -1, 0, c);
                    if (d.U8(Byte4(ControlReader.FlagRight, P(d))) != 0) MovePointer(d, 1, 0, c);
                    if (d.U8(Byte4(ControlReader.FlagFire, P(d))) != 0)
                    {
                        c?.Charge(1);
                        Press(d, host);
                    }
                    break;
                default:
                    c?.Charge(2 + 1 + 1);
                    break;
            }
        });
        Animate(d, c);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.DrawObjects);
    }

    /// <summary>
    /// 0535:027A(step) – option = DS:2E90[p] + step (signed byte); inside 0..3 it is shown (031E) and the move delay set to 0Fh.
    /// </summary>
    // [ORIGINAL] 0535:027A
    // [ORIGINAL] 0535:027A instruction count: 12 + 3, then 1 (below 0), 2 + 1 (above 3) or 2 + 11 + 031E
    public static void StepOption(Dgroup d, ILineupOutput o, short step)
    {
        short p = P(d);
        sbyte option = unchecked((sbyte)(d.U8(Byte4(Option, p)) + step));
        o.Cost?.Charge(12 + 3 + (option < 0 ? 1 : option > 3 ? 2 + 1 : 2 + 11));
        if (option < 0 || option > 3) return;
        ShowOption(d, o, (byte)option);
        d.Set(Dword4(ControlReader.MoveDelay, P(d)), MenuMoveDelay);
    }

    /// <summary>
    /// 0535:02C1 – fire in the menu: option 3 (done) → pointer object off (21AF:045E), panel cleared (095C), one player less
    /// placing (DS:3CE6), mode 6; any other option → mode 0Eh (placing). Fire delay 2710h, option frame drawn (0B3F(0)).
    /// </summary>
    // [ORIGINAL] 0535:02C1
    // [ORIGINAL] 21AF:045E
    // [ORIGINAL] 0535:02C1 instruction count: 7 + 13 + 0B3F(0), then 12 + 21AF:045E (9) + 095C (done) or 4
    public static void TakeOption(Dgroup d, ILineupOutput o)
    {
        short p = P(d);
        o.Cost?.Charge(7 + 13 + OptionFrameCost(0) + (d.U8(Byte4(Option, p)) == OptionDone ? 12 + HideObjectCost + ClearPanelCost : 4));
        if (d.U8(Byte4(Option, p)) == OptionDone)
        {
            d.Set(At(Planting.Objects, Object(p)), (byte)0);
            ClearPanel(d, o);
            d.Set(Placing, unchecked((byte)(d.U8(Placing) - 1)));
            d.Set(Byte4(L.RobotPhaseMode, P(d)), ModeDone);
        }
        else
            d.Set(Byte4(L.RobotPhaseMode, p), ModePlacing);
        d.Set(Dword4(ControlReader.FireDelay, P(d)), LongFireDelay);
        OptionFrame(d, o, 0);
    }

    /// <summary>
    /// 0535:031E(option) – panel cleared (095C), the option's icon and text (0995 with the far text pointer DS:37D0 + 4·option),
    /// the values (0A07(option)); DS:2E90[p] = option.
    /// </summary>
    // [ORIGINAL] 0535:031E
    // [ORIGINAL] 0535:031E instruction count: 26 + 095C + 0995 + 0A07
    public static void ShowOption(Dgroup d, ILineupOutput o, byte option)
    {
        o.Cost?.Charge(26 + ClearPanelCost + (option <= 2 ? 16 + 16 + 20 : 16 + 20) + ValuesCost(option));
        ClearPanel(d, o);
        int text = At(TextTable, option << 2);
        OptionText(d, o, option, d.S16(text), d.S16(At(text, 2)));
        Values(d, o, option);
        d.Set(Byte4(Option, P(d)), option);
    }

    /// <summary>DS:37D0 – far pointers of the program's text table (offset, segment), entry k at 4k.</summary>
    public const int TextTable = 0x37D0;

    /// <summary>
    /// 0535:0360(dx, dy) – pointer step of DS:37AA: x + dx is taken if it lies in DS:0854..0858[p], y + dy if in 085C..0860[p]
    /// (signed words against the bytes); the object follows (0CB3). A human (IsComputer = 0) gets move delay 6 and no fire delay.
    /// </summary>
    // [ORIGINAL] 0535:0360
    public static void MovePointer(Dgroup d, short dx, short dy) => MovePointer(d, dx, dy, null);

    /// <summary><see cref="MovePointer(Dgroup, short, short)"/> charging the original's instructions with the caller's call (#429).</summary>
    // [ORIGINAL] 0535:0360 instruction count (with the caller's 7): 17, x: 0 (below), 7 (above) or 7 + 5; 14, y the same; 6 + 0CB3,
    // 14 for a human, 3
    public static void MovePointer(Dgroup d, short dx, short dy, LogicCost? cost)
    {
        short p = P(d);
        if (cost is not null)
        {
            short cx = Add(d.S16(Word4(A.PointerX, p)), dx), cy = Add(d.S16(Word4(A.PointerY, p)), dy);
            long n = 7 + 17 + 14 + 6 + PlacePointerCost + 3;
            if (d.U8(Byte4(A.QuadrantMinX, p)) <= cx) n += d.U8(Byte4(A.QuadrantMaxX, p)) >= cx ? 7 + 5 : 7;
            if (d.U8(Byte4(A.QuadrantMinY, p)) <= cy) n += d.U8(Byte4(A.QuadrantMaxY, p)) >= cy ? 7 + 5 : 7;
            if (d.U8(Byte4(L.IsComputer, p)) == 0) n += 14;
            cost.Charge(n);
        }
        short x = Add(d.S16(Word4(A.PointerX, p)), dx);
        if (d.U8(Byte4(A.QuadrantMinX, p)) <= x && d.U8(Byte4(A.QuadrantMaxX, p)) >= x) d.Set(Word4(A.PointerX, p), x);
        short y = Add(d.S16(Word4(A.PointerY, p)), dy);
        if (d.U8(Byte4(A.QuadrantMinY, p)) <= y && d.U8(Byte4(A.QuadrantMaxY, p)) >= y) d.Set(Word4(A.PointerY, p), y);
        PlacePointer(d);
        if (d.U8(Byte4(L.IsComputer, P(d))) != 0) return;
        d.Set(Dword4(ControlReader.MoveDelay, P(d)), PointerMoveDelay);
        d.Set(Dword4(ControlReader.FireDelay, P(d)), 0);
    }

    /// <summary>
    /// 0535:041F – fire on the cell under the pointer (low bytes of DS:3052/305E[p]; value v = grid / 8): v = 1 (the own robot)
    /// → fire delay 2710h, back to the menu (mode 0Dh). Otherwise fire delay 7; v = 5, 6 or ≥ 0Dh does nothing. By the option:
    /// 0 – with Robot3016 left and v ≠ 4: refund (05E8), marker 1E7E:088D, Robot3016 − 1, values 0A07(0); 1 – with Robot40EC
    /// left: v ≥ 7 raises the part (kind v − 6, not above 5), v &lt; 7 refunds and places kind 0; 1E7E:083F, Robot40EC − 1,
    /// 0A07(1); 2 – with Robot33DC left and v ≠ 3: refund, block 1E7E:0870, Robot33DC − 1, 0A07(2).
    /// </summary>
    // [ORIGINAL] 0535:041F
    // [ORIGINAL] 0535:041F instruction count: 31 + 3 (the end); own robot 12; otherwise 9, cell 5: 0, 6: 2, ≥ 0Dh: 4, + 1; else
    // 4 + 7, option 0: 6 (+ 1 without markers), 2 (+ 1 on a marker), 23 + 05E8 + 088D + 0A07; option 1: 2 + 1 + 6 (+ 1 without
    // means), 2, part 8 (+ 1 above kind 5, else + 1) or 5 + 05E8, 21 + 083F + 0A07; option 2: 2 + 2 + 6 (+ 1 without blocks),
    // 2 (+ 1 on a block), 23 + 05E8 + 0870 + 0A07; other options 2 + 2 + 1
    public static void Press(Dgroup d, ILineupOutput o)
    {
        var c = o.Cost;
        short p = P(d);
        byte x = d.U8(Word4(A.PointerX, p)), y = d.U8(Word4(A.PointerY, p));
        byte v = (byte)(d.U8(At(BattleFieldLayout.Grid, Int16Math.S(x * 26 + y))) / 8);
        c?.Charge(31 + 3);
        if (v == 1)
        {
            c?.Charge(12);
            d.Set(Dword4(ControlReader.FireDelay, P(d)), LongFireDelay);
            d.Set(Byte4(L.RobotPhaseMode, P(d)), ModeMenu);
            return;
        }
        d.Set(Dword4(ControlReader.FireDelay, P(d)), ShortFireDelay);
        c?.Charge(9);
        if (v is 5 or 6 || v >= 0x0D)
        {
            c?.Charge((v == 5 ? 0 : v == 6 ? 2 : 4) + 1);
            return;
        }
        c?.Charge(4 + 7);
        var commands = new List<FieldCommand>();
        switch (d.U8(Byte4(Option, P(d))))
        {
            case 0:
                c?.Charge(6);
                if (d.S16(Word4(L.Robot3016, P(d))) == 0)
                {
                    c?.Charge(1);
                    return;
                }
                c?.Charge(2);
                if (v == 4)
                {
                    c?.Charge(1);
                    return;
                }
                c?.Charge(23 + RefundCost(v) + FieldCells.PlaceMarkerCost(y) + ValuesCost(0));
                Refund(d, v);
                FieldCells.PlaceMarker(d, x, y, commands);
                Cells(o, commands);
                Decrement(d, L.Robot3016);
                Values(d, o, 0);
                return;
            case 1:
                c?.Charge(2 + 1 + 6);
                if (d.S16(Word4(L.Robot40EC, P(d))) == 0)
                {
                    c?.Charge(1);
                    return;
                }
                c?.Charge(2);
                byte kind;
                if (v >= 7)
                {
                    c?.Charge(8);
                    kind = (byte)(v - 7 + 1);
                    if (kind > 5)
                    {
                        c?.Charge(1);
                        return;
                    }
                    c?.Charge(1);
                }
                else
                {
                    c?.Charge(5 + RefundCost(v));
                    Refund(d, v);
                    kind = 0;
                }
                c?.Charge(21 + FieldCells.PlaceKindCost(y) + ValuesCost(1));
                FieldCells.PlaceKind(d, x, y, kind, commands);
                Cells(o, commands);
                Decrement(d, L.Robot40EC);
                Values(d, o, 1);
                return;
            case 2:
                c?.Charge(2 + 2 + 6);
                if (d.S16(Word4(L.Robot33DC, P(d))) == 0)
                {
                    c?.Charge(1);
                    return;
                }
                c?.Charge(2);
                if (v == 3)
                {
                    c?.Charge(1);
                    return;
                }
                c?.Charge(23 + RefundCost(v) + FieldCells.PlaceBlockCost(y) + ValuesCost(2));
                Refund(d, v);
                FieldCells.PlaceBlock(d, x, y, commands);
                Cells(o, commands);
                Decrement(d, L.Robot33DC);
                Values(d, o, 2);
                return;
            default:
                c?.Charge(2 + 2 + 1);
                return;
        }
    }

    /// <summary>Instructions of 0535:05E8(v) from its entry to its return (#429).</summary>
    // [ORIGINAL] 0535:05E8 instruction count: 5, then marker 6 + 2, block 2 + 6 + 2, below 7 2 + 2 + 2, part 2 + 2 + 15
    public static long RefundCost(byte v) => v == 4 ? 13 : v == 3 ? 15 : v < 7 ? 11 : 24;

    /// <summary>Instructions of 21AF:045E from its entry to its return (#429).</summary>
    // [ORIGINAL] 21AF:045E instruction count
    public const long HideObjectCost = 9;

    /// <summary>Instructions of 0535:095C with its call of 0A96:04D7 (#429).</summary>
    // [ORIGINAL] 0535:095C instruction count
    public const long ClearPanelCost = 26;

    /// <summary>Instructions of 0535:0CB3 (#429).</summary>
    // [ORIGINAL] 0535:0CB3 instruction count
    public const long PlacePointerCost = 38;

    /// <summary>Instructions of 0535:0B3F(lit) (#429).</summary>
    // [ORIGINAL] 0535:0B3F instruction count: 6 + 27, then 2 (lit = 0) or 1
    public static long OptionFrameCost(byte lit) => lit == 0 ? 35 : 34;

    /// <summary>Instructions of 0535:0A07(option) with its three calls of 0A96:057A (#429).</summary>
    // [ORIGINAL] 0535:0A07 instruction count: 21 + 71, + 6 for a selected value (option ≤ 2)
    public static long ValuesCost(byte option) => 21 + 71 + (option <= 2 ? 6 : 0);

    private static void Decrement(Dgroup d, int table)
    {
        int at = Word4(table, P(d));
        d.Set(at, Add(d.S16(at), -1));
    }

    /// <summary>The commands of a battle field helper as requests, in their order.</summary>
    private static void Cells(ILineupOutput o, List<FieldCommand> commands)
    {
        foreach (var c in commands)
        {
            if (c.Kind == FieldCommandKind.Blit8)
                Emit(o, K.CellTile, (short)c.A, (short)c.B, (short)c.C, (short)c.D, (short)c.E);
            else
                Emit(o, K.CellText, (short)c.A, (short)c.B, (short)c.C, (short)c.D, (short)c.E, (short)c.F);
        }
    }

    /// <summary>
    /// 0535:05E8(v) – what the overwritten cell gives back: v = 4 (marker) → Robot3016 + 1, v = 3 (block) → Robot33DC + 1,
    /// v ≥ 7 (part of kind v − 7) → Robot40EC + v − 6 (16-bit).
    /// </summary>
    // [ORIGINAL] 0535:05E8
    public static void Refund(Dgroup d, byte v)
    {
        short p = P(d);
        if (v == 4) d.Set(Word4(L.Robot3016, p), Add(d.S16(Word4(L.Robot3016, p)), 1));
        else if (v == 3) d.Set(Word4(L.Robot33DC, p), Add(d.S16(Word4(L.Robot33DC, p)), 1));
        else if (v >= 7) d.Set(Word4(L.Robot40EC, p), Add(Add(d.S16(Word4(L.Robot40EC, p)), v), -6));
    }

    /// <summary>
    /// 0535:0AE1(period) – blink of the option frame: DS:157A[p] − 1; at 0 the frame is drawn in colour 1 (0B3F(0)) and the
    /// counter reloaded with <paramref name="period"/>; at period / 2 (signed) in colour 4 (0B3F(1)).
    /// </summary>
    // [ORIGINAL] 0535:0AE1
    // [ORIGINAL] 0535:0AE1 instruction count: 17 + 2, then 11 + 0B3F(0) at 0, else 11 (+ 4 + 0B3F(1) at half the period)
    public static void BlinkStep(Dgroup d, ILineupOutput o, short period)
    {
        int at = Word4(Blink, P(d));
        short left = Add(d.S16(at), -1);
        o.Cost?.Charge(17 + 2 + 11 + (left == 0 ? OptionFrameCost(0) : left == Int16Math.Div(period, 2) ? 4 + OptionFrameCost(1) : 0));
        d.Set(at, left);
        if (left == 0)
        {
            OptionFrame(d, o, 0);
            d.Set(Word4(Blink, P(d)), period);
        }
        else if (d.S16(Word4(Blink, P(d))) == Int16Math.Div(period, 2))
            OptionFrame(d, o, 1);
    }

    /// <summary>0535:0B3F(lit) – option frame 0A96:0481(x + 7, y + 3, 2Eh, 46h) in colour 1 (lit = 0) or 4.</summary>
    // [ORIGINAL] 0535:0B3F
    public static void OptionFrame(Dgroup d, ILineupOutput o, byte lit)
    {
        short p = P(d);
        Emit(o, K.Frame, Add(PanelX(d, p), 7), Add(PanelY(d, p), 3), 0x2E, 0x46, (short)(lit == 0 ? 1 : 4));
    }

    /// <summary>0535:095C – inner panel of DS:37AA cleared: rectangle (x + 8, y + 4, 2Ch, 44h, 0Bh).</summary>
    // [ORIGINAL] 0535:095C
    public static void ClearPanel(Dgroup d, ILineupOutput o)
    {
        short p = P(d);
        Emit(o, K.FillRect, Add(PanelX(d, p), 8), Add(PanelY(d, p), 4), 0x2C, 0x44, 0x0B);
    }

    /// <summary>
    /// 0535:0995(option, text offset, text segment) – options 0..2 (signed word ≤ 2) get their icon 0A96:02D6(DS:0090[option],
    /// A0h, 18h, x + 8, y + 0Ah); every option its text 0A69:0090(x + 8, y + 2Dh, 2Ch, text, 0, 0Bh).
    /// </summary>
    // [ORIGINAL] 0535:0995
    public static void OptionText(Dgroup d, ILineupOutput o, short option, short textOffset, short textSegment)
    {
        short p = P(d);
        short x = PanelX(d, p), y = PanelY(d, p);
        if (option <= 2) Emit(o, K.Icon, d.U8(At(OptionIcon, option)), 0xA0, 0x18, Add(x, 8), Add(y, 0x0A));
        Emit(o, K.Text, Add(x, 8), Add(y, 0x2D), 0x2C, textOffset, textSegment, 0, 0x0B);
    }

    /// <summary>
    /// 0535:0A07(option) – the three values of DS:37AA (3 digits, shadow 0Bh) at x + 15h: Robot3016 at y + 37h, Robot40EC at
    /// y + 3Dh, Robot33DC at y + 43h; colour 5, the selected one (option ≤ 2) 7.
    /// </summary>
    // [ORIGINAL] 0535:0A07
    public static void Values(Dgroup d, ILineupOutput o, byte option)
    {
        short p = P(d);
        short x = PanelX(d, p), y = PanelY(d, p);
        short[] colour = [5, 5, 5];
        if (option <= 2) colour[option] = 7;
        Emit(o, K.Number, Add(x, 0x15), Add(y, 0x37), d.S16(Word4(L.Robot3016, p)), 0, 3, colour[0], 0x0B);
        Emit(o, K.Number, Add(x, 0x15), Add(y, 0x3D), d.S16(Word4(L.Robot40EC, p)), 0, 3, colour[1], 0x0B);
        Emit(o, K.Number, Add(x, 0x15), Add(y, 0x43), d.S16(Word4(L.Robot33DC, p)), 0, 3, colour[2], 0x0B);
    }

    /// <summary>0535:0CB3 – pointer object of DS:37AA: x = 8·DS:3052[p] + 37h, y = 8·DS:305E[p] − 5 (object +14h/+16h).</summary>
    // [ORIGINAL] 0535:0CB3
    public static void PlacePointer(Dgroup d)
    {
        short p = P(d);
        d.Set(At(Planting.ObjectX, Object(p)), Add(Int16Math.S(d.S16(Word4(A.PointerX, p)) << 3), 0x37));
        d.Set(At(Planting.ObjectY, Object(p)), Add(Int16Math.S(d.S16(Word4(A.PointerY, p)) << 3), -5));
    }

    /// <summary>
    /// 0535:0D04 – pointer animation: DS:00A5 − 1; at 0 the frame DS:00A3 + 1 (above 5, signed, back to 0) is set in objects
    /// 0..3 (+18h) and DS:00A5 = 4 (the routine ends in the first bytes of segment 0609).
    /// </summary>
    // [ORIGINAL] 0535:0D04
    public static void Animate(Dgroup d) => Animate(d, null);

    /// <summary><see cref="Animate(Dgroup)"/> charging the original's instructions to <paramref name="cost"/> (#429).</summary>
    // [ORIGINAL] 0535:0D04 instruction count: 5 + 3 (the end at 0609:0001); at 0 4 (+ 1 above frame 5) + 2 + 2 per test + 7 per
    // object + 1
    public static void Animate(Dgroup d, LogicCost? cost)
    {
        short timer = Add(d.S16(AnimationTimer), -1);
        d.Set(AnimationTimer, timer);
        cost?.Charge(5 + 3);
        if (timer != 0) return;
        short frame = Add(d.S16(AnimationFrame), 1);
        d.Set(AnimationFrame, frame);
        cost?.Charge(4 + (frame > 5 ? 1 : 0) + 2 + 5 * 2 + 4 * 7 + 1);
        if (frame > 5) d.Set(AnimationFrame, (short)0);
        for (short si = 0; si <= 3; si++) d.Set(At(Planting.ObjectFrame, Object(si)), d.S16(AnimationFrame));
        d.Set(AnimationTimer, AnimationPasses);
    }
}
