namespace Traders.Core.Robots.Field;

/// <summary>Drawing routines of the command list 0A96 that the battle field helpers of segment 1E7E enqueue.</summary>
public enum FieldCommandKind
{
    /// <summary>
    /// 0A96:0311 – type 7, blit 8 pixels wide: <see cref="FieldCommand.A"/> = source x, B = source y, C = height,
    /// D = target x, E = target y (argument order of the original).
    /// </summary>
    Blit8,

    /// <summary>
    /// 0A96:0525 – type 12, text: <see cref="FieldCommand.A"/> = x, B = y, C = text offset, D = text segment (far pointer as
    /// stored in the data segment), E = colour, F = shadow colour (0FFFFh = none).
    /// </summary>
    Text,

    /// <summary>0A96:001B – empty the command list (no arguments).</summary>
    ClearList,

    /// <summary>
    /// 0A96:0267 – type 6, tiles: <see cref="FieldCommand.A"/> = tile source x, B = tile source y, C = tile width,
    /// D = tile height, E = target x, F = target y, G = area width, H = area height (argument order of the original).
    /// </summary>
    Tiles,

    /// <summary>0A96:06A8 – execute the command list (no arguments).</summary>
    ExecuteList,

    /// <summary>0A96:0C3F – copy the hidden page: <see cref="FieldCommand.A"/> = page index (the word DS:082E when called).</summary>
    CopyGamePage,
}

/// <summary>
/// One drawing request of a battle field helper, with the original's arguments in call order. The core does not draw: the
/// caller hands the commands in this order to the command list of the output layers (finding
/// docs/routines/1E7E_0004_kampffeld.md).
/// </summary>
public readonly record struct FieldCommand(
    FieldCommandKind Kind, ushort A = 0, ushort B = 0, ushort C = 0, ushort D = 0, ushort E = 0, ushort F = 0, ushort G = 0,
    ushort H = 0)
{
    public override string ToString() => Kind switch
    {
        FieldCommandKind.Text => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4}, {E:X4}, {F:X4})",
        FieldCommandKind.Tiles => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4}, {E:X4}, {F:X4}, {G:X4}, {H:X4})",
        FieldCommandKind.ClearList or FieldCommandKind.ExecuteList => $"{Kind}",
        FieldCommandKind.CopyGamePage => $"{Kind}({A:X4})",
        _ => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4}, {E:X4})",
    };
}
