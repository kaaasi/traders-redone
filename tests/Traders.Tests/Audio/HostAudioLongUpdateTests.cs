using Traders.App.Audio;

namespace Traders.Tests.Audio;

/// <summary>
/// Host updates longer than <see cref="HostAudio.LongestUpdate"/> (fix ton-stockung, #454 F1): a slow PC that updates below
/// 20 frames per second all the time (NUC6CAY, Celeron J3455) takes such updates as its rhythm, not as stalls, and the device
/// queue covers them; rare stalls stay stalls and do not enlarge the fill. Measure: dry runs of the device
/// (<see cref="SimulatedSdlDevice.Underruns"/>) against the sound output before #447 (<see cref="BaseUnderruns"/>).
/// </summary>
public class HostAudioLongUpdateTests
{
    private const int Rate = 44_100;

    /// <summary>
    /// The host's sound output before #447 (<c>9db919f</c>) on the same simulated device: each update tops the queue up to three
    /// buffers of 735 samples (1/60 s), a partly played buffer counted as one (SDL_GetQueuedAudioSize rounded up, as its
    /// SdlPcmOutput.PendingBuffers), device periods of 512 samples as it opened the device. Gives the device's dry runs over
    /// <paramref name="seconds"/> of updates of the given lengths.
    /// </summary>
    internal static int BaseUnderruns(Func<long, double> update, double seconds, int chunk = 512) =>
        BaseDevice(update, seconds, chunk).Underruns;

    /// <summary>The device of <see cref="BaseUnderruns"/> after the run (dry runs and the length of the gaps).</summary>
    internal static SimulatedSdlDevice BaseDevice(Func<long, double> update, double seconds, int chunk = 512, double deviceSpeed = 1)
    {
        const int buffer = Rate / 60, queuedBuffers = 3;
        var device = new SimulatedSdlDevice(Rate, chunk);
        var samples = new short[buffer];
        double wall = 0;
        for (long n = 0; wall < seconds; n++)
        {
            wall += update(n);
            device.Advance(wall * deviceSpeed);
            int pending = (device.QueuedSamples + buffer - 1) / buffer;
            for (; pending < queuedBuffers; pending++) device.Submit(samples);
        }
        return device;
    }

    private static HostAudioLatencyTests.Loop Run(Func<long, double> update, double seconds, int chunk = 256)
    {
        var loop = new HostAudioLatencyTests.Loop(chunk: chunk);
        for (long n = 0; loop.Wall < seconds; n++) loop.Step(update(n));
        return loop;
    }

    /// <summary>
    /// The model of the sound output before #447 gives the dry runs measured in review 2026-12-20-ton-latenz §2 (temporary
    /// test there, 30 s of fixed update lengths, base <c>9db919f</c>): 45 ms 292, 55 ms 545, 70 ms 868.
    /// </summary>
    [Theory]
    [InlineData(45, 292)]
    [InlineData(55, 545)]
    [InlineData(70, 868)]
    public void Base_model_gives_the_dry_runs_of_the_review(int ms, int underruns) =>
        Assert.Equal(underruns, BaseUnderruns(_ => ms / 1000.0, 30));

    /// <summary>
    /// Fixed update lengths for 30 s: at most as many dry runs as before #447, none after the first second (the window has
    /// taken the length as the host's rhythm after two updates, #458; three before), the fill covers the update (<see cref="HostAudio.FillFor"/>),
    /// and every key-on is heard the same time after its tick. Before the fix 55 ms gave 2439 dry runs and 70 ms 3021 (review §2:
    /// every update was a stall, the fill stayed 1280).
    /// </summary>
    [Theory]
    [InlineData(40)]
    [InlineData(45)]
    [InlineData(55)]
    [InlineData(70)]
    [InlineData(100)]
    public void Fixed_long_updates_run_the_device_dry_no_more_than_before_447(int ms)
    {
        double u = ms / 1000.0;
        var loop = Run(_ => u, 30);
        int base_ = BaseUnderruns(_ => u, 30);
        Assert.True(loop.Device.Underruns <= base_, $"{ms} ms: {loop.Device.Underruns} dry runs, before #447 {base_}");
        Assert.DoesNotContain(loop.Device.UnderrunTimes, t => t > 1);
        Assert.Equal(ms, loop.Audio.Longest.TotalMilliseconds, 0.01);
        Assert.Equal(HostAudio.FillFor(loop.Audio.Longest, Rate, 256, 0), loop.Audio.Fill);
        Assert.Equal(0, loop.Audio.Extra);
        var delays = loop.Delays(5);
        Assert.True(delays.Count > 50);
        Assert.InRange(delays.Max() - delays.Min(), 0, 1000.0 * 2 * 256 / Rate + 0.5);
    }

