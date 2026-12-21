using Traders.App.Audio;
using Traders.App.Timing;

namespace Traders.Tests.Audio;

/// <summary>
/// Fill control and lead of the host's sound output (fix ton-latenz, #447): the queue is topped up just enough for the
/// longest host update, a write sounds a fixed time after its tick (fill plus one device period), stalls and dry runs of the
/// device do not stay in the lead, and slow hosts do not run the device dry. Device: <see cref="SimulatedSdlDevice"/>
/// (SDL_QueueAudio, 256-sample periods at 44.1 kHz, as <see cref="SdlPcmOutput.RequestedDeviceSamples"/>).
/// </summary>
public class HostAudioLatencyTests
{
    private const int Rate = 44_100, Chunk = SdlPcmOutput.RequestedDeviceSamples;

    [Theory]
    [InlineData(1.0 / 60, 512, 0, 1536)]   // 735 samples per update: two periods at most, one more in reserve (8 ms)
    [InlineData(1.0 / 120, 512, 0, 1024)]
    [InlineData(1.0 / 30, 512, 0, 2048)]
    [InlineData(1.0 / 60, 512, 2, 2560)]   // two dry runs
    [InlineData(0.05, 512, 0, 3072)]       // HostAudio.LongestUpdate
    [InlineData(0.3, 512, 0, 11776)]       // sized for HostAudio.MaxUpdate (0.25 s) at most; stalls: HostAudio.Update
    [InlineData(1.0 / 60, 256, 0, 1280)]   // three periods at most, two in reserve
    [InlineData(1.0 / 120, 256, 0, 1024)]
    [InlineData(1.0 / 60, 441, 0, 1323)]   // WASAPI's 10 ms period
    public void Fill_covers_the_device_periods_of_the_longest_update(double update, int chunk, int extra, int fill) =>
        Assert.Equal(fill, HostAudio.FillFor(TimeSpan.FromSeconds(update), Rate, chunk, extra));

    /// <summary>A host loop: updates of the given lengths, the device on the same wall clock, a key on and off every 20 ticks.</summary>
    internal sealed class Loop
    {
        public readonly SimulatedSdlDevice Device;
        public readonly HostAudio Audio;
        private readonly HostClock _clock = new();
        private long _written;
        public double Wall;
        public readonly List<(long Tick, long Target)> KeyOns = [];
        public int MinBefore = int.MaxValue, MaxBefore;

        /// <summary>Device clock against the host clock (1.01: the device plays 1 % faster).</summary>
        public double DeviceSpeed = 1;

        /// <param name="device">The device (default: <see cref="SimulatedSdlDevice"/> with <paramref name="chunk"/>-sample periods).</param>
        /// <param name="writes">Ticks that write (default: every tick; the game writes far less often, #465).</param>
        public Loop(bool hostTime = true, int chunk = Chunk, SimulatedSdlDevice? device = null, Func<long, bool>? writes = null)
        {
            Device = device ?? new SimulatedSdlDevice(Rate, chunk);
            _writes = writes;
            Audio = new HostAudio(Device);
            HostTime = hostTime;
        }

        public bool HostTime { get; }

        private readonly Func<long, bool>? _writes;

        /// <summary>
        /// One host update of <paramref name="seconds"/>: the writes of the ticks up to the host's and <paramref name="ahead"/>
        /// ticks beyond (the computing time runs the original's work of a retrace at once, #429), then the top-up,
        /// <paramref name="work"/> seconds later (the update's own work; the next update must be at least as long).
        /// </summary>
        public void Step(double seconds, int ahead = 0, double work = 0)
        {
            Wall += seconds;
            Device.Advance(Wall * DeviceSpeed);
            _clock.Advance(TimeSpan.FromSeconds(seconds));
            if (HostTime) Audio.SetHostTime(_clock.Clocks);
            while (_written < _clock.Ticks + ahead)
            {
                long t = ++_written;
                if (_writes is not null && !_writes(t)) continue;
                bool on = t % 20 == 0;
                Audio.Write(t, 0xa0, 0x44);
                Audio.Write(t, 0xb0, (byte)(on ? 0x32 : 0x12));
                if (on) KeyOns.Add((t, Audio.Scheduler!.LastTarget));
            }
            if (work > 0) Device.Advance((Wall + work) * DeviceSpeed);
            Audio.Update(TimeSpan.FromSeconds(seconds));
            if (Wall > 1)
            {
                MinBefore = Math.Min(MinBefore, Audio.QueuedBefore);
                MaxBefore = Math.Max(MaxBefore, Audio.QueuedBefore);
            }
        }

