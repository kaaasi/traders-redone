using Traders.Core.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.Presentation.Field;
using PlantingFieldScene = Traders.Presentation.Field.FieldScene;
using Traders.Vga.Layers;

namespace Traders.Presentation.Robots;

/// <summary>
/// Drawing side of the robot lineup 0535 (R10 lane aufstellung, part 3; finding docs/routines/0535_000A_aufstellung.md): the
/// strength panels 0535:078A, the panel values 0535:08ED and the lineup 0535:000A. The core emits its own drawing requests as
/// <see cref="LineupEvent"/>s – each one is a single call of the graphics layers 0A96/0A69 with the original's arguments and is
/// appended to the command list here – and the shared requests (list, pages, objects, palette, fade, last frame) as
/// <see cref="FieldEvent"/>s, which are played frame by frame by the output side of the field layer
/// (<see cref="PlantingFieldScene"/>, FieldScene.Output.cs) exactly as in the planting phase. No game state is changed; the core's
/// object fields are mirrored into the layers' records before they are read (FieldScene). Sound is not the scene's.
/// </summary>
public sealed class LineupScene
{
    private readonly GraphicsLayers _gfx;
    private readonly PlantingFieldScene _output;

    /// <param name="layers">Graphics layers (command list, pages, atlas, objects, palettes).</param>
    /// <param name="state">The core's data segment (read only).</param>
    public LineupScene(GraphicsLayers layers, Dgroup state)
    {
        _gfx = layers;
        _output = new PlantingFieldScene(layers, state);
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

    /// <summary>Plays a shared request of the core (list, pages, objects, palette, fade, waits) through the field layer's output.</summary>
    public void Apply(FieldEvent e) => _output.Apply(e);

    private static ushort W(short v) => unchecked((ushort)v);

    /// <summary>
    /// Plays a drawing request of the lineup: one call of the graphics layers with the event's arguments in the original's
    /// order. A presenting routine still in progress is finished first.
    /// </summary>
    public void Apply(LineupEvent e)
    {
        Finish();
        var a = e.Args;
        switch (e.Kind)
        {
            // [ORIGINAL] 0A96:04D7 – filled rectangle (x, y, w, h, colour)
            case LineupEventKind.FillRect:
                _gfx.AddFilledRect(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]));
                break;
            // [ORIGINAL] 0A96:0481 – rectangle outline (x, y, w, h, colour)
            case LineupEventKind.Frame:
                _gfx.AddFrame(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]));
                break;
            // [ORIGINAL] 0A96:0030 – atlas blit (sx, sy, w, h, x, y)
            case LineupEventKind.Blit:
                _gfx.AddBlit(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]), W(a[5]));
                break;
            // [ORIGINAL] 0A96:01AA – the mask (mx, my, w, h) filled in one colour at (x, y)
            case LineupEventKind.ColourBlit:
                _gfx.AddMaskFill(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]), W(a[5]), W(a[6]));
                break;
            // [ORIGINAL] 0A96:02D6 – five 8-pixel blits side by side (sx, sy, h, x, y)
            case LineupEventKind.Icon:
                _gfx.AddBlit40(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]));
                break;
            // [ORIGINAL] 0A69:0090 – text centred in w (x, y, w, far text, colour, shadow)
            case LineupEventKind.Text:
                _gfx.AddCenteredText(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]), W(a[5]), W(a[6]));
                break;
            // [ORIGINAL] 0A96:057A – number (x, y, low word, high word, digits, colour, shadow)
            case LineupEventKind.Number:
                _gfx.AddNumber(W(a[0]), W(a[1]), (uint)(W(a[2]) | W(a[3]) << 16), W(a[4]), W(a[5]), W(a[6]));
                break;
            // [ORIGINAL] 0A96:0311 – cell tile of a battle field helper, 8 pixels wide (sx, sy, h, x, y)
            case LineupEventKind.CellTile:
                _gfx.AddBlit8(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]));
                break;
            // [ORIGINAL] 0A96:0525 – text of a battle field helper (x, y, far text, colour, shadow)
            case LineupEventKind.CellText:
                _gfx.AddText(W(a[0]), W(a[1]), W(a[2]), W(a[3]), W(a[4]), W(a[5]));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(e), e.Kind, "unknown lineup request");
        }
    }
}
