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
    /// Runs one timer interrupt of the model – the host's sound tick (effect machine, music driver) at the time the reference
    /// takes it – and returns its instructions (<c>HostSound.LastInterrupt</c>); null: every interrupt
    /// <see cref="IdleInterrupt"/> long and the host ticks its sound by its own clock.
    /// </summary>
    public Func<long>? TimerTick { get; set; }

    /// <summary>Length of a timer interrupt without the host's sound: 27C6:03E4 with the empty callback 27C6:041A (16).</summary>
    public const long IdleInterrupt = 16;

    private long NextInterrupt() => TimerTick?.Invoke() ?? IdleInterrupt;

    /// <summary>Instructions of the reference from the start of the current retrace to the next timer interrupt.</summary>
    private double _nextTimer = TimerInstructions / 2;

    /// <summary>
    /// The work of a retrace with the timer interrupts that fall into it: the work begins at the start of the retrace, each
    /// interrupt in its course adds its instructions and so may push it into the next frame.
    /// </summary>
    // [APPROX] Timer interrupts of the reference at 72,8 Hz with a phase of the port's own (the original's phase depends on the
    // time since the start, which differs with shorter load pauses). Each runs the host's sound tick there, so its length is the
    // exact count for that tick of the effect machine and of the music driver (EffectMachine.TickInstructions,
    // FxMusicDriver.TickInstructions, #429 A073). Before each interrupt the sound
    // commands issued up to its point in the work are executed (RunSound with that driver count), the rest after the last
    // interrupt of the retrace. The phase cannot follow the original's: the PIT is programmed once (27C6:03A7) and never
    // again in play, so the original's phase is its whole time since the start, which a frame of difference anywhere before
    // moves by 661 PIT clocks (RefEmu: the lineup's frames of a week vary by up to 5 with the phase, #432). Accepted (user
    // decision 11.12.2026, PR #432): per week the port's frames lie within the original's span over the phase ±1
    // (ComputingTimeDifferentialTests.Robot_phase_takes_frames_within_the_span_of_the_original_over_the_timer_phase).
    private long WithInterrupts(long work, long workStart)
    {
        double end = _exitDelay + work, tick = _nextTimer;
        long interrupts = 0;
        while (tick < end)
        {
            // the sound commands of the work done before this interrupt first (the original queues an effect at its point)
            RunSound?.Invoke(workStart + (long)(tick - interrupts - _exitDelay));
            long n = NextInterrupt();
            interrupts += n;
            end += n;
            tick += TimerInstructions;
        }
        _pendingTimer = tick;
        return (long)end;
    }

    /// <summary>
    /// Runs the sound commands of the retrace issued up to the given driver count (<see cref="ModeXDriver.Instructions"/>;
    /// <see cref="long.MaxValue"/>: all of them, after the retrace's interrupts); null: the host runs them at once.
    /// </summary>
    public Action<long>? RunSound { get; set; }

    private double _pendingTimer;

    /// <summary>
    /// Moves the timer phase on by <paramref name="frames"/> frames (the next retrace starts then) and returns the frames the
    /// wait takes: one more for each retrace an interrupt hides from the poll loop. The interrupts during the wait run their
    /// sound ticks too (ahead of the display frames; the sound output schedules them by their tick).
    /// </summary>
    private long AdvanceTimer(long frames)
    {
        double t = _pendingTimer, last = 0, next;
        long length = 0;
        while (true)
        {
            next = frames * FrameInstructions;
            while (t < next)
            {
                last = t;
                length = NextInterrupt();
                t += TimerInstructions;
            }
            // [ORIGINAL] 0D73:00D3 – the second poll loop (00E8) waits for the retrace bit: an interrupt that runs from before the
            // retrace's start until after its end (the end of the long music ticks, 6 000–22 000 instructions, #429 A073) hides
            // that retrace, and the wait ends with the next one (RefEmu: retrace 45 of 449 lines of the frame)
            if (last + length - next < RetraceInstructions) break;
            frames++;
            HiddenRetraces++;
        }
        _nextTimer = t - next;
        // [ORIGINAL] 0D73:00D3 – the poll loop sees the retrace only after an interrupt taken in it returns: an interrupt that
        // still runs at the start of the retrace delays the wait's end and so shortens the next work's frame (RefEmu,
        // scenario roboterkauf: a wait ending 236 instructions after the retrace start behind a tick of 262).
        _exitDelay = Math.Max(0, last + length - next);
        return frames;
    }

    /// <summary>Retraces hidden from the poll loop by an interrupt so far (diagnostics).</summary>
    public long HiddenRetraces { get; private set; }

    /// <summary>Instructions of the reference in the vertical retrace of a frame (RefEmu: 45 of 449 lines, bit 3 of 3DAh).</summary>
    private const double RetraceInstructions = (double)(HostClock.FramePeriod * 45 / 449) * InstructionsPerSecond / HostClock.PitHz;

    /// <summary>Instructions of the reference from the start of the current retrace to the end of its wait (0D73:00F7).</summary>
    private double _exitDelay;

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

    /// <summary>Instructions of the timer interrupts in the work of the last wait (diagnostics).</summary>
    public long LastInterruptWork { get; private set; }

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
        // the work began with the carry of the retrace before
        long workStart = before - _carry;
        _work = end - before + _carry;
        _carry = _driver.Instructions - end;
        long withInterrupts = TimerInterrupts ? WithInterrupts(_work, workStart) : _work;
        RunSound?.Invoke(long.MaxValue);
        LastInterruptWork = withInterrupts - _work;
        long frames = Frames(withInterrupts);
        if (TimerInterrupts) frames = AdvanceTimer(frames);
        Waited?.Invoke(frames);
        _liveFrom = VideoFrame + frames - 1;
        NextRetrace = VideoFrame + frames;
    }
}
