using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;

namespace Traders.Core.Robots.Combat.Hits;

/// <summary>
/// Sound and drawing requests of the shot, hit and explosion routines (finding docs/routines/0EDE_0BEF_treffer.md). The core
/// neither draws nor plays: the caller hands the commands in this order to the command list of the output layers and the
/// sound control (as with <see cref="CombatCommand"/> and <see cref="FieldCommand"/>).
/// </summary>
public enum HitCommandKind
{
    /// <summary>21A7:0054(channel, effect) – sound request: <see cref="HitCommand.A"/> = channel, B = effect.</summary>
    Sound,

    /// <summary>0A96:04D7 – filled rectangle: <see cref="HitCommand.A"/> = x, B = y, C = width, D = height, E = colour.</summary>
    FillRect,

    /// <summary>
    /// 0A96:0311 – 8-pixel-wide blit: <see cref="HitCommand.A"/> = source x, B = source y, C = height, D = target x,
    /// E = target y.
    /// </summary>
    Blit8,

    /// <summary>
    /// 0A96:013B – masked blit: <see cref="HitCommand.A"/> = source x, B = source y, C = mask x, D = mask y, E = width,
    /// F = height, G = target x, H = target y.
    /// </summary>
    MaskedBlit,

    /// <summary>
    /// 0A69:0090 – text: <see cref="HitCommand.A"/> = x, B = y, C = width, D = text offset, E = text segment, F = a,
    /// G = colour (argument order of the original).
    /// </summary>
    Text,

    /// <summary>
    /// 0A96:0525 – cell text: <see cref="HitCommand.A"/> = x, B = y, C = text offset, D = text segment, E = colour,
    /// F = shadow colour (0FFFFh = none).
    /// </summary>
    CellText,

    /// <summary>
    /// 0A96:057A – number: <see cref="HitCommand.A"/> = x, B = y, C = value low, D = value high, E = digits, F = colour,
    /// G = background.
    /// </summary>
    Number,

    /// <summary>0A96:05FB – number with a leading "$", arguments as <see cref="Number"/>.</summary>
    Money,
}

/// <summary>One sound or drawing request of the hit routines with the original's arguments in call order.</summary>
public readonly record struct HitCommand(
    HitCommandKind Kind, ushort A = 0, ushort B = 0, ushort C = 0, ushort D = 0, ushort E = 0, ushort F = 0, ushort G = 0,
    ushort H = 0)
{
    /// <summary>Number of arguments of the original routine.</summary>
    public int Arguments => Kind switch
    {
        HitCommandKind.Sound => 2,
        HitCommandKind.FillRect or HitCommandKind.Blit8 => 5,
        HitCommandKind.CellText => 6,
        HitCommandKind.MaskedBlit => 8,
        _ => 7,
    };

    public override string ToString()
    {
        ushort[] all = [A, B, C, D, E, F, G, H];
        return $"{Kind}({string.Join(", ", all.Take(Arguments).Select(v => v.ToString("X4")))})";
    }

    internal static HitCommand From(FieldCommand c) => c.Kind switch
    {
        FieldCommandKind.Blit8 => new(HitCommandKind.Blit8, c.A, c.B, c.C, c.D, c.E),
        FieldCommandKind.Text => new(HitCommandKind.CellText, c.A, c.B, c.C, c.D, c.E, c.F),
        _ => throw new InvalidOperationException($"Unexpected field command {c} in the hit routines."),
    };

    internal static HitCommand From(CombatCommand c) => c.Kind switch
    {
        CombatCommandKind.FillRect => new(HitCommandKind.FillRect, c.A, c.B, c.C, c.D, c.E),
        CombatCommandKind.Blit8 => new(HitCommandKind.Blit8, c.A, c.B, c.C, c.D, c.E),
        CombatCommandKind.MaskedBlit => new(HitCommandKind.MaskedBlit, c.A, c.B, c.C, c.D, c.E, c.F, c.G, c.H),
        _ => throw new InvalidOperationException($"Unexpected battle command {c} in the hit routines."),
    };

    internal static HitCommand From(LineupEvent e) =>
        e.Kind == LineupEventKind.FillRect && e.Args.Length == 5
            ? new(HitCommandKind.FillRect, Int16Math.U(e.Args[0]), Int16Math.U(e.Args[1]), Int16Math.U(e.Args[2]),
                Int16Math.U(e.Args[3]), Int16Math.U(e.Args[4]))
            : throw new InvalidOperationException($"0535:095C emitted {e}, expected one filled rectangle.");
}
