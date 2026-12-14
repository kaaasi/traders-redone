using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Purchase;
using Traders.Core.Startup;
using Traders.Core.State;

namespace Traders.Core.Robots.Phase;

/// <summary>Receivers of the output of call 18 (scenes, sound); every part reports its output when the core reaches it.</summary>
/// <param name="Purchase">The purchase's output calls (1C68:00A5, <see cref="RobotPurchaseStep"/>).</param>
/// <param name="Field">The drawing commands of the battle field 1E7E:0004 (<see cref="BattleFieldStep"/>), one batch per call.</param>
/// <param name="Lineup">The lineup's own drawing requests (0535:078A, 08ED, 000A).</param>
/// <param name="Shared">
/// The shared requests of the fade-out 21FD:037D(47h) and of the lineup (list, pages, objects, palette, fade, sound).
/// </param>
public sealed record RobotPhaseOutputs(
    Action<PurchaseEvent> Purchase,
    Action<IReadOnlyList<FieldCommand>> Field,
    Action<LineupEvent> Lineup,
    Action<FieldEvent> Shared)
{
    /// <summary>Receivers that discard everything (tests of the core alone).</summary>
    public static RobotPhaseOutputs None { get; } = new(_ => { }, _ => { }, _ => { }, _ => { });
}

/// <summary>The parts of call 18 in the order 1C68:000B calls them.</summary>
public enum RobotPhasePart
{
    /// <summary>1C68:00A5 with the decision 1C68:006B (lane kauf).</summary>
    Purchase,

    /// <summary>21FD:037D(47h) – fade-out.</summary>
    FadeOut,

    /// <summary>1E7E:0004 – battle field (lane feld).</summary>
    Field,

    /// <summary>150F:012E – battle preparation of the computers (lane feld).</summary>
    Preparation,

    /// <summary>12C8:000B – block marks of the lineup AI (lane aufstellung).</summary>
    LineupMarks,

    /// <summary>0535:078A – strength panels (lane aufstellung).</summary>
    StrengthPanels,

    /// <summary>0535:08ED – panel values (lane aufstellung).</summary>
    PanelValues,

    /// <summary>0535:000A – lineup (lane aufstellung).</summary>
    Lineup,

    /// <summary>0EDE:0009 and 0535:06CE – battle and its follow-up (ported in R11 as <c>BattleStep</c>; given to the step as <c>battle</c>, else the step halts at its entry).</summary>
    Battle,
}

/// <summary>
/// Call 18 of the week loop, the robot phase 1C68:000B (finding docs/routines/1C68_000B_roboterphase.md), as a step of the
/// phase machine composed of the handlers of lanes kauf, feld and aufstellung: the condition (<see cref="ReturnsAtOnce"/>),
/// the purchase with the decision 006B (<see cref="RobotPurchaseStep"/>), and only if somebody fights the fade-out
/// 21FD:037D(47h), the battle field (<see cref="BattleFieldStep"/>), the preparation (<see cref="RobotBattlePreparationStep"/>),
/// 12C8:000B and the three lineup routines (<see cref="LineupStep"/>). Each part begins in the frame in which the part before
/// returns (1C68:000B has no wait of its own between its far calls) and is ticked once per frame of the original; the step
/// finishes in the frame of the original's <c>retf</c> at 1C68:006A. The battle 0EDE:0009 with the follow-up 0535:06CE (R11)
/// is the rest: given (for example the RefEmu oracle of a test), it runs as the last part; without it the step stops at the
/// entry of 0EDE:0009 (<see cref="Halted"/>) and the machine is blocked there – the host halts before the battle.
/// </summary>
// [ORIGINAL] 1C68:000B – condition, order of the far calls, end after 006B with AL = 0
public sealed class RobotPhaseStep : IHaltingWeekStepHandler
{
    /// <summary>Argument of the fade-out 21FD:037D at 1C68:0037.</summary>
    public const short FadeColour = 0x47;

    // Retraces per stage of the fade-out 21FD:037D (0185(4)), as in Planting and RobotShop.
    private const int FadeOutRetraces = 4;

    private readonly RobotPhaseOutputs _outputs;
    private readonly IWeekStepHandler? _battle;
    private readonly RobotPurchaseStep _purchase;
    private readonly LogicCost? _cost;
    private readonly LineupHost _lineupHost;
    private readonly Func<ReadOnlyMemory<byte>>? _outputPages;
    private IWeekStepHandler? _current;
    private RobotPhasePart _part;

