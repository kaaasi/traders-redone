using Traders.App.Audio;

namespace Traders.Tests.Audio;

/// <summary>
/// Recurring stalls and changing rhythms of the host (fix ton-fenster, #458; review 2026-12-20-ton-stockung F1–F3): patterns of
/// host update lengths on the <see cref="SimulatedSdlDevice"/> (256-sample periods), measured by the device's dry runs and the
/// length of its gaps against the sound output before #447 (<see cref="HostAudioLongUpdateTests.BaseDevice"/>, 512-sample
/// periods) and against <c>90f6bf1</c> (the fill of #455, numbers measured with this harness and that commit's
/// <c>HostAudio.cs</c>), and by how often the fill and the scheduler's anchor change (F2).
/// </summary>
public class HostAudioStallPatternTests
{
    internal sealed record Pattern(double[] Lengths, double Seconds, double DeviceSpeed = 1);

    internal sealed record Measure(int Underruns, double Gap, int FillChanges, int Anchorings, int Corrections, double DelayMin,
        double DelayMax, int BaseUnderruns, double BaseGap);

    /// <summary>Update lengths for <paramref name="seconds"/> of host time: <paramref name="next"/>(wall time, update number).</summary>
    private static double[] Build(double seconds, Func<double, int, double> next)
    {
        var list = new List<double>();
        double wall = 0;
        while (wall < seconds + 1)
        {
            double u = next(wall, list.Count);
            list.Add(u);
            wall += u;
        }
        return [.. list];
    }

    /// <summary>60 Hz with one update of <paramref name="spikeMs"/> every <paramref name="interval"/> s (review §2 F1, 120 s).</summary>
    internal static Pattern Spikes(int spikeMs, double interval, double seconds = 120)
    {
        int period = (int)Math.Round(interval * 60);
        return new(Build(seconds, (_, n) => n % period == period / 2 ? spikeMs / 1000.0 : 1.0 / 60), seconds);
    }

    /// <summary>
    /// The further patterns of review §3 (30 s each): rhythm 60 Hz and 70 ms switching every 10 s; loading every 10 s (a first
    /// update of 0.25 s, 1.7 s of 100 ms updates, 60 Hz); 20 and 70 ms alternating; 70 ± 10 ms (seeded); a rhythm of 300 ms; a
    /// rhythm of 70 ms with the device 1 % faster than the host clock; a pause of 10 s at 60 Hz.
    /// </summary>
    internal static Pattern Further(string name)
    {
        const double s = 30;
        var random = new Random(458);
        return name switch
        {
            "switch" => new(Build(s, (w, _) => (int)(w / 10) % 2 == 0 ? 1.0 / 60 : 0.070), s),
            "loading" => new(Build(s, (w, _) => (w % 10) switch { < 0.01 => 0.25, > 0.2 and < 1.96 => 0.1, _ => 1.0 / 60 }), s),
            "alternating" => new(Build(s, (_, n) => n % 2 == 0 ? 0.020 : 0.070), s),
            "uneven" => new(Build(s, (_, _) => 0.060 + random.NextDouble() * 0.020), s),
            "slow" => new(Build(s, (_, _) => 0.3), s),
            "fast-device" => new(Build(s, (_, _) => 0.07), s, 1.01),
            "pause" => new(Build(s, (_, n) => n == 600 ? 10 : 1.0 / 60), s),
            _ => throw new ArgumentException(name),
        };
    }

    internal static Measure Run(Pattern p)
    {
        var loop = new HostAudioLatencyTests.Loop { DeviceSpeed = p.DeviceSpeed };
        int fill = loop.Audio.Fill, changes = 0;
        for (long n = 0; loop.Wall < p.Seconds; n++)
        {
            loop.Step(p.Lengths[n]);
            if (loop.Audio.Fill != fill)
            {
                changes++;
                fill = loop.Audio.Fill;
            }
        }
        // before Delays: it runs the device on without updates
        int underruns = loop.Device.Underruns;
        double gap = loop.Device.GapSeconds;
        var delays = loop.Delays(5);
        var b = HostAudioLongUpdateTests.BaseDevice(n => p.Lengths[n], p.Seconds, deviceSpeed: p.DeviceSpeed);
        return new(underruns, gap, changes, loop.Audio.Scheduler!.Anchorings, loop.Audio.Scheduler.Corrections,
            delays.Count > 0 ? delays.Min() : double.NaN, delays.Count > 0 ? delays.Max() : double.NaN, b.Underruns, b.GapSeconds);
    }

