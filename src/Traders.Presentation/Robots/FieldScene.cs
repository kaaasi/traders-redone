using Traders.Core.Robots.Field;
using Traders.Vga.Layers;

namespace Traders.Presentation.Robots;

/// <summary>
/// Drawing side of the battle field 1E7E:0004 and its cell helpers (finding docs/routines/1E7E_0004_kampffeld.md): plays the
/// core's <see cref="FieldCommand"/>s, in their order, through the command list of the graphics layers (0A96:001B, 0267,
/// 0311, 0525, 06A8, 0C3F). 0004 has no retrace wait, so a whole command batch belongs to one frame. The scene reads only:
/// the commands carry every value the original read from the data segment when it enqueued them (text far pointers, the
/// page index DS:082E); the list itself lives in the layers' data segment.
/// </summary>
public sealed class FieldScene(GraphicsLayers layers)
{
    /// <summary>The graphics layers drawn to.</summary>
    public GraphicsLayers Layers { get; } = layers;

    /// <summary>Plays the commands of one step (for example the output of <see cref="BattleFieldStep"/>).</summary>
    public void Play(IEnumerable<FieldCommand> commands)
    {
        foreach (var c in commands) Apply(c);
    }

    /// <summary>Plays one command.</summary>
    public void Apply(FieldCommand c)
    {
        switch (c.Kind)
        {
            case FieldCommandKind.ClearList: Layers.ClearList(); break;
            case FieldCommandKind.Tiles: Layers.AddTiles(c.A, c.B, c.C, c.D, c.E, c.F, c.G, c.H); break;
            case FieldCommandKind.Blit8: Layers.AddBlit8(c.A, c.B, c.C, c.D, c.E); break;
            case FieldCommandKind.Text: Layers.AddText(c.A, c.B, c.C, c.D, c.E, c.F); break;
            case FieldCommandKind.ExecuteList: Layers.ExecuteList(); break;
            case FieldCommandKind.CopyGamePage: Layers.CopyGamePage(c.A); break;
            default: throw new ArgumentOutOfRangeException(nameof(c), c, "unknown field command");
        }
    }
}
