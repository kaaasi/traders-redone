using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Robots.Purchase;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Traders.Presentation.Field;
using Traders.Presentation.Menus;
using Traders.Vga.Layers;
using PlantingFieldScene = Traders.Presentation.Field.FieldScene;
using S = Traders.Core.Robots.Purchase.RobotShopLayout;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Presentation.Robots;

/// <summary>
/// Drawing side of the robot purchase 1C68:00A5 (R10 lane kauf, part 3; finding docs/routines/1C68_000B_roboterphase.md): plays
/// the core's <see cref="PurchaseEvent"/>s in their order. The calls into the output layers shared with the planting phase
/// (picture, objects, palette, fades, pages, list, last frame) go through the field layer's output
/// (<see cref="PlantingFieldScene"/>, FieldScene.Output.cs), frame by frame in step with the core's retrace waits; the direct
/// blits of the shop animations append one entry to the command list; the twelve drawing routines of segment 1C68 (0B75, 0D8C,
/// 0DEA, 0E87, 0EF6, 0F41, 0FE9, 1061, 10A3, 10DC, 1372, 1422) are played here as the list entries they append, with the values
/// they read from the data segment at the moment the core reports them. No game state is changed; sound is not the scene's.
/// </summary>
public sealed class PurchaseShopScene
{
    private readonly GraphicsLayers _gfx;
    private readonly Dgroup _state;
    private readonly PlantingFieldScene _output;

    /// <param name="layers">Graphics layers (command list, pages, atlas, objects, palettes).</param>
    /// <param name="state">The core's data segment (read only).</param>
    /// <param name="pictures">Picture resources for 186C:0002.</param>
    public PurchaseShopScene(GraphicsLayers layers, Dgroup state, IPictureSource? pictures)
    {
        _gfx = layers;
        _state = state;
        _output = new PlantingFieldScene(layers, state) { Pictures = pictures };
    }

    public GraphicsLayers Layers => _gfx;

    /// <summary>True while a fade, flip or last frame still has retrace waits for later frames.</summary>
    public bool Presenting => _output.Presenting;

    /// <summary>
    /// Starts a new frame with the keys held in it: a presenting routine in progress runs on up to its next retrace wait. Call
    /// once per frame before the core processes the frame (see <see cref="PlantingFieldScene.NextFrame"/>).
    /// </summary>
    public void NextFrame(IReadOnlyCollection<byte> held) => _output.NextFrame(held);

    /// <summary>Runs a presenting routine in progress to its end (for a host that does not present frame by frame).</summary>
    public void Finish() => _output.Finish();

    private static ushort W(int v) => unchecked((ushort)v);

