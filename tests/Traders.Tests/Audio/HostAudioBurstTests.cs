using Traders.App.Audio;
using Traders.App.Timing;

namespace Traders.Tests.Audio;

/// <summary>
/// A sound device that pulls in bursts as SDL2 over WASAPI does (fix ton-wasapi, #465; Windows measurement #447 of 21.12.2026:
/// queue before an update 256–1280 at a fill of 1280, 0–4 periods of 256 between two updates of 16.6 ms; 194 re-anchorings in
/// 530 s, 3 dry runs at updates of 9–15 ms, <see cref="HostAudio.Extra"/> up to 4 and a lead of 2048–2560 samples at the robot
/// shop). Device: <see cref="SimulatedSdlDevice"/> with a WASAPI period of 441 samples (10 ms), 256-sample chunks and wake-ups
/// up to 3 ms late. Writes as in the game: a key on and off every 20 ticks, ticks of a retrace ahead of the host clock now and
/// then (computing time, #429), and a pause of 2 s every 10 s (no write for more than a second).
/// </summary>
public class HostAudioBurstTests
{
    private const int Rate = 44_100, Chunk = 256, Period = 441;

    private static SimulatedSdlDevice Wasapi(double jitter = 0.003) => new(Rate, Chunk, Period, jitter);

    private static bool GameWrites(long tick) => tick % 20 == 0 && tick / 182 % 10 < 8;

    /// <summary>Runs <paramref name="seconds"/> of updates of <paramref name="update"/>(n) s on the bursting device.</summary>
    private static HostAudioLatencyTests.Loop Run(Func<long, Random, double> update, double seconds, out int starvedAfter1s,
        out int extraMax)
    {
        var loop = new HostAudioLatencyTests.Loop(device: Wasapi(), writes: GameWrites);
        var random = new Random(465);
        starvedAfter1s = 0;
        extraMax = 0;
        for (long n = 0; loop.Wall < seconds; n++)
        {
            int starved = loop.Audio.Starved;
            loop.Step(update(n, random), ahead: n % 40 < 2 ? 2 : 0);
            if (loop.Wall > 1) starvedAfter1s += loop.Audio.Starved - starved;
            extraMax = Math.Max(extraMax, loop.Audio.Extra);
        }
        return loop;
    }

    /// <summary>
    /// The device model: between two updates of 1/60 s it takes 1–4 chunks (two at a WASAPI wake-up, now and then one), with
    /// updates of 1/120 s in between also none; on average 441 samples per 10 ms.
    /// </summary>
    [Fact]
    public void Wasapi_device_takes_whole_chunks_in_bursts()
    {
        var device = Wasapi(jitter: 0);
        var block = new short[8192];
        var taken = new List<int>();
        double wall = 0;
        long before = 0;
        device.Submit(block);
        for (int n = 0; n < 600; n++)
        {
            wall += n % 5 == 0 ? 1.0 / 120 : 1.0 / 60;
            device.Advance(wall);
            long pulled = device.Submitted - device.QueuedSamples;
            taken.Add((int)(pulled - before));
            before = pulled;
            if (device.QueuedSamples < 4096) device.Submit(block);
        }
        Assert.All(taken, t => Assert.Equal(0, t % Chunk));
        Assert.Equal(4 * Chunk, taken.Max());
        Assert.Contains(0, taken);
        Assert.Equal(0, device.Underruns);
        Assert.InRange((double)before / wall, Rate - Period / wall, Rate + 2 * Chunk / wall);
    }

    /// <summary>
    /// Calm play at 60 Hz (±0.5 ms) for 120 s: the device never runs dry, the scheduler anchors once (the first write; at most
    /// one more while the bursts are learned) and does not follow the bursts, <see cref="HostAudio.Extra"/> stays 0, the queue
    /// before an update spans the bursts (256–1280 as measured is not empty), and a key-on is heard no later than the DOSBox
    /// chain (73 ms) after its tick. Before the fix (<c>9aefd1a</c>) the band of two periods was narrower than a burst: the
    /// scheduler anchored anew whenever the device had just taken a burst or had not yet (re-anchorings over the whole run).
    /// </summary>
    [Fact]
    public void Calm_play_with_bursts_neither_reanchors_nor_runs_dry()
    {
        var loop = Run((_, r) => 1.0 / 60 + (r.NextDouble() - 0.5) * 0.001, 120, out int starved, out int extra);
        Assert.Equal(0, starved);
        Assert.Equal(0, loop.Audio.Starved);
        Assert.Equal(0, extra);
        Assert.InRange(loop.Audio.Scheduler!.Anchorings, 1, 2);
        Assert.Equal(0, loop.Audio.Scheduler.Corrections);
        Assert.True(loop.MinBefore > 0, $"queue before an update {loop.MinBefore}–{loop.MaxBefore}");
        var delays = loop.Delays(5);
        Assert.True(delays.Count > 100);
        Assert.InRange(delays.Max(), 0, 73);
        // the lead stays put: no more spread than one burst (two chunks) and the WASAPI period
        Assert.InRange(delays.Max() - delays.Min(), 0, (2.0 * Chunk + Period) / Rate * 1000);
    }

