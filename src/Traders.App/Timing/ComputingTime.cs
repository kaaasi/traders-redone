using Traders.Vga;

namespace Traders.App.Timing;

/// <summary>
/// The computing time of the original between two retrace waits (#429): a retrace wait 0D73:00D3 waits for the start of the
/// next vertical retrace, so when the work since the end of the previous wait takes longer than a frame, the wait ends
/// 1 + ⌊work / frame⌋ frames after the previous one (finding docs/routines/0D73_00D3_rechenzeit.md, all retrace waits of
/// two whole games in the RefEmu at 3 000 000 instructions per second). The port counts the work as the instructions its
/// mirrored routines charge (<see cref="ModeXDriver.Instructions"/>); a retrace whose work exceeds a frame is followed by as
/// many display frames without a retrace, in which the picture of the retrace before stays on the screen (the original
/// draws the next picture on the hidden page and shows it with the wait).
/// </summary>
// [APPROX] Load pauses are shorter than in the original: loading a picture or file (186C:0002, 186C:0AB1, PowerPacker) charges
// nothing, so a wait after a load comes as soon as the counted drawing allows (user decision on #426, 10.12.2026: load pauses
// may be shorter, movements and game flow not faster).
public sealed class ComputingTime
{
    /// <summary>Instructions per second of the reference (RefEmu, <c>MachineOptions.InstructionsPerSecond</c>).</summary>
    // the speed of the RefEmu, the reference fixed by the user on #426 (10.12.2026)
    public const long InstructionsPerSecond = 3_000_000;

    /// <summary>Frames a retrace wait takes after <paramref name="instructions"/> of work since the previous one ends.</summary>
    // [APPROX] The wait ends at the start of a retrace; the RefEmu's frame is Pit.ClockHz / 70 PIT clocks long and its time is
    // instructions · Pit.ClockHz / InstructionsPerSecond. The few instructions of the wait loop's last poll are not counted.
    public static long Frames(long instructions) =>
        1 + instructions * HostClock.PitHz / InstructionsPerSecond / HostClock.FramePeriod;

    /// <summary>Instructions of the reference in one frame (17 045 PIT clocks).</summary>
    private const double FrameInstructions = (double)HostClock.FramePeriod * InstructionsPerSecond / HostClock.PitHz;

    /// <summary>Instructions of the reference between two timer interrupts (PIT divisor 4000h, 72,8 Hz, set by 27C6:041B).</summary>
    private const double TimerInstructions = (double)HostClock.TimerDivisor * InstructionsPerSecond / HostClock.PitHz;

    /// <summary>
    /// Instructions of a timer interrupt of the reference (handler 27C6:037A with FXDRIVER): every
    /// <see cref="LongTimerEvery"/>-th a long one (the driver's music work), the others short.
    /// </summary>
    // [APPROX] Lengths measured in the RefEmu with FXDRIVER (#429, scenario roboterkauf, 65 484 interrupts, mean 315,9): 70 %
    // take 150–199 instructions, about 4 % 1 450–15 100 (mean about 2 900), the rest between. The port does not run the
    // handler; this pattern keeps the mean (317) and the long ones that push a step at the boundary into the next frame.
    public const long ShortTimerInterrupt = 205, LongTimerInterrupt = 2_900, LongTimerEvery = 24;

    private long _timerInterrupts;

    /// <summary>Instructions of the reference from the start of the current retrace to the next timer interrupt.</summary>
    private double _nextTimer = TimerInstructions / 2;

    /// <summary>
    /// The work of a retrace with the timer interrupts that fall into it: the work begins at the start of the retrace, each
    /// interrupt in its course adds its instructions and so may push it into the next frame.
    /// </summary>
    // [APPROX] Timer interrupts of the reference at 72,8 Hz with a phase of the port's own (the original's phase depends on the
    // time since the start, which differs with shorter load pauses); on average the port loses the same time to them.
    private long WithInterrupts(long work)
    {
        double end = work, tick = _nextTimer;
        while (tick < end)
        {
            end += ++_timerInterrupts % LongTimerEvery == 0 ? LongTimerInterrupt : ShortTimerInterrupt;
            tick += TimerInstructions;
        }
        _pendingTimer = tick;
        return (long)end;
    }

