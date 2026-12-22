using Traders.App.Audio;

namespace Traders.Tests.Audio;

/// <summary>
/// Single long host updates below <see cref="HostAudio.LongestUpdate"/> (fix ton-extra, #471 F2; review 2026-12-22-ton-wasapi §2):
/// in the menus at 120 Hz now and then one update takes 30–36 ms (Windows sound log of 21.12.2026: 30.1 and 35.7 ms). Until
/// <c>e57f694</c> such an update raised <see cref="HostAudio.Extra"/> after a dry run and for 4 s carried reserve and extra buffers
/// on top of its own length: a key-on was heard up to 98 ms after its tick, later than in DOSBox (73–84 ms). Now the reserve
/// belongs to the rhythm (<see cref="HostAudio.Rhythm"/>) and the single update is only covered itself
/// (<see cref="HostAudio.CoverFor"/>), without more dry runs. Devices: <see cref="SimulatedSdlDevice"/>, even and in WASAPI
/// bursts (441 samples, wake-ups up to 3 ms late), writes as in <see cref="HostAudioBurstTests"/>.
/// </summary>
public class HostAudioSingleUpdateTests
{
    private const int Rate = 44_100, Chunk = 256, Period = 441, Seeds = 4;

    /// <summary>Upper end of the DOSBox chain, event to sound (docs/analyse/TON.md §8), in ms.</summary>
    private const double DosboxChain = 84;

    private static bool GameWrites(long tick) => tick % 20 == 0 && tick / 182 % 10 < 8;

    private static HostAudioLatencyTests.Loop NewLoop(bool bursts, int seed) => new(
        device: bursts ? new SimulatedSdlDevice(Rate, Chunk, Period, 0.003, seed) : new SimulatedSdlDevice(Rate, Chunk),
        writes: GameWrites);

    /// <summary>
    /// The review's probe over four seeds: updates of 1/<paramref name="hz"/> s ± 0.5 ms and one of <paramref name="ms"/> every
    /// <paramref name="interval"/> s for 60 s. Every key-on is heard no later than the DOSBox chain, and the device runs dry no more
    /// often than on <c>e57f694</c> (<paramref name="oldDry"/>, dry periods in the four runs together; there the latest key-on
    /// came <paramref name="oldLatest"/> ms after its tick – both measured with this test).
    /// </summary>
    [Theory]
    [InlineData(true, 120, 30, 5.0, 0, 84.6)]
    [InlineData(true, 120, 33, 5.0, 2, 95.7)]
    [InlineData(true, 120, 36, 3.0, 2, 88.3)]
    [InlineData(true, 120, 36, 5.0, 3, 97.8)]
    [InlineData(true, 120, 36, 10.0, 4, 95.1)]
    [InlineData(true, 60, 36, 10.0, 0, 90.1)]
    [InlineData(false, 120, 36, 5.0, 13, 92.8)]
    [InlineData(false, 120, 36, 10.0, 14, 92.4)]
    public void Single_long_updates_are_heard_no_later_than_in_dosbox(bool bursts, int hz, int ms, double interval, int oldDry,
        double oldLatest)
    {
        int dry = 0;
        double latest = 0;
        for (int seed = 0; seed < Seeds; seed++)
        {
            var loop = NewLoop(bursts, 465 + seed);
            var random = new Random(465 + seed);
            double next = interval * 0.77;
            while (loop.Wall < 60)
            {
                double u = 1.0 / hz + (random.NextDouble() - 0.5) * 0.001;
                if (loop.Wall >= next)
                {
                    u = ms / 1000.0;
                    next += interval;
                }
                loop.Step(u);
            }
            dry += loop.Device.Underruns; // before Delays: it runs the device on without updates
            latest = Math.Max(latest, loop.Delays(1).Max());
        }
        Assert.True(latest <= DosboxChain && dry <= oldDry,
            $"key-on heard up to {latest:F1} ms after its tick (e57f694 {oldLatest}), {dry} dry periods (e57f694 {oldDry})");
    }

    /// <summary>
    /// The update lengths of the Windows sound log (<c>port-latenz-2</c>, 21.12.2026): 120 Hz, a stall of 149.7 ms at the start,
    /// 30.1 ms after 35 s, 35.7 ms after 65 s, 60 Hz from 80 s on. Reasons and extra buffers: the two updates are single, the fill
    /// never exceeds what the longer of them needs (e57f694: +2 and up to 3072 samples), and the rhythm stays that of the menu.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Update_lengths_of_the_windows_log_keep_the_fill_small(bool bursts)
    {
        var loop = NewLoop(bursts, 465);
        var random = new Random(471);
        double[] at = [3, 35, 65], length = [0.1497, 0.0301, 0.0357];
        int k = 0;
        while (loop.Wall < 130)
        {
            double u = (loop.Wall < 80 ? 1.0 / 120 : 1.0 / 60) + (random.NextDouble() - 0.5) * 0.001;
            bool special = k < at.Length && loop.Wall >= at[k];
            int starved = loop.Audio.Starved;
            loop.Step(special ? length[k++] : u);
            if (loop.Audio.Starved > starved && loop.Wall > 5)
                Assert.Equal(HostAudio.StarveReason.Single, loop.Audio.LastStarveReason);
            if (special && k > 1) Assert.Equal(length[k - 1] * 1000, loop.Audio.Longest.TotalMilliseconds, 0.01);
            if (loop.Wall is > 5 and < 79) Assert.InRange(loop.Audio.Rhythm.TotalMilliseconds, 8, 9);
            if (loop.Wall is > 5 and < 79)
            {
                int cover = HostAudio.CoverFor(TimeSpan.FromSeconds(0.0357), Rate, Chunk, loop.Audio.Burst);
                Assert.True(loop.Audio.Fill <= cover, $"{loop.Wall:F1} s: fill {loop.Audio.Fill}, a 35.7-ms update needs {cover}");
            }
        }
        Assert.InRange(loop.Delays(5).Max(), 0, DosboxChain);
    }

