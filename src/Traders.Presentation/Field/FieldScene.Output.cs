using Traders.Core.Field;
using Traders.Core.Menus;
using Traders.Core.State;
using Traders.Presentation.Menus;
using Traders.Vga;
using Traders.Vga.Layers;

namespace Traders.Presentation.Field;

/// <summary>
/// The output side of the planting phase 0609:0004 (finding docs/routines/0609_0C73_anbauszene.md, section "Ausgabe"): the
/// requests of the core to the output layers – picture load, objects, palettes and fades, pages, list execution and the
/// retrace waits of 21FD:0185 – played through the graphics layers frame by frame. A routine that waits for retraces
/// (fade, flip, 21FD:060D, 21FD:0665, 21FD:0185) runs up to its next retrace wait per frame (<see cref="NextFrame"/>), in
/// step with the core's <see cref="FieldWait.Retrace"/> frames, so the work after each retrace lands in the frame after it.
/// The core's fields of the object records (DS:330C: +0, +2, +14h, +16h, +18h; #103 P3-4) and the key table are mirrored
/// into the layers' data segment image before they are read; the core's data segment is never written.
/// </summary>
public sealed partial class FieldScene
{
    private const int ObjectCoreFields = 5;

    private IEnumerator<int>? _pending;

    /// <summary>Picture resources for 186C:0002 (event <see cref="FieldEventKind.LoadImage"/>).</summary>
    public IPictureSource? Pictures { get; init; }

    /// <summary>True while a fade, flip or wait still has retrace waits for later frames.</summary>
    public bool Presenting => _pending is not null;

    /// <summary>
    /// Starts a new frame with the keys held in it (the key table the core gets for the frame): a presenting routine in
    /// progress runs on up to its next retrace wait. Call once per frame before the core processes the frame.
    /// </summary>
    public void NextFrame(IReadOnlyCollection<byte> held)
    {
        MirrorKeys(held);
        Step();
    }

