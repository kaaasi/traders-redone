using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.Vga.Layers;
using BattleFieldScene = Traders.Presentation.Robots.FieldScene;
using LineupScene = Traders.Presentation.Robots.LineupScene;
using S = Traders.Core.Robots.Purchase.RobotShopLayout;

namespace Traders.Presentation.Robots.Combat;

/// <summary>
/// Drawing side of the robot battle 0EDE:0009 and its follow-up (R11 lane kampf, part 2; finding docs/routines/0EDE_0009_kampf.md).
/// The core hands its requests over in the original's order: the shared ones (<see cref="FieldEvent"/>: list, pages, objects,
/// palette, last frame) are played frame by frame by the output side of the field layer exactly as in the lineup
/// (<see cref="LineupScene"/>), the panel routines of segment 0535 it calls as <see cref="LineupEvent"/>s, and its own
/// (<see cref="CombatEvent"/>): the fades 21FD:03B4/0353 and the palette step 21FD:03EB as frame-stepped routines, and the
/// command lists of the battle routines (lanes zug and treffer, the field animation 1E7E:0BCA) as entries of the command list
/// of the graphics layers. No game state is changed and nothing is drawn at random; the sound requests in the lists are the
/// sound control's (<see cref="Traders.Core.Phases.SoundRequests"/>), not the scene's.
/// </summary>
public sealed class CombatScene
{
    private readonly GraphicsLayers _gfx;
    private readonly Dgroup _state;
    private readonly LineupScene _output;
    private readonly BattleFieldScene _cells;
    private IEnumerator<int>? _pending;

    /// <param name="layers">Graphics layers (command list, pages, atlas, objects, palettes).</param>
    /// <param name="state">The core's data segment (read only).</param>
    public CombatScene(GraphicsLayers layers, Dgroup state)
    {
        _gfx = layers;
        _state = state;
        _output = new LineupScene(layers, state);
        _cells = new BattleFieldScene(layers);
    }

    public GraphicsLayers Layers => _gfx;

    /// <summary>True while a fade, palette step, flip or last frame still has retrace waits for later frames.</summary>
    public bool Presenting => _pending is not null || _output.Presenting;

    /// <summary>
    /// Starts a new frame with the keys held in it: a presenting routine in progress runs on up to its next retrace wait. Call
    /// once per frame before the core processes the frame.
    /// </summary>
    public void NextFrame(IReadOnlyCollection<byte> held)
    {
        _output.NextFrame(held);
        Step();
    }

    /// <summary>Runs a presenting routine in progress to its end (for a host that does not present frame by frame).</summary>
    public void Finish()
    {
        _output.Finish();
        while (_pending is not null) Step();
    }

    private void Step()
    {
        if (_pending is not null && !_pending.MoveNext())
        {
            _pending.Dispose();
            _pending = null;
        }
    }

    private void Present(IEnumerable<int> steps)
    {
        _pending = steps.GetEnumerator();
        Step();
    }

    private static ushort W(short v) => unchecked((ushort)v);

    /// <summary>Plays a shared request (list, pages, objects, palette, waits) through the field layer's output.</summary>
    public void Apply(FieldEvent e)
    {
        Finish();
        _output.Apply(e);
    }

    /// <summary>Plays a drawing request of the panel routines of segment 0535 (as the lineup scene).</summary>
    public void Apply(LineupEvent e)
    {
        Finish();
        _output.Apply(e);
    }

    /// <summary>Plays a request of the battle: a fade or palette step, or a command list in its order.</summary>
    public void Apply(CombatEvent e)
    {
        Finish();
        var a = e.Args;
        switch (e.Kind)
        {
            // [ORIGINAL] 21FD:03B4(rgb12) – eight stages 03EB and 0185(2), blend colour 04DA, 21AF:04CD
            case CombatEventKind.FadeOut: Present(_gfx.FadeOutFastSteps(W(a[0]))); break;
            // [ORIGINAL] 21FD:0353 – eight stages 03EB(DS:10D8) and 0185(1)
            case CombatEventKind.FadeIn: Present(_gfx.FadeInFastSteps()); break;
            case CombatEventKind.PaletteStep: Present(PaletteStepSteps(W(a[0]), W(a[1]))); break;
            case CombatEventKind.Commands:
                foreach (var c in e.Commands!) Apply(c);
                break;
            case CombatEventKind.Hits:
                foreach (var h in e.Hits!) Apply(h);
                break;
            case CombatEventKind.Cells: _cells.Play(e.Cells!); break;
            default: throw new ArgumentOutOfRangeException(nameof(e), e.Kind, "unknown battle request");
        }
    }

    /// <summary>
    /// [ORIGINAL] 21FD:03EB(rgb12, steps) as steps: the working palette, then on VGA (DS:090E = 1) 2295:00C5 – retrace wait, then
    /// the DAC. <see cref="GraphicsLayers.Blend"/> does both at once (its retrace wait is counted there); the DAC values become
    /// visible only after that retrace, so they are held back until the next frame.
    /// </summary>
    private IEnumerable<int> PaletteStepSteps(ushort rgb12, ushort steps)
    {
        var dac = _gfx.Dac.Registers;
        bool vga = (_gfx.Ds[GraphicsLayers.CardMode] | _gfx.Ds[GraphicsLayers.CardMode + 1] << 8) == 1;
        var before = (byte[])dac.Clone();
        _gfx.Blend(rgb12, steps);
        if (!vga) yield break;
        var after = (byte[])dac.Clone();
        before.CopyTo(dac, 0);
        yield return 0;
        after.CopyTo(dac, 0);
    }

