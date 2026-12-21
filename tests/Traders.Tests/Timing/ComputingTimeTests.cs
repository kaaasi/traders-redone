using Traders.App.Timing;
using Traders.Vga;
using Traders.Vga.Layers;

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
        var time = new ComputingTime(driver, new VgaDac());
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

    // [ORIGINAL] 20B3:069A – drawing on the page shown without a retrace wait (#445): the screen shows what is drawn so far in
    // every frame of the work, the hidden page not before the wait. The j-th frame after the retrace shows what is drawn up to
    // j frames and one retrace after its start (the RefEmu takes its picture at the end of a retrace; #454 P3-1); the colour
    // registers written in the work likewise. The last frame too; the work's whole picture comes with the next retrace (#461).
    // Counter-checks (local): the window of PR #448 ((j + 1) frames and one retrace) → the byte after half a frame already in
    // the frame of the retrace, red; ShowDrawnSoFar only in NextFrame → the colour register written at the start not in the
    // frame of the retrace, red; the last frame whole (PR #456) → the byte after 2.3 frames in the third frame, red.
    [Fact]
    public void Writes_to_the_page_shown_appear_in_the_frames_the_work_takes()
    {
        var driver = new ModeXDriver();
        var dac = new VgaDac();
        var time = new ComputingTime(driver, dac) { TimerInterrupts = false };
        var vram = driver.Vram;
        vram.MapMask = 0x0F;
        while (!time.NextFrame()) { }
        time.Retrace(() => { });
        while (!time.NextFrame()) { }
        // 2.5 frames of work: a colour register at the start, a byte of the page shown (offset 0) after half a frame, another
        // (offset 1) after one and a half, a third (offset 2) after 2.3 frames, a byte of the hidden page (offset 4000h) at the end
        time.Retrace(() =>
        {
            dac.Write(5, 1, 2, 3);
            driver.Charge((long)(Frame / 2));
            vram.Write(0, 7);
            driver.Charge((long)Frame);
            vram.Write(1, 8);
            driver.Charge((long)(Frame * 0.8));
            vram.Write(2, 6);
            driver.Charge((long)(Frame * 0.2));
            vram.Write(0x4000, 9);
        });
        Assert.Equal(3, time.Dac[3 * 5 + 2]);
        Assert.Equal(0, time.Vram.Planes[0][0]);
        Assert.False(time.NextFrame());
        Assert.Equal(7, time.Vram.Planes[0][0]);
        Assert.Equal(0, time.Vram.Planes[0][1]);
        // the last frame of the work: up to two frames and one retrace
        Assert.False(time.NextFrame());
        Assert.Equal(8, time.Vram.Planes[2][1]);
        Assert.Equal(0, time.Vram.Planes[1][2]);
        Assert.Equal(0, time.Vram.Planes[0][0x4000]);
        // the frame of the next retrace: the work's whole picture
        Assert.True(time.NextFrame());
        time.Retrace(() => { });
        Assert.Equal(6, time.Vram.Planes[1][2]);
        Assert.Equal(9, time.Vram.Planes[0][0x4000]);
    }

    // [ORIGINAL] 2295:00C5 – a palette step writes the DAC for 6 671 instructions after its retrace wait, longer than the retrace
    // (4 296): in a work of one frame the frame of the retrace shows the colour registers only as far as written by the end of
    // the retrace and the page as before; the next frame shows the work's whole picture (#461: the RefEmu's pictures of the
    // blends, half written, then whole). Counter-check (local): the frame of a one-frame work showing the work's whole picture
    // (PR #456) → the late register and the hidden page's byte in the frame of the retrace, red.
    [Fact]
    public void Colour_registers_written_after_the_retrace_show_in_the_next_frame()
    {
        var driver = new ModeXDriver();
        var dac = new VgaDac();
        var time = new ComputingTime(driver, dac) { TimerInterrupts = false };
        var vram = driver.Vram;
        vram.MapMask = 0x0F;
        while (!time.NextFrame()) { }
        time.Retrace(() => { });
        while (!time.NextFrame()) { }
        // one frame of work: a byte of the hidden page, a colour register at once and another after 6 000 instructions
        time.Retrace(() =>
        {
            vram.Write(0x4000, 9);
            dac.Write(5, 1, 2, 3);
            driver.Charge(6000);
            dac.Write(6, 4, 5, 6);
            driver.Charge(1000);
        });
        Assert.Equal(time.VideoFrame + 1, time.NextRetrace);
        Assert.Equal(3, time.Dac[3 * 5 + 2]);
        Assert.Equal(0, time.Dac[3 * 6 + 2]);
        Assert.Equal(0, time.Vram.Planes[0][0x4000]);
        Assert.True(time.NextFrame());
        time.Retrace(() => { });
        Assert.Equal(6, time.Dac[3 * 6 + 2]);
        Assert.Equal(9, time.Vram.Planes[0][0x4000]);
    }
}