    /// <summary>Runs a presenting routine in progress to its end (for a host that does not present frame by frame).</summary>
    public void Finish()
    {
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

    /// <summary>Starts a frame-stepped routine and runs it up to its first retrace wait (or to its end).</summary>
    private void Present(IEnumerable<int> steps)
    {
        _pending = steps.GetEnumerator();
        Step();
    }

    /// <summary>Plays a request of the output layers; false for the drawing requests and sound.</summary>
    private bool ApplyOutput(FieldEvent e)
    {
        var a = e.Args;
        switch (e.Kind)
        {
            case FieldEventKind.LoadImage: LoadPicture(a[0]); break;
            case FieldEventKind.InitObjects: _gfx.InitializeObjects(); break;
            case FieldEventKind.ResetObjectRestore: _gfx.InvalidateAllRestoreRecords(); break;
            case FieldEventKind.ObjectBuffers: _gfx.SetObjectSaveBuffers(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4])); break;
            case FieldEventKind.ObjectImage: _gfx.SetObjectImage(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]), W(a[5])); break;
            case FieldEventKind.ShowObject: _gfx.ShowObject(W(a[0]), W(a[1])); break;
            case FieldEventKind.FadeOut: Present(FadeOutSteps(W(a[0]))); break;
            case FieldEventKind.BasePalette: _gfx.CopyLoadedToBase(); break;
            case FieldEventKind.PaletteColour: _gfx.SetBaseColor(W(a[0]), W(a[1])); break;
            case FieldEventKind.FadeIn: Present(_gfx.FadeInSteps()); break;
            case FieldEventKind.ClearList: _gfx.ClearList(); break;
            case FieldEventKind.RunList: _gfx.ExecuteList(); break;
            case FieldEventKind.ShowPage: _gfx.CopyGamePage(DrawPage); break;
            case FieldEventKind.ListOnBothPages: Present(ListOnBothPagesSteps()); break;
            case FieldEventKind.FlipPages: Present(_gfx.FlipPagesSteps()); break;
            case FieldEventKind.RestoreObjects: RestoreObjects(); break;
            case FieldEventKind.DrawObjects: DrawObjects(); break;
            case FieldEventKind.Delay: Present(RetraceSteps(a[0], a[1])); break;
            case FieldEventKind.LastFrame: Present(LastFrameSteps()); break;
            case FieldEventKind.DrawStatus: Present(StatusSteps()); break;
            case FieldEventKind.Sound: break; // the sound driver's
            default: return false;
        }
        return true;
    }

    /// <summary>DS:082E of the layers: index of the page being drawn (21FD:051F).</summary>
    private ushort DrawPage => (ushort)(_gfx.Ds[GraphicsLayers.DrawPageIndex] | _gfx.Ds[GraphicsLayers.DrawPageIndex + 1] << 8);

    /// <summary>[ORIGINAL] 0D73:00D3 as a step: one retrace wait, then the frame ends.</summary>
    private IEnumerable<int> Retrace()
    {
        _gfx.WaitRetrace();
        yield return 0;
    }

    /// <summary>[ORIGINAL] 21FD:0185(n): n retraces, n a long (low, high); none when n ≤ 0 (signed high word).</summary>
    private IEnumerable<int> RetraceSteps(short low, short high) => _gfx.WaitRetracesSteps(low, high);

    /// <summary>
    /// [ORIGINAL] 21FD:037D(rgb12) as steps: eight stages 0…7, each 21FD:03EB (working palette, on VGA 2295:00C5: retrace
    /// wait, then the DAC) and 21FD:0185(4); then the blend colour 21FD:04DA and 21AF:04CD. <see cref="GraphicsLayers.Blend"/>
    /// does 03EB at once (its retrace wait is counted there); the DAC values it writes become visible only after that retrace,
    /// so the registers are held back until the next frame.
    /// </summary>
    private IEnumerable<int> FadeOutSteps(ushort rgb12)
    {
        var dac = _gfx.Dac.Registers;
        bool vga = (_gfx.Ds[GraphicsLayers.CardMode] | _gfx.Ds[GraphicsLayers.CardMode + 1] << 8) == 1; // DS:090E
        // [ORIGINAL] 21FD:037D instruction count: 5 + 2 for the loop, per stage 3 + 03EB + 8 + 0185(4) + 3 + 2, then 2 + 04DA
        // + 2 + 21AF:04CD + 3
        _gfx.Driver.Charge(5 + 2);
        for (ushort n = 0; n <= 7; n++)
        {
            var before = (byte[])dac.Clone();
            _gfx.Driver.Charge(3);
            _gfx.Blend(rgb12, n);
            if (vga)
            {
                var after = (byte[])dac.Clone();
                before.CopyTo(dac, 0);
                yield return 0;
                after.CopyTo(dac, 0);
            }
            _gfx.Driver.Charge(8);
            foreach (int s in RetraceSteps(4, 0)) yield return s;
            _gfx.Driver.Charge(3 + 2);
        }
        _gfx.Driver.Charge(2);
        _gfx.SetBlendColor(rgb12);
        _gfx.Driver.Charge(2);
        _gfx.InvalidateAllRestoreRecords();
        _gfx.Driver.Charge(3);
    }

    /// <summary>
    /// [ORIGINAL] 0609:0204 as steps (the whole call, event <see cref="FieldEventKind.DrawStatus"/>): the status lines
    /// (<see cref="Status"/>), then 21FD:060D. In the second round (DS:1582 = 1, 0609:0080 from 1F63:0B03) the free-field
    /// notice comes first (<see cref="NoticeSteps"/>) and the lines are the empty interior.
    /// </summary>
    private IEnumerable<int> StatusSteps()
    {
        if (_state.U8(Planting.NoTime) == 1)
            foreach (int s in NoticeSteps()) yield return s;
        Status();
        foreach (int s in ListOnBothPagesSteps()) yield return s;
    }

    /// <summary>
    /// [ORIGINAL] 0609:0204 with DS:1582 = 1, up to its 0A96:001B: font 1 (21FD:05DB), 0A69:0288(0, 1Bh, 140h, DS:37E0, 2, 9, 5)
    /// – per line 0243 at 1Bh + i·([34A4] + [34A4]/5), centred, per character 01AD: DS:0140, list emptied, text, 21FD:060D, the key
    /// click 21A7:0054(1, 16h) except for blanks (<see cref="GraphicsLayers.Effects"/>), 21FD:0245, 21FD:0185(5) –, font 0 and
    /// 21FD:0185(50).
    /// </summary>
    private IEnumerable<int> NoticeSteps()
    {
        Font(1);
        for (short i = 0; i < 2; i++)
        {
            short height = (short)LayerU16(GraphicsLayers.FontLineHeight);
            ushort y = W(0x1B + (short)(height + height / 5) * i);
            ushort at = W(Planting.SecondRoundLines + (i << 2));
            ushort offset = U16(at), segment = U16(at + 2);
            if (offset == 0 && segment == 0) continue;
            if (segment == DgroupLayout.Segment) segment = _gfx.DataSegment;
            int length = Length(segment, offset);
            ushort x = W(1 + (W(0x140 - length * (short)LayerU16(GraphicsLayers.FontAdvance)) >> 1));
            for (ushort k = 0; Length(segment, offset) > k; k++)
            {
                _gfx.Ds[GraphicsLayers.TypewriterChar] = ReadFar(segment, W(offset + k));
                _gfx.ClearList();
                _gfx.AddText(W(x + k * (short)LayerU16(GraphicsLayers.FontAdvance)), y, GraphicsLayers.TypewriterChar,
                    _gfx.DataSegment, 9, 0xFFFF);
                foreach (int s in ListOnBothPagesSteps()) yield return s;
                if (_gfx.Ds[GraphicsLayers.TypewriterChar] != (byte)' ') _gfx.Effects?.PlaySound(1, 0x16);
                foreach (int s in PauseSteps()) yield return s;
                foreach (int s in RetraceSteps(5, 0)) yield return s;
            }
        }
        Font(0);
        foreach (int s in RetraceSteps(50, 0)) yield return s;
    }

    /// <summary>
    /// [ORIGINAL] 21FD:05DB(font): driver font (23CD:05B6), DS:3CA8 = advance B[10DA + font], DS:34A4 = line height
    /// B[10DD + font], text shadow 0A96:000A(advance, height).
    /// </summary>
    private void Font(int font)
    {
        _gfx.Driver.Font = (ushort)font;
        ushort advance = _gfx.Ds[0x10DA + font], height = _gfx.Ds[0x10DD + font];
        SetLayerU16(GraphicsLayers.FontAdvance, advance);
        SetLayerU16(GraphicsLayers.FontLineHeight, height);
        _gfx.SetTextShadow(advance, height);
    }

    /// <summary>[ORIGINAL] 21FD:0245 as steps: with P held (DS:3D60) wait for its release, the next press and that release.</summary>
    private IEnumerable<int> PauseSteps()
    {
        const int pauseKey = DgroupLayout.KeyState + 0x19;
        if (_gfx.Ds[pauseKey] == 0) yield break;
        while (_gfx.Ds[pauseKey] != 0) yield return 0;
        while (_gfx.Ds[pauseKey] == 0) yield return 0;
        while (_gfx.Ds[pauseKey] != 0) yield return 0;
    }

    private ushort LayerU16(int at) => (ushort)(_gfx.Ds[at] | _gfx.Ds[at + 1] << 8);

    private void SetLayerU16(int at, ushort v)
    {
        _gfx.Ds[at] = (byte)v;
        _gfx.Ds[at + 1] = (byte)(v >> 8);
    }

    private byte ReadFar(ushort segment, ushort offset) =>
        segment == _gfx.DataSegment ? _gfx.Ds[offset]
        : (_gfx.OtherMemory ?? throw new InvalidOperationException("No far memory for the texts.")).Read(segment, offset);

    private int Length(ushort segment, ushort offset)
    {
        int n = 0;
        while (ReadFar(segment, W(offset + n)) != 0) n++;
        return n;
    }

    /// <summary>[ORIGINAL] 21FD:060D as steps: 0A96:06A8, 21FD:051F, 0A96:06A8.</summary>
    private IEnumerable<int> ListOnBothPagesSteps()
    {
        _gfx.ExecuteList();
        foreach (int s in _gfx.FlipPagesSteps()) yield return s;
        _gfx.ExecuteList();
    }

    /// <summary>[ORIGINAL] 21FD:0665 as steps: 21FD:051F, 23CD:071C([082E]), 0A96:06A8, 23CD:06E9([082E]).</summary>
    private IEnumerable<int> LastFrameSteps()
    {
        // [ORIGINAL] 21FD:0665 instruction count: 4 up to the call of 051F, 9 after it (calls included)
        _gfx.Driver.Charge(4);
        foreach (int s in _gfx.FlipPagesSteps()) yield return s;
        _gfx.Driver.Charge(9);
        RestoreObjects();
        _gfx.ExecuteList();
        DrawObjects();
    }

    /// <summary>[ORIGINAL] 23CD:071C([082E]) on the layers' records with the core's fields mirrored.</summary>
    private void RestoreObjects()
    {
        MirrorObjects();
        _gfx.RestoreObjects(DrawPage);
    }

    /// <summary>[ORIGINAL] 23CD:06E9([082E]) on the layers' records with the core's fields mirrored.</summary>
    private void DrawObjects()
    {
        MirrorObjects();
        _gfx.DrawObjects(DrawPage);
    }

    /// <summary>
    /// The core's fields of the eight object records (#103 P3-4: +0 active, +2 layer, +14h/+16h position, +18h frame) copied
    /// into the layers' records; pointers and restore records stay the layers'.
    /// </summary>
    private void MirrorObjects()
    {
        ReadOnlySpan<int> fields = [0x00, 0x02, 0x14, 0x16, 0x18];
        for (int i = 0; i < GraphicsLayers.ObjectCount; i++)
        {
            int at = GraphicsLayers.ObjectTable + i * GraphicsLayers.ObjectSize;
            for (int k = 0; k < ObjectCoreFields; k++)
            {
                int f = at + fields[k];
                _gfx.Ds[f] = _state.U8(f);
                if (k > 0) _gfx.Ds[f + 1] = _state.U8(f + 1);
            }
        }
    }

    /// <summary>The key table DS:3D47 as the core holds it in the frame (21FD:051F reads DS:3D95/3D91 after its first retrace).</summary>
    private void MirrorKeys(IReadOnlyCollection<byte> held)
    {
        Array.Clear(_gfx.Ds, DgroupLayout.KeyState, KeyTable.Length);
        foreach (byte sc in held)
            if (sc < KeyTable.Length) _gfx.Ds[DgroupLayout.KeyState + sc] = 1;
    }

    /// <summary>
    /// Picture load 186C:0002(n) on VGA as the menu scene does it (MenuScene.LoadPicture, loader of lane programm): DS:09C8 = n,
    /// the decrunched picture's first 300h bytes become the loaded palette DS:5017, the rest goes to the start of the atlas
    /// as plane rows, then 21AF:000D.
    /// </summary>
    // [APPROX] Effect only, from the resource source instead of 186C (lane programm), like MenuScene.LoadPicture; the loader's
    // cache (resource table DS:09CE, EMS/disk state) is not modelled.
    private void LoadPicture(int resource)
    {
        var source = Pictures ?? throw new InvalidOperationException("No picture source for 186C:0002.");
        var data = source.Decrunched(resource);
        _gfx.Ds[0x09C8] = (byte)resource;
        _gfx.Ds[0x09C9] = (byte)(resource >> 8);
        Array.Copy(data, 0, _gfx.Ds, GraphicsLayers.LoadedPalette, 0x300);
        var atlas = _gfx.Driver.Atlas.Data;
        int n = Math.Min(atlas.Length, data.Length - 0x300);
        Array.Copy(data, 0x300, atlas, 0, n);
        PlanarAtlas.ConvertToPlanarRows(atlas, PlanarAtlas.HeaderSize, PlanarAtlas.Width, PlanarAtlas.Height);
        _gfx.InitializeObjects();
    }
}