    /// <param name="devices">Control devices of the humans (0E9E:000E in the purchase and the lineup).</param>
    /// <param name="outputs">Receivers of the output (scenes, sound).</param>
    /// <param name="files">Lengths of the picture files (picture table of 186C:0002 in the purchase).</param>
    /// <param name="battle">The rest 0EDE:0009 and 0535:06CE (ported in R11 as <c>BattleStep</c>); null = not given to the step, which then halts at its entry.</param>
    /// <param name="outputPages">
    /// The output's data segment image when the battle field begins (<see cref="WeekScreenInputs.OutputPages"/>), or null when the
    /// core's data segment already holds the output's page state (a test that takes over the original's data segment).
    /// </param>
    /// <param name="cost">Receiver of the computing time of the game logic (#429), or null.</param>
    public RobotPhaseStep(IControlDevices devices, RobotPhaseOutputs outputs, Func<int, ImageFileLengths> files,
        IWeekStepHandler? battle = null, Func<ReadOnlyMemory<byte>>? outputPages = null, LogicCost? cost = null)
    {
        _outputs = outputs;
        _battle = battle;
        _outputPages = outputPages;
        _purchase = new RobotPurchaseStep(devices, outputs.Purchase, files, cost);
        _cost = cost;
        _lineupHost = new LineupHost(outputs.Lineup, outputs.Shared, devices, cost);
    }

    /// <summary>The battle field of the current or last call (diagnostics).</summary>
    public BattleFieldStep? Field { get; private set; }

    /// <summary>The purchase of the current or last call (its shop, AL of 006B).</summary>
    public RobotPurchaseStep Purchase => _purchase;

    /// <summary>AL of 1C68:006B in the current or last call (null before the purchase returned or when the call returned at once).</summary>
    public bool? Fights { get; private set; }

    /// <summary>True once the current call stands at the entry of 0EDE:0009 without a rest given.</summary>
    public bool Halted { get; private set; }

    /// <summary>Frames waited by the current call so far (frame counter since the start of call 18).</summary>
    public int Frames { get; private set; }

    /// <summary>The parts begun in the current call, each with the frame counter at its start, in order.</summary>
    public List<(RobotPhasePart Part, int Frame)> Parts { get; } = [];

    /// <summary>Calls of the step so far.</summary>
    public int Calls { get; private set; }

    /// <summary>Calls that went beyond the condition (the purchase ran).</summary>
    public int Played { get; private set; }

    /// <summary>
    /// 1C68:000E–0025 – the condition: true if the robot phase returns at once, i.e. the robot battle is off (DS:411A = 0) or
    /// the week DS:4B9A is not a multiple of the cycle DS:08EC. Both values are signed (<c>cbw</c>, <c>cwd</c>, <c>idiv</c>),
    /// so the remainder follows the sign of the week: week 8001h with cycle 3 leaves −1 (the phase returns), where an unsigned
    /// division would leave 0. A cycle of 0 (or week 8000h with cycle −1) faults in the original's <c>idiv</c>; so it does here.
    /// </summary>
    // [ORIGINAL] 1C68:000B – the condition at 000E: cmp byte [411A],0 / mov al,[08EC] / cbw / mov ax,[4B9A] / cwd / idiv bx / or dx,dx
    public static bool ReturnsAtOnce(Dgroup d)
    {
        if (d.U8(DgroupLayout.RobotBattle) == 0) return true;
        short cycle = d.S8(DgroupLayout.RobotCycle);
        return Int16Math.Mod(d.S16(DgroupLayout.Week), cycle) != 0;
    }

    // [ORIGINAL] 1C68:000B instruction count: 4 to the robot-battle test (off: 1 + 2), 9 for the cycle test (not this week:
    // 1 + 2), 1 with the call of 00A5 (the call of 006B is charged with the purchase); 2 for the test of AL (nobody fights:
    // 1 + 2), 3 with the call of 21FD:037D(47h), 1 + 1 with the call of 1E7E:0004, 1 with each call of 150F:012E, 12C8:000B,
    // 0535:078A, 08ED and 0EDE:0009 (that of 000A lies in the lineup's count), 1 with the call of 0535:06CE and 2 for the return
    public StepOutcome Begin(StepContext context)
    {
        Calls++;
        Halted = false;
        Fights = null;
        Frames = 0;
        Parts.Clear();
        _current = null;
        var d = context.State;
        _cost?.Charge(4);
        if (d.U8(DgroupLayout.RobotBattle) != 0) _cost?.Charge(9);
        if (ReturnsAtOnce(d))
        {
            _cost?.Charge(1 + 2);
            return StepOutcome.Finished();
        }
        _cost?.Charge(1);
        Played++;
        return Start(RobotPhasePart.Purchase, context);
    }