    /// <summary>
    /// Calm play over eight devices (seeds of the wake-ups and the update jitter): the scheduler anchors at most once besides the
    /// first write on each, nine times in all; <c>9aefd1a</c> anchors 3–6 times on each, 36 times in all (#471 F1: with one
    /// device alone the difference is only 2 against 3).
    /// </summary>
    [Fact]
    public void Calm_play_does_not_follow_the_bursts_on_any_device()
    {
        int all = 0;
        for (int seed = 465; seed < 473; seed++)
        {
            var loop = CalmRun(new SimulatedSdlDevice(Rate, Chunk, Period, 0.003, seed), 1.0 / 60, seed, ahead: 2);
            Assert.InRange(loop.Audio.Scheduler!.Anchorings, 1, 2);
            all += loop.Audio.Scheduler.Anchorings;
        }
        Assert.InRange(all, 8, 12);
    }

    /// <summary>
    /// The band above the lead (<see cref="HostAudio.SlackFor"/>: a period and a burst): with updates of 10 ms ± 0.5 ms, the WASAPI
    /// period, the device has by turns just taken a burst or not yet. A write that was placed before a burst is still within the
    /// band after it: no write is pulled back. With the band of two periods (before #465) five of the eight runs re-anchor
    /// "above the band" (#471 F1).
    /// </summary>
    [Fact]
    public void Band_above_the_lead_holds_a_burst()
    {
        Assert.Equal(2 * Chunk, HostAudio.SlackFor(Chunk, Chunk));
        Assert.Equal(Chunk + 700, HostAudio.SlackFor(Chunk, 700));
        for (int seed = 465; seed < 473; seed++)
        {
            var s = CalmRun(Wasapi(jitter: 0), 0.010, seed, ahead: 0).Audio.Scheduler!;
            Assert.Equal(0, s.AnchoringsFor(OplScheduler.AnchorReason.AheadIdle));
            Assert.Equal(0, s.AnchoringsFor(OplScheduler.AnchorReason.AheadPause));
            Assert.Equal(0, s.Corrections);
        }
    }

    private static HostAudioLatencyTests.Loop CalmRun(SimulatedSdlDevice device, double update, int seed, int ahead)
    {
        var loop = new HostAudioLatencyTests.Loop(device: device, writes: GameWrites);
        var random = new Random(seed);
        for (long n = 0; loop.Wall < 120; n++)
            loop.Step(update + (random.NextDouble() - 0.5) * 0.001, ahead: n % 40 < 2 ? ahead : 0);
        return loop;
    }

    /// <summary>
    /// A burst is held for <see cref="HostAudio.BurstHold"/> (#471 F1): the device takes 20 ms of samples ahead of the host clock
    /// once; the fill and the lead sized for it stay as they are when that update has left the <see cref="HostAudio.StallWindow"/>
    /// (10 s), up to 30 s, and then return to those of the even device. Without the hold they fall after 10 s, and larger bursts
    /// that come now and then would swing the fill.
    /// </summary>
    [Fact]
    public void A_burst_is_held_for_thirty_seconds()
    {
        var loop = new HostAudioLatencyTests.Loop();
        for (int i = 0; i < 120; i++) loop.Step(1.0 / 60);
        Assert.Equal(Chunk, loop.Audio.Burst);
        int calm = loop.Audio.Fill;
        loop.Wall += 0.020;
        loop.Step(1.0 / 60);
        int burst = loop.Audio.Burst, fill = loop.Audio.Fill;
        Assert.InRange(burst, 2 * Chunk, 0.020 * Rate + Chunk);
        Assert.True(fill > calm, $"fill {fill}, before the burst {calm}");
        double from = loop.Wall;
        while (loop.Wall < from + HostAudio.BurstHold.TotalSeconds - 0.5)
        {
            loop.Step(1.0 / 60);
            Assert.Equal(burst, loop.Audio.Burst);
            Assert.Equal(fill, loop.Audio.Fill);
        }
        while (loop.Wall < from + (HostAudio.BurstHold + HostAudio.StallWindow).TotalSeconds + 0.5) loop.Step(1.0 / 60);
        Assert.Equal(Chunk, loop.Audio.Burst);
        Assert.Equal(calm, loop.Audio.Fill);
    }