    /// <summary>Plays one output call of the purchase (a presenting routine still in progress is finished first).</summary>
    public void Apply(PurchaseEvent e)
    {
        var a = e.Args;
        switch (e.Call)
        {
            case PurchaseCall.LoadPicture: Shared(FieldEventKind.LoadImage, a); return;
            case PurchaseCall.ObjectBuffers: Shared(FieldEventKind.ObjectBuffers, a); return;
            case PurchaseCall.ObjectImage: Shared(FieldEventKind.ObjectImage, a); return;
            case PurchaseCall.ShowObject: Shared(FieldEventKind.ShowObject, a); return;
            case PurchaseCall.FadeOut: Shared(FieldEventKind.FadeOut, a); return;
            // [ORIGINAL] 21FD:026C ignores its argument: the loaded palette DS:5017 becomes the base palette
            case PurchaseCall.BasePalette: Shared(FieldEventKind.BasePalette, a); return;
            case PurchaseCall.FadeIn: Shared(FieldEventKind.FadeIn, a); return;
            case PurchaseCall.ClearList: Shared(FieldEventKind.ClearList, a); return;
            case PurchaseCall.RunList: Shared(FieldEventKind.RunList, a); return;
            case PurchaseCall.Flip: Shared(FieldEventKind.FlipPages, a); return;
            case PurchaseCall.RestoreObjects: Shared(FieldEventKind.RestoreObjects, a); return;
            case PurchaseCall.DrawObjects: Shared(FieldEventKind.DrawObjects, a); return;
            case PurchaseCall.LastFrame: Shared(FieldEventKind.LastFrame, a); return;
            case PurchaseCall.Sound: return; // the sound driver's
            case PurchaseCall.Pause: return; // 21FD:0245 waits in the core (FieldWait.Poll); it draws nothing
        }
        _output.Finish();
        switch (e.Call)
        {
            // [ORIGINAL] 21AF:0472 – all eight objects off
            case PurchaseCall.HideObjects: _gfx.HideAllObjects(); break;
            // [ORIGINAL] 0A96:0030 – atlas blit (sx, sy, w, h, x, y)
            case PurchaseCall.Blit: _gfx.AddBlit(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]), W(a[5])); break;
            // [ORIGINAL] 0A96:0311 – 8-pixel blit (sx, sy, h, x, y)
            case PurchaseCall.Blit8: _gfx.AddBlit8(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4])); break;
            // [ORIGINAL] 0A96:035F – 16-pixel blit (sx, sy, h, x, y)
            case PurchaseCall.Blit16: _gfx.AddBlit16(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4])); break;
            case PurchaseCall.DrawShop: DrawShop(e.Levels); break;
            case PurchaseCall.DrawTypeFrame: DrawTypeFrame(a[0], a[1]); break;
            case PurchaseCall.DrawType: DrawType(Player, a[0], a[1], a[2]); break;
            case PurchaseCall.DrawPart: DrawPart(RobotHelpers.PartPairAverage(_state, a[2]), a[0], a[1], a[2]); break;
            case PurchaseCall.DrawBudget: DrawBudget(Player); break;
            case PurchaseCall.DrawStock: DrawStock(Player); break;
            case PurchaseCall.DrawTypeText: DrawTypeText(Player); break;
            case PurchaseCall.ClearPanel: ClearPanel(Player); break;
            case PurchaseCall.DrawEmptyPanel: DrawEmptyPanel(Player); break;
            case PurchaseCall.DrawItemPanel: DrawItemPanel(Player); break;
            case PurchaseCall.DrawPartBar: DrawPartBar(Player, a[0]); break;
            case PurchaseCall.DrawPartBars: DrawPartBars(Player, a[0]); break;
            default: throw new ArgumentOutOfRangeException(nameof(e), e.Call, "unknown purchase call");
        }
    }

    /// <summary>Computing time of the drawing routines of 1C68 that the scene mirrors (#429): their own instructions.</summary>
    private void Charge(long instructions) => _gfx.Driver.Charge(instructions);

    private void Shared(FieldEventKind kind, short[] args) => _output.Apply(new FieldEvent(kind, args));

    /// <summary>DS:37AA, the player the drawing routines work for.</summary>
    private int Player => _state.S8(L.ActivePlayer);

    private short PanelX(int p) => _state.S16(Int16Math.U(S.PanelX + Int16Math.S(p << 1)));

    private short PanelY(int p) => _state.S16(Int16Math.U(S.PanelY + Int16Math.S(p << 1)));

    private ushort PanelColour(int p) => _state.U8(Int16Math.U(Traders.Core.Robots.Lineup.LineupLayout.PanelColour + p));

    /// <summary>A far text pointer of the core: its symbolic data segment is the layers' data segment.</summary>
    private ushort Segment(ushort segment) => segment == L.Segment ? _gfx.DataSegment : segment;

    private void Rect(int x, int y, int w, int h, int colour) => _gfx.AddFilledRect(W(x), W(y), W(w), W(h), W(colour));

    private void Frame(int x, int y, int w, int h, int colour) => _gfx.AddFrame(W(x), W(y), W(w), W(h), W(colour));

    /// <summary>
    /// [ORIGINAL] 1C68:0B75: list emptied; black rectangle (0, 7Bh) 140h × 4Dh; atlas (0, D0h) 140h × 30h at (0, 4Bh) and (0, 80h)
    /// 20h × 4Bh at (90h, 0); list executed. Then per player p (DS:37AA = 0…3) with the panel (x, y) = (DS:0888[p], DS:0890[p]): list
    /// emptied; frame (x, y) 90h × 4Bh colour 0Bh; rectangle (x + 1, y + 1) 8Eh × 49h in the panel colour DS:0864[p]; rectangle
    /// (x + 6, y + 3) 2Ah × 46h colour 0Bh and frame (x + 7, y + 2) colour 1; the parts 0E67 (0E87 for pairs 0…2 at (x + 8, y + 3));
    /// rectangle (x + 5Eh, y + 3) 2Ah × 29h colour 0Bh and frame (x + 5Fh, y + 2) colour 1; frame (x + 61h, y + 41h) 25h × 7 colour
    /// 0Bh and rectangle (x + 62h, y + 40h) colour 1; budget 0EF6; for k = 0…2: 0D8C(x + 35h, y + 18h·k + 7), 0DEA(x + 4Fh,
    /// y + 18h·k + 6, k), 1372(k); list executed. Last 0A96:0C3F(DS:082E). 16-bit sums. The levels of 0B02 that 0E87 reads with
    /// DS:37AA = p come from the core with the event (<see cref="PurchaseEvent.Levels"/>, index 3p + pair).
    /// </summary>
    // [ORIGINAL] 1C68:0B75 instruction count: 50 to the player loop, per player 3 for the loop test and 237 with the calls of the
    // list routines and of 0E67, 0EF6, 0D8C, 0DEA and 1372; 10 for the end with the last test. 1C68:0E67: 5, 2 per pair test
    // (four), 6 per pair with the call of 0E87, 3 for the return
    private void DrawShop(short[] levels)
    {
        Charge(50 + 4 * (3 + 237) + 10 + 4 * (5 + 4 * 2 + 3 * 6 + 3));
        _gfx.ClearList();
        Rect(0, 0x7B, 0x140, 0x4D, 0);
        _gfx.AddBlit(0, 0xD0, 0x140, 0x30, 0, 0x4B);
        _gfx.AddBlit(0, 0x80, 0x20, 0x4B, 0x90, 0);
        _gfx.ExecuteList();
        for (int p = 0; p < 4; p++)
        {
            short x = PanelX(p), y = PanelY(p);
            _gfx.ClearList();
            Frame(x, y, 0x90, 0x4B, 0x0B);
            Rect(x + 1, y + 1, 0x8E, 0x49, PanelColour(p));
            Rect(x + 6, y + 3, 0x2A, 0x46, 0x0B);
            Frame(x + 7, y + 2, 0x2A, 0x46, 1);
            // [ORIGINAL] 1C68:0E67(x, y): 0E87(x, y, pair) for pairs 0…2
            for (short pair = 0; pair <= 2; pair++) DrawPart(levels[p * 3 + pair], Int16Math.S(x + 8), Int16Math.S(y + 3), pair);
            Rect(x + 0x5E, y + 3, 0x2A, 0x29, 0x0B);
            Frame(x + 0x5F, y + 2, 0x2A, 0x29, 1);
            Frame(x + 0x61, y + 0x41, 0x25, 7, 0x0B);
            Rect(x + 0x62, y + 0x40, 0x25, 7, 1);
            DrawBudget(p);
            for (short k = 0; k <= 2; k++)
            {
                DrawTypeFrame(Int16Math.S(x + 0x35), Int16Math.S(y + Int16Math.S(k * 0x18) + 7));
                DrawType(p, Int16Math.S(x + 0x4F), Int16Math.S(y + Int16Math.S(k * 0x18) + 6), k);
                DrawPartBar(p, k);
            }
            _gfx.ExecuteList();
        }
        _gfx.CopyGamePage(DrawPage);
    }

    /// <summary>DS:082E of the layers: index of the page being drawn.</summary>
    private ushort DrawPage => (ushort)(_gfx.Ds[GraphicsLayers.DrawPageIndex] | _gfx.Ds[GraphicsLayers.DrawPageIndex + 1] << 8);

    /// <summary>
    /// [ORIGINAL] 1C68:0D8C(x, y): for i = 0, 1 rectangle (x − 1, y + 8i + 1) 1Ah × 5 colour 0Bh and frame (x, y + 8i) 1Ah × 5
    /// colour 1.
    /// </summary>
    private void DrawTypeFrame(short x, short y)
    {
        // [ORIGINAL] 1C68:0D8C instruction count: 5 + 3 loop tests of 2 + 2 passes of 36 + 3
        Charge(5 + 3 * 2 + 2 * 36 + 3);
        for (int i = 0; i <= 1; i++)
        {
            Rect(x - 1, y + (i << 3) + 1, 0x1A, 5, 0x0B);
            Frame(x, y + (i << 3), 0x1A, 5, 1);
        }
    }

    /// <summary>
    /// [ORIGINAL] 1C68:0DEA(x, y, n): rectangle (x, y) Fh × Fh in the panel colour of DS:37AA; the mask (n·32 + D0h, 44h) Fh × 7
    /// filled in colour 0Bh at (x, y), the mask (n·32 + E0h, 44h) at (x, y + 8) (0A96:01AA).
    /// </summary>
    private void DrawType(int p, short x, short y, short n)
    {
        // [ORIGINAL] 1C68:0DEA instruction count: 60 (straight-line)
        Charge(60);
        Rect(x, y, 0xF, 0xF, PanelColour(p));
        _gfx.AddMaskFill(W((n << 5) + 0xD0), 0x44, 0xF, 7, W(x), W(y), 0x0B);
        _gfx.AddMaskFill(W((n << 5) + 0xE0), 0x44, 0xF, 7, W(x), W(y + 8), 0x0B);
    }

    /// <summary>
    /// [ORIGINAL] 1C68:0E87(x, y, pair) with level = 0B02(pair) of the player DS:37AA: five 8-pixel blits 0A96:02D6 from atlas
    /// (DS:0E74[level], DS:0E82[pair]) with height DS:0EAA[pair] at (x, y + DS:0EA7[pair]); for level 0 also 0A96:0311 from
    /// (100h, A0h) at (x + 20h, y + DS:0EA7[pair]).
    /// </summary>
    private void DrawPart(short level, short x, short y, short pair)
    {
        // [ORIGINAL] 1C68:0E87 instruction count: 29 with 0B02 (38), + 17 for level 0, 4 at the end
        Charge(29 + Traders.Core.Robots.Shared.RobotHelpers.PartPairAverageCost + (level == 0 ? 17 : 0) + 4);
        ushort dy = W(y + _state.U8(Int16Math.U(S.PartOffsetY + pair)));
        ushort h = _state.U8(Int16Math.U(S.PartHeight + pair));
        _gfx.AddBlit40(_state.U16(Int16Math.U(S.PartSourceX + Int16Math.S(level << 1))), _state.U8(Int16Math.U(S.PartSourceY + pair)),
            h, W(x), dy);
        if (level == 0) _gfx.AddBlit8(0x100, 0xA0, h, W(x + 0x20), dy);
    }

    /// <summary>[ORIGINAL] 1C68:0EF6: budget DS:4BF4[p] with "$" (0A96:05FB) at (x + 63h, y + 45h), 5 digits, colour 0Bh, shadow 1.</summary>
    private void DrawBudget(int p)
    {
        // [ORIGINAL] 1C68:0EF6 instruction count: 33 (straight-line)
        Charge(33);
        int at = Int16Math.U(L.RobotBudget + Int16Math.S(p << 2));
        _gfx.AddAmount(W(PanelX(p) + 0x63), W(PanelY(p) + 0x45), _state.U32(at), 5, 0x0B, 1);
    }

    /// <summary>
    /// [ORIGINAL] 1C68:0F41: number (0A96:057A) of the word DS:48A4[16p + 2·item] (item = signed DS:44C2[p]) at (x + 68h, y + 35h),
    /// 3 digits, colour 0Bh, shadow the panel colour.
    /// </summary>
    private void DrawStock(int p)
    {
        // [ORIGINAL] 1C68:0F41 instruction count: 46 (straight-line)
        Charge(46);
        int bx = Int16Math.U(Int16Math.S(p << 4) + Int16Math.S(_state.S8(Int16Math.U(L.RobotItem + p)) << 1));
        _gfx.AddNumber(W(PanelX(p) + 0x68), W(PanelY(p) + 0x35), _state.U16(Int16Math.U(L.RobotStock + bx)), 3, 0x0B,
            PanelColour(p));
    }

    /// <summary>[ORIGINAL] 1C68:0FA3: text (0A96:0525) far DS:3B58 at (x + 63h, y + 35h), colour 0Bh, shadow the panel colour.</summary>
    private void DrawItemZeroText(int p)
    {
        // [ORIGINAL] 1C68:0FA3 instruction count: 30 (straight-line)
        Charge(30);
        _gfx.AddText(W(PanelX(p) + 0x63), W(PanelY(p) + 0x35), _state.U16(S.ItemZeroText), Segment(_state.U16(S.ItemZeroText + 2)),
            0x0B, PanelColour(p));
    }

    /// <summary>
    /// [ORIGINAL] 1C68:0FE9: text (0A96:0525) of the type DS:2F01[p] (signed; −1: DS:0F1B, otherwise far DS:0EAD[type]) at
    /// (x + 68h, y + 35h), colour 0Bh, shadow the panel colour.
    /// </summary>
    private void DrawTypeText(int p)
    {
        int type = _state.S8(Int16Math.U(L.RobotType + p));
        // [ORIGINAL] 1C68:0FE9 instruction count: 12 + 3 (no type) or 5, + 32
        Charge(12 + (type == -1 ? 3 : 5) + 32);
        ushort offset, segment;
        if (type == -1)
        {
            offset = S.NoTypeText;
            segment = _gfx.DataSegment;
        }
        else
        {
            int at = Int16Math.U(S.TypeText + Int16Math.S(type << 2));
            offset = _state.U16(at);
            segment = Segment(_state.U16(Int16Math.U(at + 2)));
        }
        _gfx.AddText(W(PanelX(p) + 0x68), W(PanelY(p) + 0x35), offset, segment, 0x0B, PanelColour(p));
    }

    /// <summary>[ORIGINAL] 1C68:1061: rectangle (x + 5Eh, y + 2Ch) 2Eh × 14h in the panel colour.</summary>
    // [ORIGINAL] 1C68:1061 instruction count: 30 (straight-line)
    private void ClearPanel(int p)
    {
        Charge(30);
        Rect(PanelX(p) + 0x5E, PanelY(p) + 0x2C, 0x2E, 0x14, PanelColour(p));
    }

    /// <summary>[ORIGINAL] 1C68:10A3: rectangle (x + 60h, y + 3) 28h × 27h colour 0Bh.</summary>
    // [ORIGINAL] 1C68:10A3 instruction count: 26 (straight-line)
    private void DrawEmptyPanel(int p)
    {
        Charge(26);
        Rect(PanelX(p) + 0x60, PanelY(p) + 3, 0x28, 0x27, 0x0B);
    }

    /// <summary>
    /// [ORIGINAL] 1C68:10DC with item = DS:44C2[p] (unsigned). Item &lt; 0Ch: its text (0: 0FA3, &lt; 8: 0F41, else 0FE9), the
    /// picture as 0A96:03AD from (DS:0EBD[item], DS:0ED5[item]) height 18h at (x + 60h, y + 0Dh) and 0A96:0311 from x + 20h at
    /// (x + 80h, y + 0Dh). Otherwise t = 0 (&lt; 13h), 1 (&lt; 1Ah) or 2, r = (item − 12) mod 7 (signed idiv): 03AD from
    /// (DS:0E74[r], DS:0E82[t]) and 0311 from x + 20h, for r = 0 from (100h, A0h); for t = 2 a rectangle (x + 60h, y + 21h) 28h × 4
    /// colour 0Bh; 0DEA(x + 7Bh, y + 2Eh, t); 1422(item − 12). Last the price 129F.
    /// </summary>
    private void DrawItemPanel(int p)
    {
        byte item = _state.U8(Int16Math.U(L.RobotItem + p));
        short x = PanelX(p), y = PanelY(p);
        ushort dx = W(x + 0x60), dx8 = W(x + 0x80), dy = W(y + 0x0D);
        // [ORIGINAL] 1C68:10DC instruction count: 22; item < 0Ch: 2 + 3 (item 0), 2 + 3 (stock) or 2 + 2 (type), then 45;
        // parts: 1 + 2 + 2 (t = 0), 2 + 2 (1) or 2 + 1 (2), 27, 20 (r ≠ 0) or 14, 2 (+ 14 for t = 2), 16; 6 at the end
        Charge(22 + 6);
        if (item < 0x0C)
        {
            Charge(2 + (item == 0 ? 3 : 2 + (item < 8 ? 3 : 2)) + 45);
            if (item == 0) DrawItemZeroText(p);
            else if (item < 8) DrawStock(p);
            else DrawTypeText(p);
            ushort sx = _state.U16(Int16Math.U(S.ItemSourceX + (item << 1)));
            ushort sy = _state.U8(Int16Math.U(S.ItemSourceY + item));
            _gfx.AddBlit32(sx, sy, 0x18, dx, dy);
            _gfx.AddBlit8(W(sx + 0x20), sy, 0x18, dx8, dy);
        }
        else
        {
            short t = item < 0x13 ? (short)0 : item < 0x1A ? (short)1 : (short)2;
            short n = Int16Math.S(item + 0xFFF4);
            short r = Int16Math.S(n % 7);
            Charge(1 + 2 + (t == 0 ? 2 : t == 1 ? 4 : 3) + 27 + (r != 0 ? 20 : 14) + 2 + (t == 2 ? 14 : 0) + 16);
            ushort sx = _state.U16(Int16Math.U(S.PartSourceX + Int16Math.S(r << 1)));
            ushort sy = _state.U8(Int16Math.U(S.PartSourceY + t));
            _gfx.AddBlit32(sx, sy, 0x18, dx, dy);
            if (r != 0) _gfx.AddBlit8(W(sx + 0x20), sy, 0x18, dx8, dy);
            else _gfx.AddBlit8(0x100, 0xA0, 0x18, dx8, dy);
            if (t == 2) Rect(x + 0x60, y + 0x21, 0x28, 4, 0x0B);
            DrawType(p, Int16Math.S(x + 0x7B), Int16Math.S(y + 0x2E), t);
            DrawPartBars(p, n);
        }
        DrawPrice(p);
    }

    /// <summary>
    /// [ORIGINAL] 1C68:129F: price DS:3CBC[p] (dword); colour 6 when the budget DS:4BF4[p] is at least the price (signed 32-bit),
    /// else 8; "$" number (0A96:05FB) of |low word| (signed, sign-extended) at (x + 64h, y + 8), 5 digits, shadow 0Bh; for a
    /// negative high word also the text DS:0F1F at (x + 6Ah, y + 8).
    /// </summary>
    private void DrawPrice(int p)
    {
        int pp = Int16Math.S(p << 2);
        int price = _state.S32(Int16Math.U(L.RobotPrice + pp));
        short low = unchecked((short)price), high = unchecked((short)(price >> 16));
        short shown = low < 0 ? Int16Math.S(-low) : low;
        int budget = _state.S32(Int16Math.U(L.RobotBudget + pp));
        ushort colour = budget >= price ? (ushort)6 : (ushort)8;
        // [ORIGINAL] 1C68:129F instruction count: 18 (+ 3 for a negative low word), 9, the colour test 1 (high words less),
        // 3 (greater) or 4/5 (equal, low words less/not), 28, then 0 (high word > 0), 1 + 22 (< 0) or 1 + 2 (0), 5
        short budgetHigh = unchecked((short)(budget >> 16));
        long colourTest = budgetHigh < high ? 1 : budgetHigh > high ? 3 : (ushort)budget < (ushort)price ? 4 : 5;
        Charge(18 + (low < 0 ? 3 : 0) + 9 + colourTest + 28 + (high > 0 ? 0 : high < 0 ? 1 + 22 : 1 + 2) + 5);
        short x = PanelX(p), y = PanelY(p);
        _gfx.AddAmount(W(x + 0x64), W(y + 8), unchecked((uint)(int)shown), 5, colour, 0x0B);
        if (high < 0) _gfx.AddText(W(x + 0x6A), W(y + 8), S.NegativePriceText, _gfx.DataSegment, colour, 0x0B);
    }

    /// <summary>
    /// [ORIGINAL] 1C68:1372(pair): at x = DS:0888[p] + 36h, y = DS:0890[p] + 18h·pair + 8 for both bytes h = 0, 1 of the pair: bar
    /// 18h × 3 colour 1, then, if v = DS:43CE[6p + 2·pair + h] / 10 · 4 &gt; 0, v × 3 in colour DS:0E6C[2·pair + h]; y + 8 per byte.
    /// </summary>
    private void DrawPartBar(int p, short pair)
    {
        short x = Int16Math.S(PanelX(p) + 0x36);
        short y = Int16Math.S(PanelY(p) + Int16Math.S(pair * 0x18) + 8);
        // [ORIGINAL] 1C68:1372 instruction count: 27 + 2, per byte 28 (+ 12 for a bar) + 4 + 2, 5 at the end
        Charge(27 + 2 + 5);
        for (int h = 0; h < 2; h++)
        {
            int bx = Int16Math.U(Int16Math.S(pair << 1) + h + Int16Math.S(p * 6));
            short v = Int16Math.S(_state.U8(Int16Math.U(L.RobotParts + bx)) / 10 << 2);
            Charge(28 + (v > 0 ? 12 : 0) + 4 + 2);
            Rect(x, y, 0x18, 3, 1);
            if (v > 0) Rect(x, y, v, 3, _state.U8(Int16Math.U(S.PartBarColour + Int16Math.S(pair << 1) + h)));
            y = Int16Math.S(y + 8);
        }
    }

    /// <summary>
    /// [ORIGINAL] 1C68:1422(n): at x = DS:0888[p] + 62h, y = DS:0890[p] + 30h for h = 0, 1: bar 18h × 3 colour 1, then, if
    /// v = (n mod 7)·4 &gt; 0 (signed idiv), v × 3 in colour DS:0E6C[2·(n / 7) + h]; y + 8 per bar.
    /// </summary>
    private void DrawPartBars(int p, short n)
    {
        short x = Int16Math.S(PanelX(p) + 0x62);
        short y = Int16Math.S(PanelY(p) + 0x30);
        short v = Int16Math.S((n % 7) << 2);
        // [ORIGINAL] 1C68:1422 instruction count: 28 + 2, per bar 12 (+ 16 for v > 0) + 4 + 2, 5 at the end
        Charge(28 + 2 + 5 + 2 * (12 + (v > 0 ? 16 : 0) + 4 + 2));
        for (int h = 0; h < 2; h++)
        {
            Rect(x, y, 0x18, 3, 1);
            if (v > 0) Rect(x, y, v, 3, _state.U8(Int16Math.U(S.PartBarColour + Int16Math.S((n / 7) << 1) + h)));
            y = Int16Math.S(y + 8);
        }
    }
}