    public StepOutcome Tick(StepContext context)
    {
        if (Halted) throw new InvalidOperationException("call 18 stands at the battle 0EDE:0009, which is not ported");
        var current = _current ?? throw new InvalidOperationException("Not started.");
        return Continue(current.Tick(context), context);
    }

    private StepOutcome Start(RobotPhasePart part, StepContext context)
    {
        _part = part;
        Parts.Add((part, Frames));
        // 1E7E:0004 copies the game page by DS:082E (0A96:0C3F([082E])), which the output's flips of the purchase and the
        // fade-out set (21FD:051F/0665 run in the output layers): the page state is an input here, as at calls 4, 9 and 11
        if (part == RobotPhasePart.Field && _outputPages?.Invoke() is { } output) WeekScreens.MirrorPages(context.State, output.Span);
        _current = Handler(part);
        if (_current is null)
        {
            Halted = true;
            return StepOutcome.Running;
        }
        return Continue(_current.Begin(context), context);
    }

    /// <summary>After a part's frame: wait for the next frame, or begin the next part in the same frame.</summary>
    private StepOutcome Continue(StepOutcome outcome, StepContext context)
    {
        if (!outcome.Done)
        {
            Frames++;
            return StepOutcome.Running;
        }
        if (_part == RobotPhasePart.Purchase)
        {
            // [ORIGINAL] 1C68:000B – at 0031: or al,al / jnz; nobody fights → pop bp; retf
            Fights = outcome.Result != 0;
            _cost?.Charge(2);
            if (Fights == false)
            {
                _cost?.Charge(1 + 2);
                return Finish();
            }
        }
        if (_part == RobotPhasePart.Battle)
        {
            _cost?.Charge(1 + 2);
            return Finish();
        }
        _cost?.Charge(_part switch
        {
            RobotPhasePart.Purchase => 3,
            RobotPhasePart.FadeOut => 1 + 1,
            // the call of 0535:000A: the original's work in the lineup's first wait equals the port's without it (it lies in the
            // counts of lane aufstellung; charged here, Lineup_counts_the_work_of_the_original finds 1 more there)
            RobotPhasePart.PanelValues => 0,
            _ => 1,
        });
        return Start(_part + 1, context);
    }

    private StepOutcome Finish()
    {
        _current = null;
        return StepOutcome.Finished();
    }

    private IWeekStepHandler? Handler(RobotPhasePart part) => part switch
    {
        RobotPhasePart.Purchase => _purchase,
        RobotPhasePart.FadeOut => new FadeOutStep(_outputs.Shared),
        RobotPhasePart.Field => Field = new BattleFieldStep(_outputs.Field, _cost),
        RobotPhasePart.Preparation => new RobotBattlePreparationStep(),
        RobotPhasePart.LineupMarks => LineupStep.ResetMarks(),
        RobotPhasePart.StrengthPanels => LineupStep.StrengthPanels(_lineupHost),
        RobotPhasePart.PanelValues => LineupStep.PanelValues(_lineupHost),
        RobotPhasePart.Lineup => LineupStep.Lineup(_lineupHost),
        RobotPhasePart.Battle => _battle,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null),
    };

    /// <summary>
    /// 21FD:037D(47h) at 1C68:0037: the request goes to the output (the fade is the output layers'), the core waits its
    /// retraces (<see cref="Planting.Fade"/>: eight stages, each with the retrace of 2295:00C5 in VGA mode and 0185(4)).
    /// </summary>
    // [ORIGINAL] 21FD:037D – frames only; the palette work is the output's (as in Planting and RobotShop)
    private sealed class FadeOutStep(Action<FieldEvent> output) : IWeekStepHandler
    {
        private IEnumerator<FieldWait>? _run;

        public StepOutcome Begin(StepContext context)
        {
            output(new FieldEvent(FieldEventKind.FadeOut, FadeColour));
            _run = Planting.Fade(context.State, FadeOutRetraces).GetEnumerator();
            return Tick(context);
        }

        public StepOutcome Tick(StepContext context)
        {
            if (_run is null) throw new InvalidOperationException("Not started.");
            if (_run.MoveNext()) return StepOutcome.Running;
            _run.Dispose();
            _run = null;
            return StepOutcome.Finished();
        }
    }
}