    /// <summary>
    /// The menus at 120 Hz (updates of 8–9 ms) with now and then an update of 15 ms (measured: dry runs at updates of 9–15 ms): the
    /// device runs dry at most while the bursts are not known yet (first second), never later, such a dry run is no reason for
    /// an extra device buffer, and the scheduler anchors at most twice besides the first write.
    /// </summary>
    [Fact]
    public void Updates_at_120_Hz_with_longer_ones_do_not_run_the_device_dry()
    {
        var loop = Run((n, r) => (n % 97 == 50 ? 0.015 : 1.0 / 120) + (r.NextDouble() - 0.5) * 0.001, 120, out int starved,
            out int extra);
        Assert.Equal(0, starved);
        Assert.Equal(0, extra);
        Assert.InRange(loop.Audio.Scheduler!.Anchorings, 1, 3);
        var delays = loop.Delays(5);
        Assert.InRange(delays.Max(), 0, 73);
    }

    /// <summary>
    /// Changing scenes: 120 Hz for 10 s, 60 Hz with one update of 8.3 ms in five for 30 s, 60 Hz with a slow phase (loading:
    /// 0.25 s and 1.7 s of 25-ms updates) every 20 s. No dry run outside the loading stall, no extra buffer from the bursts
    /// alone (measured: <see cref="HostAudio.Extra"/> up to 4, a lead of 2048–2560 samples at the robot shop), and the fill at
    /// the end (60 Hz, bursts) no more than 2048 samples.
    /// </summary>
    [Fact]
    public void Bursts_alone_add_no_extra_buffer()
    {
        var loop = Run((n, r) =>
        {
            double u = n switch
            {
                < 1200 => 1.0 / 120,
                < 3000 => n % 5 == 0 ? 1.0 / 120 : 1.0 / 60,
                _ => (n % 1200) switch { 0 => 0.25, < 70 => 0.025, _ => 1.0 / 60 },
            };
            return u + (r.NextDouble() - 0.5) * 0.001;
        }, 120, out _, out int extra);
        Assert.Equal(0, extra);
        Assert.InRange(loop.Audio.Fill, 1024, 2048);
    }

    /// <summary>
    /// The port as <see cref="Traders.App.HostGame"/> drives it with the key sequence of the Windows final check
    /// (<see cref="SoundLatencyProbe"/>, 200 s, with computing time, updates of 1/60 s ± 0.5 ms) on the bursting device: no dry
    /// run, no extra buffer, at most as many re-anchorings as on the device without bursts (<c>9aefd1a</c>: 4, from ticks of the
    /// computing time behind the host clock) and one more, and a key-on heard no later than 73 ms (DOSBox chain) after its tick.
    /// Before the fix (<c>9aefd1a</c>) the same run anchored 66 times, 48 of them in the rendered past (the device had just
    /// taken a burst) and 17 above the band (it had not yet).
    /// </summary>
    [GameDataFact]
    public void Windows_final_check_on_the_bursting_device()
    {
        var device = Wasapi();
        var log = new StringWriter();
        var random = new Random(2);
        var r = SoundLatencyProbe.Run(true, 200, device: device, soundLog: log,
            updates: _ => 1.0 / 60 + (random.NextDouble() - 0.5) * 0.001);
        string text = log.ToString();
        Assert.Equal(0, r.Underruns);
        Assert.DoesNotContain("Leerlauf Schub", text);
        Assert.DoesNotContain("Leerlauf Unterlauf", text);
        Assert.DoesNotContain("(+1 Gerätepuffer)", text);
        Assert.InRange(r.Anchorings, 1, 6);
        var delays = r.KeyOns.Where(k => k.Wall > 5).Select(k => (k.Heard - k.ModelSeconds) * 1000).ToList();
        Assert.True(delays.Count > 50);
        Assert.InRange(delays.Max(), 0, 73);
    }
}