    private static void AssertNoMoreThan(Measure m, int oldUnderruns, double oldGapMs, string what)
    {
        Assert.True(m.Underruns <= m.BaseUnderruns && m.Underruns <= oldUnderruns,
            $"{what}: {m.Underruns} dry runs, before #447 {m.BaseUnderruns}, 90f6bf1 {oldUnderruns}");
        // 0.5 ms: rounding of the 90f6bf1 numbers
        Assert.True(m.Gap <= m.BaseGap && m.Gap * 1000 <= oldGapMs + 0.5,
            $"{what}: gaps {m.Gap * 1000:F0} ms, before #447 {m.BaseGap * 1000:F0} ms, 90f6bf1 {oldGapMs} ms");
    }

    /// <summary>
    /// F1: one stall of 50–150 ms every 1.4–4.5 s at 60 Hz for 120 s (the table of review §2 and the corners of the range): the
    /// device runs dry no more often and no longer than before #447 and than on <c>90f6bf1</c> (dry runs, gap length in ms). On
    /// <c>90f6bf1</c> up to two such stalls in its 4-s window stayed stalls and each emptied the fill of 29 ms (60 ms / 1.5 s:
    /// 417 dry runs, 2.4 s of gaps; before #447 108, 1.1 s). Rare spikes (40 ms every 5 s) stay as they were.
    /// </summary>
    [Theory]
    [InlineData(60, 1.2, 16, 93)]
    [InlineData(60, 1.5, 417, 2422)]
    [InlineData(60, 1.7, 368, 2136)]
    [InlineData(60, 2.0, 295, 1712)]
    [InlineData(55, 3.0, 176, 1022)]
    [InlineData(100, 2.0, 710, 4121)]
    [InlineData(40, 5.0, 2, 12)]
    [InlineData(50, 1.4, 4, 23)]
    [InlineData(150, 1.4, 1625, 9433)]
    [InlineData(150, 4.5, 542, 3146)]
    [InlineData(60, 4.5, 138, 801)]
    [InlineData(100, 4.5, 317, 1840)]
    public void Recurring_stalls_run_the_device_dry_no_more_than_before(int spikeMs, double interval, int oldUnderruns, double oldGapMs)
    {
        var m = Run(Spikes(spikeMs, interval));
        AssertNoMoreThan(m, oldUnderruns, oldGapMs, $"{spikeMs} ms / {interval} s");
    }

    /// <summary>
    /// The further patterns of review §3 (<see cref="Further"/>, 30 s): no more dry runs and gaps than before #447 and on
    /// <c>90f6bf1</c>. A pause longer than any fill empties the device whatever its fill: there the gap may exceed the one before
    /// #447 by what that output kept queued beyond the fill now: up to three buffers of 735 samples and one device period of
    /// 512 samples taken ahead, against 1280 samples now (9.97 s against 9.95 s); the dry runs are not compared (512-sample
    /// periods then).
    /// </summary>
    [Theory]
    [InlineData("switch", 21, 122)]
    [InlineData("loading", 149, 865)]
    [InlineData("alternating", 19, 110)]
    [InlineData("uneven", 15, 87)]
    [InlineData("slow", 266, 1544)]
    [InlineData("fast-device", 14, 81)]
    [InlineData("pause", 1718, 9973)]
    public void Further_patterns_run_the_device_dry_no_more_than_before(string name, int oldUnderruns, double oldGapMs)
    {
        var m = Run(Further(name));
        if (name == "pause")
        {
            Assert.True(m.Underruns <= oldUnderruns, $"{m.Underruns} dry runs, 90f6bf1 {oldUnderruns}");
            Assert.True(m.Gap * 1000 <= oldGapMs + 0.5, $"gaps {m.Gap * 1000:F0} ms, 90f6bf1 {oldGapMs} ms");
            Assert.InRange(m.Gap - m.BaseGap, 0, (3 * 735 + 512 - 1280) / 44_100.0);
        }
        else AssertNoMoreThan(m, oldUnderruns, oldGapMs, name);
    }