    /// <summary>
    /// The fill for a single update: the periods taken during it and one spare (60 Hz reserve: two); at bursts the spare one is
    /// left out where the lead then stays within <see cref="HostAudio.MostSingleLead"/> (2998 samples), and kept where it cannot.
    /// </summary>
    [Theory]
    [InlineData(0.036, 0, 2048)]    // ⌊1588 / 256⌋ + 1 + 1
    [InlineData(0.036, 600, 2304)]  // ⌊(1588 + 344) / 256⌋ + 1 + 1 = 9, lead 2904
    [InlineData(0.036, 700, 2048)]  // 9 again, but lead 3004 > 2998: without the spare one
    [InlineData(0.049, 700, 3072)]  // 12, and 11 without the spare one is still above 2998: kept
    public void Cover_of_a_single_update(double seconds, int burst, int fill) =>
        Assert.Equal(fill, HostAudio.CoverFor(TimeSpan.FromSeconds(seconds), Rate, Chunk, burst));

    /// <summary>
    /// The rhythm: single updates are left out as long as they are at most 3 % of the window's (14 of 480 at 120 Hz); lengths
    /// within the reserve (8 ms) of the usual ones and frequent long ones belong to it.
    /// </summary>
    [Fact]
    public void Rhythm_leaves_out_single_long_updates_only()
    {
        var loop = NewLoop(false, 465);
        void Steps(int n, double u) { for (int i = 0; i < n; i++) loop.Step(u); }
        Steps(600, 1.0 / 120);
        loop.Step(0.036);
        Assert.Equal(36, loop.Audio.Longest.TotalMilliseconds, 0.01);
        Assert.Equal(1000.0 / 120, loop.Audio.Rhythm.TotalMilliseconds, 0.01);
        loop.Step(0.016);
        Assert.Equal(16, loop.Audio.Rhythm.TotalMilliseconds, 0.01);
        Steps(600, 1.0 / 120);
        Assert.Equal(1000.0 / 120, loop.Audio.Rhythm.TotalMilliseconds, 0.01);
        // a slow phase: the updates of 36 ms become the rhythm once they are more than 3 % of the window
        Steps(10, 0.036);
        Assert.Equal(1000.0 / 120, loop.Audio.Rhythm.TotalMilliseconds, 0.01);
        Steps(10, 0.036);
        Assert.Equal(36, loop.Audio.Rhythm.TotalMilliseconds, 0.01);
        // reserve for the rhythm again; the extra buffers of the single updates before need no more than that
        Assert.Equal(HostAudio.FillFor(loop.Audio.Rhythm, Rate, Chunk, 0, loop.Audio.Burst), loop.Audio.Fill);
    }

    /// <summary>
    /// What <see cref="HostAudio"/> does with the window's update length, which <see cref="HostGame"/> gave it before #473: a long update
    /// is one with much work. Its length is taken at its start, the queue is read after the work, so the device seems to run ahead
    /// by the work: 36 ms of work every 20 s count as a burst, and burst and length both enter the fill and the lead (measured under
    /// Windows on <c>cb67486</c>, #465: fill up to 3584, <see cref="HostAudio.Extra"/> 0, loading heard later than in DOSBox). The host
    /// gives the time between the top-ups instead (<see cref="TopUpTimer"/>, <see cref="HostAudioWorkTests"/>; docs/analyse/TON.md §8).
    /// </summary>
    [Fact]
    public void Work_within_an_update_still_counts_as_a_burst()
    {
        var loop = NewLoop(true, 465);
        var random = new Random(465);
        double next = 15, before = 0;
        int calm = 0, burst = 0, fill = 0;
        while (loop.Wall < 60)
        {
            double u = Math.Max(1.0 / 120 + (random.NextDouble() - 0.5) * 0.001, before), work = 0.001;
            if (loop.Wall >= next)
            {
                if (calm == 0) calm = burst;
                work = 0.036;
                next += 20;
            }
            loop.Step(u, work: work);
            before = work + 0.001;
            burst = Math.Max(burst, loop.Audio.Burst);
            fill = Math.Max(fill, loop.Audio.Fill);
        }
        Assert.InRange(calm, 0, 3 * Chunk);
        Assert.InRange(burst, 0.036 * Rate, 0.036 * Rate + 3 * Chunk);
        Assert.InRange(fill, 3072, 4096);
        Assert.Equal(0, loop.Audio.Extra);
        Assert.True(loop.Delays(5).Max() > DosboxChain);
    }
}