        /// <summary>Wall time from each key-on's tick to the moment its sample is heard, in ms, for ticks from <paramref name="from"/> s on.</summary>
        public List<double> Delays(double from)
        {
            Device.Advance((Wall + 0.2) * DeviceSpeed);
            return KeyOns.Where(k => k.Tick / HostClock.TimerHz >= from)
                .Select(k => (Device.HeardAt(k.Target) - k.Tick / HostClock.TimerHz) * 1000).Where(d => !double.IsNaN(d)).ToList();
        }
    }

    /// <summary>
    /// 60 Hz with ±2 ms jitter for 60 s: no gap, the queue before an update stays between one period and the fill, every key-on
    /// is heard the same time after its tick (fill 1536 + one period 256 = 1792 samples, 40.6 ms, after the sample SDL takes
    /// next, which plays up to two periods later: 51 ms here), and no correction. Before #447 the lead was 3 × 735 samples
    /// behind a queue of 2–3 such buffers (probe SoundLatencyProbe: 58–80 ms, docs/analyse/TON.md §8).
    /// </summary>
    [Fact]
    public void Steady_updates_keep_the_fill_in_band_and_a_fixed_delay()
    {
        var loop = new Loop();
        var random = new Random(447);
        while (loop.Wall < 60) loop.Step(1.0 / 60 + (random.NextDouble() - 0.5) * 0.004);
        Assert.Equal(0, loop.Device.Underruns);
        Assert.Equal(1536, loop.Audio.Fill);
        Assert.InRange(loop.MinBefore, Chunk, 1536);
        Assert.InRange(loop.MaxBefore, Chunk, 1536);
        var delays = loop.Delays(1);
        Assert.True(delays.Count > 200);
        Assert.InRange(delays.Min(), 34, 52);
        Assert.InRange(delays.Max(), 34, 52);
        // the first write, and once when the fill grows with the jitter seen (1280 to 1536 samples) in the first quarter second
        Assert.InRange(loop.Audio.Scheduler!.Anchorings, 1, 2);
        Assert.Equal(0, loop.Audio.Scheduler.Corrections);
    }

    /// <summary>
    /// A first update of 0.25 s (window, JIT) and a stall of 60 ms every 20 s: after each the lead returns to the band within
    /// a second. Before #447 every stall stayed in the lead up to 0.3 s (probe: 66–328 ms after the stalls).
    /// </summary>
    [Fact]
    public void Stalls_do_not_add_up_in_the_delay()
    {
        var loop = new Loop();
        loop.Step(0.25);
        long n = 0;
        while (loop.Wall < 100) loop.Step(1.0 / 60 + (++n % 1200 == 600 ? 0.06 : 0));
        var delays = loop.Delays(1);
        // one second after each stall the delay is back in the band
        var settled = loop.KeyOns.Select((k, i) => (k, d: delays.ElementAtOrDefault(i)))
            .Where(x => x.k.Tick / HostClock.TimerHz % 20 is > 11 and < 19).Select(x => x.d).ToList();
        Assert.True(settled.Count > 100);
        Assert.InRange(settled.Max(), 34, 52);
        Assert.InRange(delays.Max(), 34, 120);
        Assert.Equal(0, loop.Audio.Extra); // stalls are no reason for a larger fill
    }

    /// <summary>
    /// A slow host (updates of 30–45 ms): the fill grows with the longest update, the device runs dry at most while the
    /// window has not seen the longest update yet, then never again; the delay stays a fill and a period after the tick.
    /// </summary>
    [Fact]
    public void Slow_host_does_not_run_the_device_dry()
    {
        var loop = new Loop();
        var random = new Random(1);
        while (loop.Wall < 2) loop.Step(0.030 + random.NextDouble() * 0.015);
        int early = loop.Device.Underruns;
        while (loop.Wall < 60) loop.Step(0.030 + random.NextDouble() * 0.015);
        Assert.Equal(early, loop.Device.Underruns);
        Assert.InRange(early, 0, 2);
        Assert.InRange(loop.Audio.Fill, 2560, 3072); // (⌊1985/256⌋ + 1 + 2) · 256 for 45 ms, at most + two extra periods
        var delays = loop.Delays(5);
        Assert.InRange(delays.Max() - delays.Min(), 0, 30);
        Assert.InRange(delays.Max(), 50, 110);
    }

