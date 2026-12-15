using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.State;

namespace Traders.Core.Robots.Lineup;

/// <summary>
/// A part of call 18 of the week (1C68:000B) from lane aufstellung as a step of the phase machine: <see cref="Begin"/> runs the
/// routine up to its first wait, every <see cref="Tick"/> one frame further (a retrace or a poll of the pause loop); the step
/// finishes in the frame in which the routine returns. The four entries called by 1C68:000B one after the other:
/// <see cref="ResetMarks"/> (12C8:000B, no frame), <see cref="StrengthPanels"/> (0535:078A), <see cref="PanelValues"/>
/// (0535:08ED) and <see cref="Lineup"/> (0535:000A). Bound into call 18 by lane roboter (docs/arbeitspakete.md R10).
/// </summary>
public sealed class LineupStep : IWeekStepHandler
{
    private readonly Func<Dgroup, IEnumerable<FieldWait>> _routine;
    private IEnumerator<FieldWait>? _run;

    private LineupStep(Func<Dgroup, IEnumerable<FieldWait>> routine) => _routine = routine;

    /// <summary>12C8:000B – the block marks of the lineup AI, without a frame.</summary>
    public static LineupStep ResetMarks(Phases.LogicCost? cost = null) => new(d =>
    {
        Ai.RobotLineupAi.ResetMarks(d, cost);
        return [];
    });

    /// <summary>0535:078A – the strength panels.</summary>
    public static LineupStep StrengthPanels(ILineupOutput output) => new(d => Robots.Lineup.Lineup.StrengthPanels(d, output));

    /// <summary>0535:08ED – the panel values.</summary>
    public static LineupStep PanelValues(ILineupOutput output) => new(d => Robots.Lineup.Lineup.PanelValues(d, output));

    /// <summary>0535:000A – the lineup with the human players' controls through <paramref name="host"/>.</summary>
    public static LineupStep Lineup(ILineupHost host) => new(d => Robots.Lineup.Lineup.Run(d, host));

    /// <summary>Frames waited so far, by kind (diagnostics).</summary>
    public int Retraces { get; private set; }

    public int Polls { get; private set; }

    public StepOutcome Begin(StepContext context)
    {
        _run = _routine(context.State).GetEnumerator();
        return Next();
    }

    public StepOutcome Tick(StepContext context)
    {
        if (_run is null) throw new InvalidOperationException("Not started.");
        return Next();
    }

    private StepOutcome Next()
    {
        if (!_run!.MoveNext())
        {
            _run.Dispose();
            _run = null;
            return StepOutcome.Finished();
        }
        if (_run.Current == FieldWait.Retrace) Retraces++;
        else Polls++;
        return StepOutcome.Running;
    }
}

/// <summary>
/// The lineup's host in the game: the control reader 0E9E:000E (<see cref="ControlReader.ReadAll"/>) and the pause key
/// 21FD:0245 (<see cref="Planting.Pause"/>); drawing and sound go to <paramref name="lineup"/> (the lineup's own requests) and
/// <paramref name="field"/> (the shared frame, object, palette and sound requests).
/// </summary>
/// <param name="lineup">Receiver of the lineup's own drawing requests (the scene).</param>
/// <param name="field">Receiver of the shared requests (the scene, the sound).</param>
/// <param name="devices">Control devices besides the key table (joystick, mouse); keyboard only if null.</param>
/// <param name="cost">Receiver of the computing time of the lineup logic (#429), or null.</param>
public sealed class LineupHost(Action<LineupEvent> lineup, Action<FieldEvent> field, IControlDevices? devices = null,
    LogicCost? cost = null) : ILineupHost
{
    public LogicCost? Cost => cost;

    private readonly IControlDevices _devices = devices ?? KeyboardOnlyDevices.Instance;

    public void Emit(LineupEvent e) => lineup(e);

    public void Emit(FieldEvent e) => field(e);

    public void ComputerTurn(Dgroup d, short x, short y) =>
        throw new InvalidOperationException("0535 calls no computer turn of the field (135D:000E).");

    // 0E9E:000E – ControlReader.ReadAll
    public void ReadControls(Dgroup d) => ControlReader.ReadAll(d, _devices, cost);

    // 21FD:0245 – Planting.Pause
    public IEnumerable<FieldWait> PauseCheck(Dgroup d) => Planting.Pause(d);
}
