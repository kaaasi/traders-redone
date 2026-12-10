namespace Traders.Core.Phases;

/// <summary>
/// Computing time of the core's game logic (#429, finding docs/routines/0D73_00D3_rechenzeit.md): a routine of the core that
/// mirrors an original routine charges the number of instructions the original executes for the same data segment (its own
/// instructions and those of the far calls it makes, without the output routines the output layers charge themselves). The
/// host adds them to the drawing routines' count (<see cref="Charged"/>) and turns the work between two retrace waits into
/// frames. Deterministic: a function of the data segment only, never of the host.
/// </summary>
public sealed class LogicCost
{
    /// <summary>Instructions charged so far (only grows).</summary>
    public long Instructions { get; private set; }

    /// <summary>Receives every charge at the moment it is made (the host's instruction count).</summary>
    public Action<long>? Charged { get; set; }

    /// <summary>Adds <paramref name="instructions"/> instructions of the original routine being mirrored.</summary>
    public void Charge(long instructions)
    {
        Instructions += instructions;
        Charged?.Invoke(instructions);
    }

    /// <summary>
    /// Charges the sound effect call 21A7:0054 (<paramref name="instructions"/>) and marks the point of the work where the
    /// original queues the effect (<see cref="SoundIssued"/>), at which the effect machine's next tick sees it.
    /// </summary>
    public void ChargeSound(long instructions)
    {
        Charge(instructions);
        SoundIssued?.Invoke();
    }

    /// <summary>Called after the charge of every sound effect call (the host notes its point in the work).</summary>
    public Action? SoundIssued { get; set; }
}
