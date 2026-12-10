using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.State;

namespace Traders.Core.Robots.Lineup;

/// <summary>
/// Drawing requests of the lineup's own routines (segment 0535 and 0EDE:1EA8/1F3F; finding docs/routines/0535_000A_aufstellung.md)
/// and of the battle field helpers it calls (1E7E:083F/0870/088D), in the original's order with its arguments. The shared frame
/// and object requests (list, flip, objects, palette, sound) are <see cref="FieldEvent"/>s. None of these requests changes game
/// state; the scene draws from them.
/// </summary>
public enum LineupEventKind
{
    /// <summary>0A96:04D7(x, y, w, h, colour) – filled rectangle.</summary>
    FillRect,

    /// <summary>0A96:0481(x, y, w, h, colour) – rectangle outline (the option frame of 0535:0B3F).</summary>
    Frame,

    /// <summary>0A96:0030(sx, sy, w, h, x, y) – atlas blit.</summary>
    Blit,

    /// <summary>0A96:01AA(sx, sy, w, h, x, y, colour) – atlas blit in one colour (0535:07CA).</summary>
    ColourBlit,

    /// <summary>0A96:02D6(icon, a, b, x, y) – icon of a menu option (0535:0995).</summary>
    Icon,

    /// <summary>0A69:0090(x, y, w, text offset, text segment, a, colour) – text of a menu option (0535:0995).</summary>
    Text,

    /// <summary>0A96:057A(x, y, low, high, digits, colour, shadow) – number.</summary>
    Number,

    /// <summary>0A96:0311(sx, sy, h, x, y) – 8-pixel-wide cell tile of a battle field helper (FieldCommandKind.Blit8).</summary>
    CellTile,

    /// <summary>0A96:0525(x, y, text offset, text segment, colour, shadow) – text of a battle field helper (FieldCommandKind.Text).</summary>
    CellText,
}

/// <summary>A request of the lineup to the scene, with the original's arguments in call order.</summary>
public sealed record LineupEvent(LineupEventKind Kind, params short[] Args)
{
    public override string ToString() => $"{Kind}({string.Join(", ", Args)})";
}

/// <summary>Receiver of the lineup's requests: its own (<see cref="LineupEvent"/>) and the shared ones (<see cref="FieldEvent"/>).</summary>
public interface ILineupOutput : IFieldOutput
{
    void Emit(LineupEvent e);

    /// <summary>Computing time of the lineup logic (#429), or null.</summary>
    LogicCost? Cost => null;
}

/// <summary>
/// What the lineup needs from outside besides its output: the control reader 0E9E:000E (bits and flags of all players) and the
/// pause check 21FD:0245 of the lineup loop 0535:012B.
/// </summary>
public interface ILineupHost : ILineupOutput
{
    /// <summary>0E9E:000E – reads the controls (ControlReader.ReadAll).</summary>
    void ReadControls(Dgroup d);

    /// <summary>21FD:0245 – pause key check; the frames it waits (<see cref="Planting.Pause"/> in the game).</summary>
    IEnumerable<FieldWait> PauseCheck(Dgroup d);
}
