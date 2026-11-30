namespace Traders.Core.Phases;

/// <summary>
/// A step handler whose call can reach a part that is not ported yet while it runs: there it stops with
/// <see cref="Halted"/> set and returns <see cref="StepOutcome.Running"/>; the phase machine is then blocked at that call
/// (<see cref="PhaseStatus.Blocked"/>, event <see cref="PhaseEventKind.StepPending"/> with value 1) and ticks it no more.
/// Unlike <see cref="IPartialWeekStepHandler"/>, which is decided before the call starts, this covers a part the call reaches
/// only depending on what happens in it (call 18: the battle 0EDE:0009 follows only if somebody fights after the purchase).
/// </summary>
public interface IHaltingWeekStepHandler : IWeekStepHandler
{
    /// <summary>True once the running call has reached a part that is not ported (reset by the next Begin).</summary>
    bool Halted { get; }
}
