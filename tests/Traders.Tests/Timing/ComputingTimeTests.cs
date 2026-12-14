using Traders.App.Timing;
using Traders.Vga;

namespace Traders.Tests.Timing;

/// <summary>
/// The model of <see cref="ComputingTime"/> without the original (review P3-1 of PR #432, docs/reviews/2026-12-12-rechenzeit-rest.md):
/// the end of a retrace wait behind a timer interrupt that still runs at the start of the retrace (0D73:00D3, RefEmu: a wait
/// ending 236 instructions after the retrace start behind a tick of 262) shortens the window of the next work.
/// </summary>
public class ComputingTimeTests
{
    /// <summary>Instructions of the reference between two timer interrupts (PIT divisor 4000h).</summary>
    private static readonly double Timer = 16384.0 * ComputingTime.InstructionsPerSecond / 1_193_182;

    /// <summary>Instructions of the reference in one frame (17 045 PIT clocks).</summary>
    private static readonly double Frame = 17045.0 * ComputingTime.InstructionsPerSecond / 1_193_182;

    private static List<long> Run(long firstInterrupt, params long[] work)
    {
        var driver = new ModeXDriver();
        var time = new ComputingTime(driver, new byte[768]);
        int ticks = 0;
        // the first interrupt of the model comes half a timer period after the first retrace starts (in the wait after
        // retrace 0, whose work is 0); it is long, every later one short
        time.TimerTick = () => ticks++ == 0 ? firstInterrupt : ComputingTime.IdleInterrupt;
        var frames = new List<long>();
        time.Waited = frames.Add;
        foreach (long n in work)
        {
            while (!time.NextFrame()) { }
            time.Retrace(() => driver.Charge(n));
        }
        return frames;
    }

    // 0D73:00D3: the poll loop sees the retrace only after an interrupt taken in it returns (ComputingTime._exitDelay)
    [Fact]
    public void An_interrupt_running_at_the_retrace_start_delays_the_wait_end_and_the_next_work()
    {
        // the interrupt starts at Timer / 2 (in the wait of retrace 0) and runs 3 000 instructions past the start of retrace 1
        // (inside the retrace, which lasts about 4 300)
        long behind = 3000;
        long length = (long)(Frame - Timer / 2) + behind;
        // the work of retrace 1 fits a frame alone, but not behind the late end of the wait (the next interrupt at
        // 1.5 · Timer − Frame lies inside it and is short)
        long work = (long)Frame - behind / 2;
        var frames = Run(length, 0, work, 0);
        Assert.Equal(1, frames[0]);
        Assert.True(frames[1] == 2, $"retrace 1: {frames[1]} frames (an interrupt over the retrace start must delay the work)");
        // the same work after a short interrupt: one frame
        frames = Run(ComputingTime.IdleInterrupt, 0, work, 0);
        Assert.Equal(1, frames[1]);
    }

    // 0D73:00D3: the second poll loop (00E8) misses a retrace an interrupt runs over from before its start to after its end
    // (#429 A073, the end tune's long ticks). Counter-check (local): without the hidden retrace (ComputingTime.AdvanceTimer) the
    // first wait takes 1 frame → red.
    [Fact]
    public void An_interrupt_running_over_the_whole_retrace_hides_it_and_the_wait_takes_the_next()
    {
        // the interrupt starts at Timer / 2 (in the wait of retrace 0) and runs 7 000 instructions past the start of retrace 1
        long length = (long)(Frame - Timer / 2) + 7000;
        var frames = Run(length, 0, 0, 0);
        Assert.True(frames[0] == 2, $"wait 0: {frames[0]} frames (the retrace under the interrupt must be missed)");
        // ending 4 000 instructions after the retrace start (inside the retrace): seen, one frame
        frames = Run((long)(Frame - Timer / 2) + 4000, 0, 0, 0);
        Assert.Equal(1, frames[0]);
    }
}
