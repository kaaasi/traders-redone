using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;

namespace Traders.Core.Robots.Combat;

/// <summary>
/// Requests of the battle 0EDE:0009 and its follow-up (finding docs/routines/0EDE_0009_kampf.md) that are not shared
/// <see cref="FieldEvent"/>s: the fades and the palette step of the battle, and the command lists of the battle routines of
/// lanes zug and treffer, handed on in the order the core produced them. None of these changes game state; the scene draws
/// from them and the sound control plays the sounds in them.
/// </summary>
public enum CombatEventKind
{
    /// <summary>21FD:03B4(rgb12) – fade out to the colour (Args[0]); the core waits its retraces.</summary>
    FadeOut,

    /// <summary>21FD:0353 – fade in; the core waits its retraces.</summary>
    FadeIn,

    /// <summary>21FD:03EB(rgb12, steps) – one palette step towards a colour (Args[0], Args[1]); one retrace on VGA in the core.</summary>
    PaletteStep,

    /// <summary>The command list of a routine of lane zug or of the battle helpers (<see cref="CombatEvent.Commands"/>).</summary>
    Commands,

    /// <summary>The command list of a routine of lane treffer (<see cref="CombatEvent.Hits"/>).</summary>
    Hits,

    /// <summary>The cell blits of the field animation 1E7E:0BCA (<see cref="CombatEvent.Cells"/>).</summary>
    Cells,
}

/// <summary>A request of the battle with its arguments, or a command list of a battle routine.</summary>
public sealed record CombatEvent(CombatEventKind Kind, short[] Args, IReadOnlyList<CombatCommand>? Commands = null,
    IReadOnlyList<HitCommand>? Hits = null, IReadOnlyList<FieldCommand>? Cells = null)
{
    public override string ToString() => Kind switch
    {
        CombatEventKind.Commands => $"{Kind}[{string.Join(", ", Commands!)}]",
        CombatEventKind.Hits => $"{Kind}[{string.Join(", ", Hits!)}]",
        CombatEventKind.Cells => $"{Kind}[{string.Join(", ", Cells!)}]",
        _ => $"{Kind}({string.Join(", ", Args)})",
    };
}

/// <summary>
/// Receiver of the battle's requests: its own (<see cref="CombatEvent"/>), the shared ones (<see cref="FieldEvent"/>: lists,
/// pages, objects, palette, sound) and – for the panel routines of segment 0535 it calls – <see cref="LineupEvent"/>s.
/// </summary>
public interface ICombatOutput : ILineupOutput
{
    void Emit(CombatEvent e);
}

/// <summary>
/// What the battle needs from outside besides its output: the control reader 0E9E:000E of the battle loop and the pause check
/// 21FD:0245.
/// </summary>
public interface ICombatHost : ICombatOutput
{
    /// <summary>0E9E:000E – reads the controls (ControlReader.ReadAll).</summary>
    void ReadControls(Dgroup d);

    /// <summary>21FD:0245 – pause key check; the frames it waits (<see cref="Planting.Pause"/> in the game).</summary>
    IEnumerable<FieldWait> PauseCheck(Dgroup d);
}

/// <summary>
/// The battle's host in the game: the control reader 0E9E:000E (<see cref="ControlReader.ReadAll"/>) and the pause key
/// 21FD:0245 (<see cref="Planting.Pause"/>); the requests go to the receivers given (null discards).
/// </summary>
/// <param name="cost">Receiver of the computing time of the battle logic (#429; so far its head, A063), or null.</param>
public sealed class CombatHost(Action<CombatEvent>? combat, Action<FieldEvent>? shared, Action<LineupEvent>? lineup = null,
    IControlDevices? devices = null, LogicCost? cost = null) : ICombatHost
{
    public LogicCost? Cost => cost;

    private readonly IControlDevices _devices = devices ?? KeyboardOnlyDevices.Instance;

    public void Emit(CombatEvent e) => combat?.Invoke(e);

    public void Emit(FieldEvent e) => shared?.Invoke(e);

    public void Emit(LineupEvent e) => lineup?.Invoke(e);

    public void ComputerTurn(Dgroup d, short x, short y) =>
        throw new InvalidOperationException("0EDE calls no computer turn of the field (135D:000E).");

    // 0E9E:000E – ControlReader.ReadAll
    public void ReadControls(Dgroup d) => ControlReader.ReadAll(d, _devices, cost);

    // 21FD:0245 – Planting.Pause
    public IEnumerable<FieldWait> PauseCheck(Dgroup d) => Planting.Pause(d);
}
