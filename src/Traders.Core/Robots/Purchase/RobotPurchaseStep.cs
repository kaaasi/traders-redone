using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Startup;

namespace Traders.Core.Robots.Purchase;

/// <summary>
/// The robot purchase of call 18 (1C68:00A5 and the decision 1C68:006B) as a step of the phase machine: <see cref="Begin"/>
/// (the frame of the far call from 1C68:0027) runs <see cref="RobotShop.Run"/> up to its first wait, every <see cref="Tick"/>
/// one frame further; the step finishes in the frame in which 1C68:006B returns, with its AL (1 = somebody fights) as the
/// result and in <see cref="Fights"/>. The machine writes the key table before each frame and keeps DS:10D2 in sync. Every
/// output call goes to <paramref name="output"/> when the core reports it; the picture load 186C:0002 is recorded in the
/// picture table first. Lane roboter composes call 18 from this step and the others (docs/arbeitspakete.md R10).
/// </summary>
/// <param name="devices">Control devices of the humans (0E9E:000E).</param>
/// <param name="output">Receiver of the output calls (scene, sound).</param>
/// <param name="files">Lengths of the picture files (as for the planting phase).</param>
/// <param name="cost">Receiver of the computing time of the shop logic (#429), or null.</param>
public sealed class RobotPurchaseStep(IControlDevices devices, Action<PurchaseEvent> output, Func<int, ImageFileLengths> files,
    LogicCost? cost = null)
    : IWeekStepHandler
{
    private IEnumerator<FieldWait>? _run;

    /// <summary>The shop of the current call (diagnostics, tests).</summary>
    public RobotShop? Shop { get; private set; }

    /// <summary>AL of 1C68:006B once the step has finished.</summary>
    public bool? Fights { get; private set; }

    /// <summary>Retrace waits of the current call (frames of the original).</summary>
    public int Retraces { get; private set; }

    /// <summary>Busy polls of the pause key of the current call.</summary>
    public int Polls { get; private set; }

    public StepOutcome Begin(StepContext context)
    {
        Retraces = Polls = 0;
        Fights = null;
        var d = context.State;
        Shop = new RobotShop(d, context.Random, devices)
        {
            Cost = cost,
            Output = e =>
            {
                // [ORIGINAL] 186C:0002 – the picture table entry and DS:09C8 (ImageTable.RecordLoad); unpacking is the output's
                if (e.Call == PurchaseCall.LoadPicture) ImageTable.RecordLoad(d, e.Args[0], files);
                output(e);
            },
        };
        _run = Shop.Run(f => Fights = f).GetEnumerator();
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
            return StepOutcome.Finished(Fights == true ? (byte)1 : (byte)0);
        }
        if (_run.Current == FieldWait.Retrace) Retraces++;
        else Polls++;
        return StepOutcome.Running;
    }
}
