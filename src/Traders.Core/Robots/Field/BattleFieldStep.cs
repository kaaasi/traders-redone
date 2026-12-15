using Traders.Core.Phases;

namespace Traders.Core.Robots.Field;

/// <summary>
/// Step of call 18 for 1E7E:0004 (contract <see cref="IWeekStepHandler"/>): begins in the frame of the far call from
/// 1C68:0041 and ends in the same frame, because the original has no retrace wait in it (finding
/// docs/routines/1E7E_0004_kampffeld.md). The drawing commands go to <paramref name="output"/> in the original's order; the
/// scene (Traders.Presentation.Robots.FieldScene) plays them. Bound into call 18 by lane roboter.
/// </summary>
public sealed class BattleFieldStep(Action<IReadOnlyList<FieldCommand>> output, LogicCost? cost = null) : IWeekStepHandler
{
    /// <summary>Random numbers drawn by the last build (diagnostics).</summary>
    public long Draws { get; private set; }

    public StepOutcome Begin(StepContext context)
    {
        var commands = new List<FieldCommand>();
        long before = context.Random.Calls;
        BattleField.Build(context.State, context.Random, commands, cost);
        Draws = context.Random.Calls - before;
        output(commands);
        return StepOutcome.Finished();
    }

    public StepOutcome Tick(StepContext context) => throw new InvalidOperationException("1E7E:0004 ends in its first frame.");
}
