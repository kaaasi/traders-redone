using Traders.Core.Phases;

namespace Traders.Core.Ai;

/// <summary>
/// Step of call 18 for 150F:012E (contract <see cref="IWeekStepHandler"/>): begins and ends in the frame of the far call from
/// 1C68:0046 – no retrace wait, no drawing, no random number (finding docs/routines/150F_012E_kampfvorbereitung.md). Bound
/// into call 18 by lane roboter.
/// </summary>
/// <param name="cost">Receiver of the computing time of 150F:012E (#429), or null.</param>
public sealed class RobotBattlePreparationStep(LogicCost? cost = null) : IWeekStepHandler
{
    public StepOutcome Begin(StepContext context)
    {
        RobotBattlePreparation.Prepare(context.State, cost);
        return StepOutcome.Finished();
    }

    public StepOutcome Tick(StepContext context) => throw new InvalidOperationException("150F:012E ends in its first frame.");
}