    /// <summary>
    /// A dry run at an update within the rhythm's reserve (24.5 ms at 60 Hz just when the device takes five periods during it)
    /// adds a device period to the fill; 30 s without one take it back. Then it is forgotten: the extra periods of single long
    /// updates (36 ms) that become the rhythm do not add to its reserve again (<see cref="HostAudio.Extra"/>, #471).
    /// </summary>
    [Fact]
    public void A_dry_run_adds_a_period_and_it_is_taken_back()
    {
        // the device's phase against the updates moves with their number: take the first at which the update empties the queue
        Loop loop;
        int n = 120;
        do
        {
            loop = new Loop();
            for (int i = 0; i < n; i++) loop.Step(1.0 / 60);
            loop.Step(0.0245);
        }
        while (loop.Audio.Starved == 0 && ++n < 200);
        Assert.Equal(HostAudio.StarveReason.Irregular, loop.Audio.LastStarveReason);
        Assert.Equal(1, loop.Audio.Extra);
        Assert.Equal(HostAudio.FillFor(TimeSpan.FromMilliseconds(24.5), Rate, Chunk, 1), loop.Audio.Fill);
        for (int i = 0; i < 60 * 5; i++) loop.Step(1.0 / 60);
        Assert.Equal(1280 + Chunk, loop.Audio.Fill);
        for (int i = 0; i < 60 * 26; i++) loop.Step(1.0 / 60);
        Assert.Equal(0, loop.Audio.Extra);
        Assert.Equal(1280, loop.Audio.Fill);
        for (int i = 0; i < 20; i++) loop.Step(0.036);
        Assert.Equal(36, loop.Audio.Rhythm.TotalMilliseconds, 0.01);
        Assert.True(loop.Audio.Extra > 0);
        Assert.Equal(HostAudio.FillFor(TimeSpan.FromMilliseconds(36), Rate, Chunk, 0), loop.Audio.Fill);
    }

    /// <summary>
    /// A dry run at a single long update (two of 40 ms at 60 Hz) adds a period too, but the fill is the one that covers such an
    /// update (fix ton-extra, #471 F2; before: reserve and extra period on top of 40 ms, 2560 samples).
    /// </summary>
    [Fact]
    public void A_dry_run_at_a_single_long_update_covers_that_update_only()
    {
        var loop = new Loop();
        for (int i = 0; i < 120; i++) loop.Step(1.0 / 60);
        loop.Step(0.040);
        loop.Step(0.040);
        Assert.Equal(HostAudio.StarveReason.Single, loop.Audio.LastStarveReason);
        Assert.Equal(1, loop.Audio.Extra);
        // 40 ms (1764 samples): (6 + 1 + 1) periods of 256
        Assert.Equal(2048, loop.Audio.Fill);
        for (int i = 0; i < 60 * 31; i++) loop.Step(1.0 / 60);
        Assert.Equal(0, loop.Audio.Extra);
        Assert.Equal(1280, loop.Audio.Fill);
    }

    /// <summary>
    /// Writes whose ticks run up to 50 ms ahead of the host time (computing time, #429) keep that distance: no re-anchoring when
    /// the ticks fall back to the host time, delay the same as without. Counter-check: without the host time
    /// (<see cref="HostAudio.SetHostTime"/> not called) a write is placed by its arrival, the ahead-run is lost and the next
    /// update's ticks land in the past (re-anchoring).
    /// </summary>
    [Fact]
    public void Ticks_ahead_of_the_host_keep_their_distance()
    {
        foreach (bool hostTime in new[] { true, false })
        {
            var loop = new Loop(hostTime);
            for (int i = 0; i < 300; i++) loop.Step(1.0 / 60, ahead: i % 30 < 3 ? 3 : 0);
            if (hostTime) Assert.Equal(1, loop.Audio.Scheduler!.Anchorings);
            else Assert.True(loop.Audio.Scheduler!.Anchorings > 1, $"{loop.Audio.Scheduler.Anchorings} anchorings");
        }
    }
}
