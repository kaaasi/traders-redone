using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Input;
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
    private static IEnumerable<FieldWait> BothPages(Dgroup d, ILineupOutput o)
    {
        Emit(o, FieldEventKind.ListOnBothPages);
        return Planting.Flip(d);
    }

    // ---------------------------------------------------------------- strength panels and values (before the lineup)

    /// <summary>0535:078A – empty list, the panel of every player (07CA at DS:0868/0870[p]), 21FD:060D.</summary>
    // [ORIGINAL] 0535:078A
    public static IEnumerable<FieldWait> StrengthPanels(Dgroup d, ILineupOutput o)
    {
        Emit(o, FieldEventKind.ClearList);
        ForPlayers(d, p => Panel(d, o, PanelX(d, p), PanelY(d, p)));
        return BothPages(d, o);
    }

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
    public static IEnumerable<FieldWait> PanelValues(Dgroup d, ILineupOutput o)
    {
        Emit(o, FieldEventKind.ClearList);
        ForPlayers(d, p =>
        {
            d.Set(Word4(Blink, p), (short)1);
            for (int si = 0; si < MarkerSlots; si++)
                d.Set(At(MarkerX, Int16Math.S(p * MarkerSlots) + si), (byte)0xFF);
            if (d.U8(Byte4(L.Robot377C, p)) == 0) PanelMark(d, o);
            PanelValue(d, o, 0);
            PanelValue(d, o, 1);
        });
        return BothPages(d, o);
    }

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
    public static IEnumerable<FieldWait> Run(Dgroup d, ILineupHost host)
    {
        Emit(host, FieldEventKind.Sound, 0, 0x38);
        Emit(host, FieldEventKind.Sound, 1, 0x39);
        Emit(host, FieldEventKind.Sound, 2, 0x3A);
        PointerObjects(d, host);
        foreach (var w in Players(d, host)) yield return w;
        ShowPointers(d, host);
        d.Set(Placing, (byte)4);
        Emit(host, FieldEventKind.BasePalette, Palette);
        WeatherColours(d, host);
        Emit(host, FieldEventKind.FadeIn);
        foreach (var w in Planting.Fade(d, 3)) yield return w;
        Emit(host, FieldEventKind.ClearList);
        foreach (var w in Loop(d, host)) yield return w;
        ForPlayers(d, _ =>
        {
            HideObjects(d);
            CollectMarkers(d);
        });
        Emit(host, FieldEventKind.Sound, 0, 0);
        Emit(host, FieldEventKind.Sound, 1, 0);
        Emit(host, FieldEventKind.Sound, 2, 0);
    }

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
    public static void PointerObjects(Dgroup d, ILineupOutput o)
    {
        ForPlayers(d, p =>
        {
            d.Set(At(Planting.ObjectLayer, Object(p)), (short)0x0A);
            short x = Int16Math.S(p << 5);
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
    public static IEnumerable<FieldWait> Players(Dgroup d, ILineupOutput o) => ForPlayers(d, p => Player(d, o));

    private static IEnumerable<FieldWait> Player(Dgroup d, ILineupOutput o)
    {
        Emit(o, FieldEventKind.ClearList);
        ShowOption(d, o, 0);
        foreach (var w in BothPages(d, o)) yield return w;
        short p = P(d);
        d.Set(Byte4(L.RobotPhaseMode, p), ModePlacing);
        d.Set(Word4(A.PointerX, p), (short)d.U8(Byte4(A.StartX, p)));
        d.Set(Word4(A.PointerY, p), (short)d.U8(Byte4(A.StartY, p)));
        if (d.U8(Byte4(L.IsComputer, p)) == 1) RobotLineupAi.Plan(d);
    }

    /// <summary>0535:0C88 – per player the pointer object placed (0CB3) and shown (21AF:0412(p, 0)).</summary>
    // [ORIGINAL] 0535:0C88
    public static void ShowPointers(Dgroup d, ILineupOutput o)
    {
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
    public static void WeatherColours(Dgroup d, ILineupOutput o)
    {
        byte weather = d.U8(L.Weather);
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
    public static void CollectMarkers(Dgroup d)
    {
        short p = P(d);
        int si = 0;
        for (short y = d.U8(Byte4(A.QuadrantMinY, p)); d.U8(Byte4(A.QuadrantMaxY, p)) >= y; y++)
            for (short x = d.U8(Byte4(A.QuadrantMinX, p)); d.U8(Byte4(A.QuadrantMaxX, p)) >= x; x++)
            {
                if (d.U8(At(BattleFieldLayout.Grid, Int16Math.S(Int16Math.S(x * 26) + y))) / 8 != 4) continue;
                int slot = Int16Math.S(Int16Math.S(p * MarkerSlots) + si);
                d.Set(At(MarkerX, slot), unchecked((byte)x));
                d.Set(At(MarkerY, slot), unchecked((byte)y));
                si = Int16Math.S(si + 1);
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
        while (Running(d))
            foreach (var w in PassFrames(d, host)) yield return w;
        Emit(host, FieldEventKind.LastFrame);
        foreach (var w in Planting.Flip(d)) yield return w;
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
    public static IEnumerable<FieldWait> PassFrames(Dgroup d, ILineupHost host)
    {
        Emit(host, FieldEventKind.FlipPages);
        foreach (var w in Planting.Flip(d)) yield return w;
        Emit(host, FieldEventKind.RestoreObjects);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.ClearList);
        foreach (var w in host.PauseCheck(d)) yield return w;
        RobotLineupAi.Steer(d);
        host.ReadControls(d);
        ForPlayers(d, p =>
        {
            switch (d.U8(Byte4(L.RobotPhaseMode, p)))
            {
                case ModeMenu:
                    BlinkStep(d, host, BlinkPeriod);
                    if (d.U8(Byte4(ControlReader.FlagLeft, P(d))) != 0) StepOption(d, host, -1);
                    if (d.U8(Byte4(ControlReader.FlagRight, P(d))) != 0) StepOption(d, host, 1);
                    if (d.U8(Byte4(ControlReader.FlagFire, P(d))) != 0) TakeOption(d, host);
                    break;
                case ModePlacing:
                    if (d.U8(Byte4(ControlReader.FlagUp, P(d))) != 0) MovePointer(d, 0, -1);
                    if (d.U8(Byte4(ControlReader.FlagDown, P(d))) != 0) MovePointer(d, 0, 1);
                    if (d.U8(Byte4(ControlReader.FlagLeft, P(d))) != 0) MovePointer(d, -1, 0);
                    if (d.U8(Byte4(ControlReader.FlagRight, P(d))) != 0) MovePointer(d, 1, 0);
                    if (d.U8(Byte4(ControlReader.FlagFire, P(d))) != 0) Press(d, host);
                    break;
            }
        });
        Animate(d);
        Emit(host, FieldEventKind.RunList);
        Emit(host, FieldEventKind.DrawObjects);
    }

    /// <summary>
    /// 0535:027A(step) – option = DS:2E90[p] + step (signed byte); inside 0..3 it is shown (031E) and the move delay set to 0Fh.
    /// </summary>
    // [ORIGINAL] 0535:027A
    public static void StepOption(Dgroup d, ILineupOutput o, short step)
    {
        short p = P(d);
        sbyte option = unchecked((sbyte)(d.U8(Byte4(Option, p)) + step));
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
    public static void TakeOption(Dgroup d, ILineupOutput o)
    {
        short p = P(d);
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
    public static void ShowOption(Dgroup d, ILineupOutput o, byte option)
    {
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
    public static void MovePointer(Dgroup d, short dx, short dy)
    {
        short p = P(d);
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
    public static void Press(Dgroup d, ILineupOutput o)
    {
        short p = P(d);
        byte x = d.U8(Word4(A.PointerX, p)), y = d.U8(Word4(A.PointerY, p));
        byte v = (byte)(d.U8(At(BattleFieldLayout.Grid, Int16Math.S(x * 26 + y))) / 8);
        if (v == 1)
        {
            d.Set(Dword4(ControlReader.FireDelay, P(d)), LongFireDelay);
            d.Set(Byte4(L.RobotPhaseMode, P(d)), ModeMenu);
            return;
        }
        d.Set(Dword4(ControlReader.FireDelay, P(d)), ShortFireDelay);
        if (v is 5 or 6 || v >= 0x0D) return;
        var commands = new List<FieldCommand>();
        switch (d.U8(Byte4(Option, P(d))))
        {
            case 0:
                if (d.S16(Word4(L.Robot3016, P(d))) == 0 || v == 4) return;
                Refund(d, v);
                FieldCells.PlaceMarker(d, x, y, commands);
                Cells(o, commands);
                Decrement(d, L.Robot3016);
                Values(d, o, 0);
                return;
            case 1:
                if (d.S16(Word4(L.Robot40EC, P(d))) == 0) return;
                byte kind;
                if (v >= 7)
                {
                    kind = (byte)(v - 7 + 1);
                    if (kind > 5) return;
                }
                else
                {
                    Refund(d, v);
                    kind = 0;
                }
                FieldCells.PlaceKind(d, x, y, kind, commands);
                Cells(o, commands);
                Decrement(d, L.Robot40EC);
                Values(d, o, 1);
                return;
            case 2:
                if (d.S16(Word4(L.Robot33DC, P(d))) == 0 || v == 3) return;
                Refund(d, v);
                FieldCells.PlaceBlock(d, x, y, commands);
                Cells(o, commands);
                Decrement(d, L.Robot33DC);
                Values(d, o, 2);
                return;
        }
    }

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
    public static void BlinkStep(Dgroup d, ILineupOutput o, short period)
    {
        int at = Word4(Blink, P(d));
        short left = Add(d.S16(at), -1);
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
    public static void Animate(Dgroup d)
    {
        short timer = Add(d.S16(AnimationTimer), -1);
        d.Set(AnimationTimer, timer);
        if (timer != 0) return;
        short frame = Add(d.S16(AnimationFrame), 1);
        d.Set(AnimationFrame, frame);
        if (frame > 5) d.Set(AnimationFrame, (short)0);
        for (short si = 0; si <= 3; si++) d.Set(At(Planting.ObjectFrame, Object(si)), d.S16(AnimationFrame));
        d.Set(AnimationTimer, AnimationPasses);
    }
}