    /// <summary>
    /// A slow PC with uneven updates (50–80 ms, about 15 frames per second) for 60 s: no dry run after the first second, at most
    /// as many as before #447 (which ran dry over a third of the time). The longest update of the stall window (10 s) counts as
    /// a stall, the second longest sizes the fill (#458; before: the third longest of 4 s); its reserve (8 ms) covers the rest.
    /// </summary>
    [Fact]
    public void Uneven_slow_updates_do_not_run_the_device_dry()
    {
        var random = new Random(454);
        var lengths = Enumerable.Range(0, 2000).Select(_ => 0.050 + random.NextDouble() * 0.030).ToArray();
        var loop = Run(n => lengths[n], 60);
        int base_ = BaseUnderruns(n => lengths[n], 60);
        Assert.True(loop.Device.Underruns <= base_, $"{loop.Device.Underruns} dry runs, before #447 {base_}");
        Assert.DoesNotContain(loop.Device.UnderrunTimes, t => t > 1);
        Assert.InRange(loop.Audio.Longest.TotalMilliseconds, 70, 80);
    }

    /// <summary>
    /// The device period stays 256 samples on a slow PC: with 512-sample periods (SDL might give those on another driver) the
    /// fixed update lengths run the device dry no more than before #447 either – the fill follows the period
    /// (<see cref="HostAudio.FillFor"/>), so a larger device buffer only adds delay.
    /// </summary>
    [Theory]
    [InlineData(55)]
    [InlineData(70)]
    public void Long_updates_with_512_sample_periods(int ms)
    {
        double u = ms / 1000.0;
        var loop = Run(_ => u, 30, chunk: 512);
        Assert.True(loop.Device.Underruns <= BaseUnderruns(_ => u, 30), $"{loop.Device.Underruns} dry runs");
        Assert.DoesNotContain(loop.Device.UnderrunTimes, t => t > 1);
    }

    /// <summary>
    /// Rare stalls stay stalls: at 60 Hz, one update of 60 ms within the stall window (10 s) leaves the fill at 1280 samples
    /// (29 ms, the normal latency of #447), also when the next comes 11 s later; a second one within the window makes the long
    /// updates recur (fill for 60 ms, fix ton-fenster, #458 F1), and ten seconds without one take it back. Before #458 two per
    /// 4 s stayed stalls (#454 F1).
    /// </summary>
    [Fact]
    public void One_stall_in_the_stall_window_is_a_stall_two_recur()
    {
        var loop = new HostAudioLatencyTests.Loop();
        for (int i = 0; i < 120; i++) loop.Step(1.0 / 60);
        loop.Step(0.060);
        for (int i = 0; i < 60 * 11; i++) loop.Step(1.0 / 60);
        loop.Step(0.060);
        for (int i = 0; i < 60; i++) loop.Step(1.0 / 60);
        Assert.Equal(1280, loop.Audio.Fill);
        Assert.Equal(1000.0 / 60, loop.Audio.Longest.TotalMilliseconds, 0.01);
        loop.Step(0.060);
        Assert.Equal(60, loop.Audio.Longest.TotalMilliseconds, 0.01);
        Assert.Equal(HostAudio.FillFor(loop.Audio.Longest, Rate, 256, loop.Audio.Extra), loop.Audio.Fill);
        Assert.True(loop.Audio.Fill > 2560);
        for (int i = 0; i < 60 * 11; i++) loop.Step(1.0 / 60);
        Assert.Equal(1000.0 / 60, loop.Audio.Longest.TotalMilliseconds, 0.01);
        Assert.Equal(HostAudio.FillFor(loop.Audio.Longest, Rate, 256, loop.Audio.Extra), loop.Audio.Fill);
    }