    /// <summary>
    /// F2: a stall every 1.4–1.7 s puts two or three of them into a 4-s window by turns; on <c>90f6bf1</c> the fill swung with
    /// that between 29 and 75 ms (60 ms / 1.5 s: 151 changes of the fill, 230 anchorings, 1773 corrections, key-on heard 41–93
    /// ms after its tick), and every stall met the small fill. The recurring stalls are held as the rhythm: the fill changes at
    /// most twice (up when the second stall comes, and the first updates), the scheduler anchors and corrects no more often than
    /// on <c>c75b583</c> (numbers of this harness there) and the delay spans no more than there.
    /// </summary>
    [Theory]
    [InlineData(1.4, 358, 2764, 41, 174)]
    [InlineData(1.5, 131, 490, 41, 81)]
    [InlineData(1.7, 96, 571, 41, 77)]
    public void Recurring_stalls_do_not_swing_the_fill(double interval, int anchorings, int corrections, double delayMin, double delayMax)
    {
        foreach (int ms in new[] { 60, 150 })
        {
            if (ms == 150 && interval != 1.4) continue;
            if (ms == 60 && interval == 1.4) continue;
            var m = Run(Spikes(ms, interval));
            Assert.InRange(m.FillChanges, 0, 2);
            Assert.True(m.Anchorings <= anchorings, $"{ms} ms / {interval} s: {m.Anchorings} anchorings, c75b583 {anchorings}");
            Assert.True(m.Corrections <= corrections, $"{ms} ms / {interval} s: {m.Corrections} corrections, c75b583 {corrections}");
            Assert.True(m.DelayMax - m.DelayMin <= delayMax - delayMin,
                $"{ms} ms / {interval} s: delay {m.DelayMin:F0}–{m.DelayMax:F0} ms, c75b583 {delayMin}–{delayMax}");
        }
    }

    /// <summary>
    /// F3: a window of stalls only – a pause longer than <see cref="HostAudio.Window"/> in one update – keeps the update length
    /// the fill was sized for (here 30 Hz, not the 60 Hz assumed at the start), and so the fill; the next updates go on as before.
    /// </summary>
    [Fact]
    public void A_pause_keeps_the_update_length_of_before()
    {
        var loop = new HostAudioLatencyTests.Loop();
        for (int i = 0; i < 150; i++) loop.Step(1.0 / 30);
        var longest = loop.Audio.Longest;
        int fill = loop.Audio.Fill;
        Assert.Equal(1000.0 / 30, longest.TotalMilliseconds, 0.01);
        loop.Step(5);
        Assert.Equal(longest, loop.Audio.Longest);
        Assert.Equal(fill, loop.Audio.Fill);
        int starved = loop.Audio.Starved;
        for (int i = 0; i < 60; i++) loop.Step(1.0 / 30);
        Assert.Equal(longest, loop.Audio.Longest);
        Assert.Equal(starved, loop.Audio.Starved);
    }

    /// <summary>
    /// Recurring stalls are held while one of them is within <see cref="HostAudio.StallWindow"/>: the fill covers 60 ms from the
    /// second stall in 10 s on, also while the older one has left the window (stalls every 8 s), and returns to 1280 samples
    /// (29 ms at 60 Hz) when no stall came for <see cref="HostAudio.StallWindow"/>.
    /// </summary>
    [Fact]
    public void Recurring_stalls_are_held_while_one_is_in_the_stall_window()
    {
        var loop = new HostAudioLatencyTests.Loop();
        for (int i = 0; i < 120; i++) loop.Step(1.0 / 60);
        loop.Step(0.060);
        Assert.Equal(1280, loop.Audio.Fill);
        for (int i = 0; i < 480; i++) loop.Step(1.0 / 60);
        loop.Step(0.060);
        Assert.Equal(60, loop.Audio.Longest.TotalMilliseconds, 0.01);
        int fill = loop.Audio.Fill;
        Assert.Equal(HostAudio.FillFor(loop.Audio.Longest, 44_100, 256, 0), fill);
        for (int k = 0; k < 4; k++)
        {
            for (int i = 0; i < 480; i++)
            {
                loop.Step(1.0 / 60);
                Assert.Equal(fill, loop.Audio.Fill);
            }
            loop.Step(0.060);
        }
        int starved = loop.Audio.Starved;
        for (int i = 0; i < 590; i++) loop.Step(1.0 / 60);
        Assert.Equal(fill, loop.Audio.Fill);
        for (int i = 0; i < 20; i++) loop.Step(1.0 / 60);
        Assert.Equal(1280, loop.Audio.Fill);
        Assert.Equal(starved, loop.Audio.Starved);
    }
}