    private double _pendingTimer;

    /// <summary>
    /// Moves the timer phase on by <paramref name="frames"/> frames (the next retrace starts then); the interrupts during the
    /// wait count in the pattern too.
    /// </summary>
    private void AdvanceTimer(long frames)
    {
        double t = _pendingTimer, next = frames * FrameInstructions;
        while (t < next)
        {
            t += TimerInstructions;
            _timerInterrupts++;
        }
        _nextTimer = t - next;
    }

    /// <summary>Timer interrupts on (default) or off (tests that compare the counted work alone).</summary>
    public bool TimerInterrupts { get; set; } = true;

    private readonly ModeXDriver _driver;
    private readonly byte[] _liveDac;
    private readonly ModeXMemory _frozenVram = new();
    private readonly byte[] _frozenDac = new byte[768];
    private ushort _frozenStart;
    private long _work, _carry;

    public ComputingTime(ModeXDriver driver, byte[] liveDac)
    {
        _driver = driver;
        _liveDac = liveDac;
    }

    /// <summary>Last display frame processed (−1 before the first).</summary>
    public long VideoFrame { get; private set; } = -1;

    /// <summary>First display frame in which the next retrace is processed.</summary>
    public long NextRetrace { get; private set; }

    /// <summary>First display frame showing the picture of the last retrace processed.</summary>
    private long _liveFrom;

    /// <summary>Display frames without a retrace so far (the original still computing).</summary>
    public long WaitedFrames { get; private set; }

    /// <summary>Instructions charged between the last two retraces (the work of the last wait); diagnostics.</summary>
    public long LastWork => _work;

    /// <summary>Called after every retrace with the frames its wait takes (1 + display frames without a retrace); diagnostics.</summary>
    public Action<long>? Waited { get; set; }

    public bool Showing => VideoFrame >= _liveFrom;

    /// <summary>Video memory of the picture on the screen in the current display frame.</summary>
    public ModeXMemory Vram => Showing ? _driver.Vram : _frozenVram;

    public ushort DisplayStart => Showing ? _driver.DisplayStart : _frozenStart;

    public byte[] Dac => Showing ? _liveDac : _frozenDac;

    /// <summary>Advances to the next display frame; true when a retrace is due in it (call <see cref="Retrace"/>).</summary>
    public bool NextFrame()
    {
        VideoFrame++;
        if (VideoFrame >= NextRetrace) return true;
        WaitedFrames++;
        return false;
    }

    /// <summary>Runs one retrace of the program (<paramref name="retrace"/>) and works out how long its wait takes.</summary>
    public void Retrace(Action retrace)
    {
        // the picture of the retrace before: on the screen while the original computes this one
        for (int p = 0; p < 4; p++) _driver.Vram.Planes[p].AsSpan().CopyTo(_frozenVram.Planes[p]);
        _liveDac.AsSpan(0, 768).CopyTo(_frozenDac);
        _frozenStart = _driver.DisplayStart;
        long before = _driver.Instructions;
        _driver.ClearWaitMark();
        retrace();
        // a routine that waited for the retrace inside this frame (the scene yields after it): the work after its wait counts
        // to the next retrace
        long end = _driver.InstructionsBeforeWait;
        _work = end - before + _carry;
        _carry = _driver.Instructions - end;
        long frames = Frames(TimerInterrupts ? WithInterrupts(_work) : _work);
        if (TimerInterrupts) AdvanceTimer(frames);
        Waited?.Invoke(frames);
        _liveFrom = VideoFrame + frames - 1;
        NextRetrace = VideoFrame + frames;
    }
}
