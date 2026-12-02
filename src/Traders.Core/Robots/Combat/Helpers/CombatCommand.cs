using Traders.Core.Robots.Field;

namespace Traders.Core.Robots.Combat.Helpers;

/// <summary>
/// Drawing requests of the battle helpers (finding docs/routines/0EDE_1D67_kampfhilfen.md). The core does not draw: the caller
/// hands the commands in this order to the command list of the output layers, as with the field helpers of R10
/// (<see cref="FieldCommand"/>).
/// </summary>
public enum CombatCommandKind
{
    /// <summary>0A96:04D7 – filled rectangle: <see cref="CombatCommand.A"/> = x, B = y, C = width, D = height, E = colour.</summary>
    FillRect,

    /// <summary>
    /// 0A96:013B – masked blit: <see cref="CombatCommand.A"/> = source x, B = source y, C = mask x, D = mask y, E = width,
    /// F = height, G = target x, H = target y (argument order of the original).
    /// </summary>
    MaskedBlit,

    /// <summary>
    /// 0A96:0311 – 8-pixel-wide blit (a field cell 1E7E:0DB3): <see cref="CombatCommand.A"/> = source x, B = source y,
    /// C = height, D = target x, E = target y.
    /// </summary>
    Blit8,

    /// <summary>
    /// 23CD:06DE then 0A96:03FB – the pixel (<see cref="CombatCommand.A"/> = x, B = y) of the draw page is read; only if it has
    /// colour C the pixel is set to colour D (a spark of 0EDE:1FC3, C = 6, D = 0Eh). The read decides nothing but the drawing.
    /// </summary>
    PixelIfColour,

    /// <summary>
    /// 1C68:0E87 – the bar of a part pair (port in the purchase scene, R10): <see cref="CombatCommand.A"/> = x, B = y,
    /// C = pair; D = its level 1C68:0B02(pair) of the player DS:37AA at the call, for the scene's convenience.
    /// </summary>
    PartBar,

    /// <summary>0A96:0481 – rectangle outline: <see cref="CombatCommand.A"/> = x, B = y, C = width, D = height, E = colour.</summary>
    Frame,

    /// <summary>
    /// 0A96:057A – number: <see cref="CombatCommand.A"/> = x, B = y, C = low word, D = high word, E = digits, F = colour,
    /// G = shadow (the panel values 0EDE:1EA8).
    /// </summary>
    Number,

    /// <summary>
    /// 0A69:0090 – text centred in a width: <see cref="CombatCommand.A"/> = x, B = y, C = width, D = text offset, E = text
    /// segment (the far pointer DS:382C at the call), F = colour, G = shadow.
    /// </summary>
    Text,

    /// <summary>
    /// 21A7:0054 – sound effect: <see cref="CombatCommand.A"/> = first argument (not read by the original), B = effect. The
    /// caller hands it to the sound control (SoundControl.PlayEffect).
    /// </summary>
    Sound,

    /// <summary>
    /// 21AF:0412 – object shown: <see cref="CombatCommand.A"/> = object, B = frame. The core has already done the routine's
    /// part on the data segment (frame +18h, restore records, active +0); the scene updates its own copy of the objects.
    /// </summary>
    ShowObject,
}

/// <summary>One drawing request of a battle helper with the original's arguments in call order.</summary>
public readonly record struct CombatCommand(
    CombatCommandKind Kind, ushort A = 0, ushort B = 0, ushort C = 0, ushort D = 0, ushort E = 0, ushort F = 0, ushort G = 0,
    ushort H = 0)
{
    public override string ToString() => Kind switch
    {
        CombatCommandKind.MaskedBlit => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4}, {E:X4}, {F:X4}, {G:X4}, {H:X4})",
        CombatCommandKind.PixelIfColour or CombatCommandKind.PartBar => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4})",
        CombatCommandKind.Number or CombatCommandKind.Text => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4}, {E:X4}, {F:X4}, {G:X4})",
        CombatCommandKind.Sound or CombatCommandKind.ShowObject => $"{Kind}({A:X4}, {B:X4})",
        _ => $"{Kind}({A:X4}, {B:X4}, {C:X4}, {D:X4}, {E:X4})",
    };
}
