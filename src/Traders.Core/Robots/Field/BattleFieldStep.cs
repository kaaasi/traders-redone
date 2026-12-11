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
        BattleField.Build(context.State, context.Random, commands);
        Draws = context.Random.Calls - before;
        cost?.Charge(BuildCost(Draws));
        output(commands);
        return StepOutcome.Finished();
    }

    /// <summary>Instructions of 1E7E:0004 itself without the drawing (#429), see <see cref="Begin"/>.</summary>
    // [APPROX] Not counted routine by routine: a fixed part for the 26 × 26 cells and the plans plus a part per random number
    // (21FD:01BA with the long multiplication and division of the C library), fitted to the three battle fields of the RefEmu
    // in the scenario roboterkauf (958 to 1 309 draws, residuals −113 to +340 of 0,68–0,84 million instructions; finding
    // 0D73_00D3_rechenzeit.md); the field build has no retrace wait, it is one computing pause before the battle.
    public static long BuildCost(long draws) => BuildBase + BuildPerDraw * draws;

    public const long BuildBase = 251_200, BuildPerDraw = 450;

    public StepOutcome Tick(StepContext context) => throw new InvalidOperationException("1E7E:0004 ends in its first frame.");
}
