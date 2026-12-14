using Traders.Core.Field;
using Traders.Core.Phases;

namespace Traders.Core.Robots.Combat;

/// <summary>
/// The rest of call 18 (1C68:000B) as a step of the phase machine: the battle 0EDE:0009 (<see cref="Battle.Run"/>) and the
/// follow-up 0535:06CE (<see cref="Battle.CountPieces"/>, no frame), the far calls at 1C68:005F and 0064. <see cref="Begin"/>
/// starts in the frame of the far call to 0EDE:0009 and runs up to the battle's first wait, every <see cref="Tick"/> one frame
/// further; the step finishes in the frame in which 0535:06CE returns. Given to <see cref="Phase.RobotPhaseStep"/> as its
/// battle.
/// </summary>
// [ORIGINAL] 1C68:000B – at 005F the far call 0EDE:0009, at 0064 the far call 0535:06CE, then 006A
public sealed class BattleStep(ICombatHost host) : IWeekStepHandler
{
    private IEnumerator<FieldWait>? _run;

    /// <summary>Frames waited so far in the current battle, by kind (diagnostics).</summary>
    public int Retraces { get; private set; }

    public int Polls { get; private set; }

    /// <summary>Battles begun so far.</summary>
    public int Battles { get; private set; }

    public StepOutcome Begin(StepContext context)
    {
        Battles++;
        Retraces = Polls = 0;
        _run = Battle.Run(context.State, context.Random, host).GetEnumerator();
        return Next(context);
    }

    public StepOutcome Tick(StepContext context)
    {
        if (_run is null) throw new InvalidOperationException("Not started.");
        return Next(context);
    }

    private StepOutcome Next(StepContext context)
    {
        if (_run!.MoveNext())
        {
            if (_run.Current == FieldWait.Retrace) Retraces++;
            else Polls++;
            return StepOutcome.Running;
        }
        _run.Dispose();
        _run = null;
        Battle.CountPieces(context.State, host.Cost);
        return StepOutcome.Finished();
    }
}