    /// <summary>
    /// Rare spikes at 60 Hz (one update of 40 ms every 5 s, 120 s): the fill takes them as the longest update while they are in
    /// the window, at most three dry runs (review §2: 3 in 120 s); a slow phase of 70 ms updates and the return to 60 Hz: the
    /// fill follows it at once and returns when no long update is left in the stall window (10 s, #458). The first update of the
    /// slow phase is a stall: the device runs dry no longer than when the phase starts from calm play at 60 Hz without spikes
    /// (until fix ton-extra, #471, the reserve and the extra buffers on top of a spike happened to hold back most of it, at most
    /// 3 dry periods, for a key-on heard up to 87 ms after its tick; a fill that covers 70 ms cannot stay below DOSBox's 84 ms).
    /// </summary>
    [Fact]
    public void Spikes_and_a_slow_phase_are_followed_both_ways()
    {
        var loop = Run(n => n % 300 == 150 ? 0.040 : 1.0 / 60, 120);
        Assert.InRange(loop.Device.Underruns, 0, 3);
        int before = loop.Device.Underruns;
        for (int i = 0; i < 15 * 10; i++) loop.Step(0.070);
        Assert.Equal(70, loop.Audio.Longest.TotalMilliseconds, 0.01);
        var calm = Run(_ => 1.0 / 60, 120);
        for (int i = 0; i < 15 * 10; i++) calm.Step(0.070);
        Assert.InRange(calm.Device.Underruns, 1, 14); // e57f694: 14
        Assert.InRange(loop.Device.Underruns - before, 0, calm.Device.Underruns);
        for (int i = 0; i < 60 * 9; i++) loop.Step(1.0 / 60);
        Assert.Equal(70, loop.Audio.Longest.TotalMilliseconds, 0.01);
        for (int i = 0; i < 60 * 2; i++) loop.Step(1.0 / 60);
        Assert.Equal(1000.0 / 60, loop.Audio.Longest.TotalMilliseconds, 0.01);
    }

    /// <summary>
    /// On a slow rhythm (70 ms) a stall of 200 ms per stall window (10 s) stays a stall: the fill stays sized for 70 ms (it does
    /// not follow the longest update), the stalls add no extra period. A dry run within the rhythm – the device ran 30 ms ahead of
    /// the host clock – is a burst for the host (the device took more than the update's length, fix ton-wasapi #465): the fill
    /// follows the burst taken (<see cref="HostAudio.Burst"/>, at least the 753 samples the queue held beyond the update) instead
    /// of adding a device period (<see cref="HostAudio.Extra"/>, until #465).
    /// </summary>
    [Fact]
    public void Stalls_on_a_slow_rhythm_stay_stalls_and_dry_runs_within_it_follow_the_burst()
    {
        var loop = Run(_ => 0.070, 3);
        loop.Step(0.200);
        for (int i = 0; i < 150; i++) loop.Step(0.070);
        loop.Step(0.200);
        for (int i = 0; i < 10; i++) loop.Step(0.070);
        Assert.Equal(70, loop.Audio.Longest.TotalMilliseconds, 0.01);
        Assert.Equal(0, loop.Audio.Extra);
        Assert.Equal(HostAudio.FillFor(loop.Audio.Longest, Rate, 256, 0), loop.Audio.Fill);
        int before = loop.Audio.Starved;
        loop.Wall += 0.030;
        loop.Step(0.070);
        Assert.Equal(before + 1, loop.Audio.Starved);
        Assert.Equal(HostAudio.StarveReason.Burst, loop.Audio.LastStarveReason);
        Assert.Equal(0, loop.Audio.Extra);
        Assert.InRange(loop.Audio.Burst, 3840 - 3087, 3840 - 3087 + 1);
        Assert.Equal(HostAudio.FillFor(loop.Audio.Longest, Rate, 256, 0, loop.Audio.Burst), loop.Audio.Fill);
        Assert.True(loop.Audio.Fill > HostAudio.FillFor(loop.Audio.Longest, Rate, 256, 1));
    }
}