    /// <summary>One request of a battle helper or of lane zug (<see cref="CombatCommand"/>).</summary>
    public void Apply(CombatCommand c)
    {
        switch (c.Kind)
        {
            // [ORIGINAL] 0A96:04D7 – filled rectangle
            case CombatCommandKind.FillRect: _gfx.AddFilledRect(c.A, c.B, c.C, c.D, c.E); break;
            // [ORIGINAL] 0A96:013B – masked blit
            case CombatCommandKind.MaskedBlit: _gfx.AddMaskedBlit(c.A, c.B, c.C, c.D, c.E, c.F, c.G, c.H); break;
            // [ORIGINAL] 0A96:0311 – 8-pixel-wide blit
            case CombatCommandKind.Blit8: _gfx.AddBlit8(c.A, c.B, c.C, c.D, c.E); break;
            // [ORIGINAL] 23CD:06DE, 0A96:03FB – the pixel of the draw page read now; only on colour C a pixel of colour D
            // [ORIGINAL] 0EDE:1FC3 instruction count of the colour branch after the read (#429): 5 with the call of 0A96:03FB, 1 after
            // it (the core counts the spark up to the colour test)
            case CombatCommandKind.PixelIfColour:
                if (_gfx.Driver.GetPixel(c.A, c.B) == c.C)
                {
                    _gfx.Driver.Charge(5 + 1);
                    _gfx.AddPixel(c.A, c.B, c.D);
                }
                break;
            case CombatCommandKind.PartBar: PartBar((short)c.D, (short)c.A, (short)c.B, (short)c.C); break;
            // [ORIGINAL] 0A96:0481 – rectangle outline
            case CombatCommandKind.Frame: _gfx.AddFrame(c.A, c.B, c.C, c.D, c.E); break;
            // [ORIGINAL] 0A96:057A – number (low word, high word)
            case CombatCommandKind.Number: _gfx.AddNumber(c.A, c.B, (uint)(c.C | c.D << 16), c.E, c.F, c.G); break;
            // [ORIGINAL] 0A69:0090 – text centred in a width
            case CombatCommandKind.Text: _gfx.AddCenteredText(c.A, c.B, c.C, c.D, c.E, c.F, c.G); break;
            // [ORIGINAL] 21AF:0412 – the layers' copy of the object (frame, restore records, active)
            case CombatCommandKind.ShowObject: _gfx.ShowObject(c.A, c.B); break;
            case CombatCommandKind.Sound: break; // the sound control's
            default: throw new ArgumentOutOfRangeException(nameof(c), c.Kind, "unknown battle command");
        }
    }

    /// <summary>One request of the shot, hit and explosion routines of lane treffer (<see cref="HitCommand"/>).</summary>
    public void Apply(HitCommand h)
    {
        switch (h.Kind)
        {
            case HitCommandKind.Sound: break; // the sound control's
            // [ORIGINAL] 0A96:04D7 – filled rectangle
            case HitCommandKind.FillRect: _gfx.AddFilledRect(h.A, h.B, h.C, h.D, h.E); break;
            // [ORIGINAL] 0A96:0311 – 8-pixel-wide blit
            case HitCommandKind.Blit8: _gfx.AddBlit8(h.A, h.B, h.C, h.D, h.E); break;
            // [ORIGINAL] 0A96:013B – masked blit
            case HitCommandKind.MaskedBlit: _gfx.AddMaskedBlit(h.A, h.B, h.C, h.D, h.E, h.F, h.G, h.H); break;
            // [ORIGINAL] 0A69:0090 – text centred in a width (seven arguments in call order)
            case HitCommandKind.Text: _gfx.AddCenteredText(h.A, h.B, h.C, h.D, h.E, h.F, h.G); break;
            // [ORIGINAL] 0A96:0525 – text
            case HitCommandKind.CellText: _gfx.AddText(h.A, h.B, h.C, h.D, h.E, h.F); break;
            // [ORIGINAL] 0A96:057A – number
            case HitCommandKind.Number: _gfx.AddNumber(h.A, h.B, (uint)(h.C | h.D << 16), h.E, h.F, h.G); break;
            // [ORIGINAL] 0A96:05FB – number with a leading "$"
            case HitCommandKind.Money: _gfx.AddAmount(h.A, h.B, (uint)(h.C | h.D << 16), h.E, h.F, h.G); break;
            default: throw new ArgumentOutOfRangeException(nameof(h), h.Kind, "unknown hit command");
        }
    }

    /// <summary>
    /// [ORIGINAL] 1C68:0E87(x, y, pair) with the level 1C68:0B02(pair) the core read at the call: five 8-pixel blits 0A96:02D6
    /// from atlas (DS:0E74[level], DS:0E82[pair]) with height DS:0EAA[pair] at (x, y + DS:0EA7[pair]); for level 0 also
    /// 0A96:0311 from (100h, A0h) at (x + 20h, y + DS:0EA7[pair]) (as the purchase scene).
    /// </summary>
    private void PartBar(short level, short x, short y, short pair)
    {
        ushort dy = W(Int16Math.S(y + _state.U8(Int16Math.U(S.PartOffsetY + pair))));
        ushort h = _state.U8(Int16Math.U(S.PartHeight + pair));
        _gfx.AddBlit40(_state.U16(Int16Math.U(S.PartSourceX + Int16Math.S(level << 1))), _state.U8(Int16Math.U(S.PartSourceY + pair)),
            h, W(x), dy);
        if (level == 0) _gfx.AddBlit8(0x100, 0xA0, h, W(Int16Math.S(x + 0x20)), dy);
    }
}
