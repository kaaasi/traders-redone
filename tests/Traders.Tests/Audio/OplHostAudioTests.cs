using Traders.App.Audio;
using Traders.Audio.Opl;

namespace Traders.Tests.Audio;

/// <summary>Host sound output (lane klang, part 2): scheduling by host ticks, gap-free queueing, running without a device.</summary>
public class OplHostAudioTests
{
    private const int Rate = 44_100;

    private sealed class FakeOutput : IPcmOutput
    {
        public List<short[]> Buffers { get; } = [];
        /// <summary>Samples the device has taken.</summary>
        public long Taken { get; set; }
        public long Total => Buffers.Sum(b => (long)b.Length);
        public int SampleRate => Rate;
        public int QueuedSamples => (int)(Total - Taken);
        public int DeviceSamples => 512;
        public void Submit(ReadOnlySpan<short> samples) => Buffers.Add(samples.ToArray());
        public void Dispose() { }
        public short[] All() => Buffers.SelectMany(b => b).ToArray();
    }

    private static readonly TimeSpan Frame60 = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 60);

    private static readonly (byte Reg, byte Value)[] ToneOn =
    [
        (0x20, 0x01), (0x40, 0x3f), (0x60, 0x00), (0x23, 0x21), (0x43, 0x00), (0x63, 0xf0), (0x83, 0x08),
        (0xc0, 0x01), (0xa0, 0x44), (0xb0, 0x32),
    ];

    private static int FirstLoud(short[] s, int from = 0)
    {
        for (int i = from; i < s.Length; i++) if (Math.Abs((int)s[i]) > 1000) return i;
        return -1;
    }

    [Fact]
    public void Create_never_throws_and_the_host_can_run_without_sound_device()
    {
        using var audio = HostAudio.Create(log: TextWriter.Null);
        audio.Write(0, 0xb0, 0x20);
        audio.Update(0, Frame60);
        audio.Update(1, Frame60);
        if (audio.IsSilent) Assert.Null(audio.Scheduler);
    }

    [Fact]
    public void Silent_instance_drops_writes()
    {
        using var audio = new HostAudio(null);
        Assert.True(audio.IsSilent);
        for (int i = 0; i < 100; i++) audio.Write(i, 0xb0, 0x20);
        audio.Update(100, Frame60);
    }

    /// <summary>
    /// The queue is topped up to the fill target (fix ton-latenz, #447): the longest update of the window plus one device buffer
    /// and the margin, so a 60 Hz host keeps about 1 500 samples (34 ms) instead of three buffers of 1/60 s plus a latency of
    /// another three. Counter-check: a fixed target of three buffers gives 2 205.
    /// </summary>
    [Fact]
    public void Update_fills_the_queue_to_the_fill_target_of_the_update_rate()
    {
        var output = new FakeOutput();
        using var audio = new HostAudio(output);
        audio.Update(0, Frame60);
        Assert.Equal(audio.FillTarget, output.QueuedSamples);
        int frame = Rate / 60;
        for (int i = 1; i <= 10; i++)
        {
            output.Taken += frame;
            audio.Update(i, Frame60);
        }
        Assert.Equal((int)(Frame60.Ticks * Rate / TimeSpan.TicksPerSecond) + 512 + HostAudio.MarginSamples, audio.FillTarget);
        Assert.Equal(audio.FillTarget, output.QueuedSamples);
        Assert.Equal(output.Total, audio.Scheduler!.Rendered);
        Assert.Equal(0, audio.Starved);
    }

    [Fact]
    public void Write_sounds_after_the_lead_and_follows_the_tick_spacing()
    {
        // host loop: 60 updates per second, the device takes what the host time played, writes are made when their tick comes
        var output = new FakeOutput();
        using var audio = new HostAudio(output);
        var clock = new Traders.App.Timing.HostClock();
        var script = ToneOn.Select(w => (Tick: 10L, w.Reg, w.Value)).ToList();
        script.Add((10 + 73, 0xb0, 0x12));      // key off about one second later
        script.Add((10 + 2 * 73, 0xb0, 0x32));  // key on again
        int next = 0;
        for (int i = 0; i < 240; i++)
        {
            clock.Advance(Frame60);
            while (next < script.Count && script[next].Tick <= clock.Ticks)
            {
                audio.Write(script[next].Tick, script[next].Reg, script[next].Value);
                next++;
            }
            output.Taken = Math.Min(output.Total, (long)Math.Round(clock.Clocks * (double)Rate / Traders.App.Timing.HostClock.PitHz));
            audio.Update(clock.Ticks, Frame60);
        }
        var pcm = output.All();

        int on = FirstLoud(pcm);
        // the key on leaves the queue one lead after its tick (± one tick: the host steers with whole ticks; plus the rise of
        // the sine and one chip sample for each of the nine writes before the key on, OplStream)
        long tickSample = (long)Math.Ceiling(10 * 16384.0 * Rate / 1_193_182);
        Assert.InRange(on - tickSample, audio.Lead - 610, audio.Lead + 610 + 20);
        // second key on 146 ticks (146 · 16384 / 1 193 182 s) after the first
        int expected = on + (int)Math.Round(146 * 16384.0 * Rate / 1_193_182);
        int again = FirstLoud(pcm, on + Rate * 3 / 2);
        int spacing = expected - on;
        Assert.InRange(again, expected - spacing / 100, expected + spacing / 100); // steering glides at 1 % at most
        Assert.Equal(0, audio.Scheduler!.Jumps);
    }

    [Fact]
    public void Late_writes_are_reanchored_in_order()
    {
        var s = new OplScheduler(Rate, latencySamples: 2205);
        s.Enqueue(new OplWrite(0, 0x20, 0x01));
        s.Render(new short[Rate * 2]);            // device ran on (stall of the game)
        s.Enqueue(new OplWrite(1, 0x23, 0x21));   // tick 1 is long past
        s.Enqueue(new OplWrite(1, 0x63, 0xf0));
        s.Enqueue(new OplWrite(1, 0xa0, 0x44));
        s.Enqueue(new OplWrite(1, 0xb0, 0x32));
        Assert.Equal(2, s.Anchorings);
        var pcm = new short[Rate];
        s.Render(pcm);
        Assert.InRange(FirstLoud(pcm), 2205, 2215);
        Assert.Equal(0, s.Pending);
    }

    [Fact]
    public void Writes_of_one_tick_keep_their_order()
    {
        var s = new OplScheduler(Rate, latencySamples: 100);
        // key on first, then mute with total level: the order decides between tone and silence
        foreach (var (r, v) in ToneOn) s.Enqueue(new OplWrite(5, r, v));
        s.Enqueue(new OplWrite(5, 0x43, 0x3f));
        var pcm = new short[Rate / 2];
        s.Render(pcm);
        // the key on sounds for the one chip sample before the mute (writes one per chip sample, OplStream), then silence
        Assert.True(pcm.AsSpan(200).ToArray().Max(v => Math.Abs((int)v)) < 100);
    }

    /// <summary>
    /// R9K-3 (#256): a write for an earlier tick queued after a re-anchoring by a later tick (the effect and music streams
    /// share one OPL2, their writes of neighbouring ticks interleave) goes neither before that write's sample position nor
    /// before it in order: the tone switched on by the re-anchoring write is muted by the later-queued earlier one.
    /// Counter-check: <c>target = Math.Max(target, _lastTarget)</c> removed (mutation M10) → red.
    /// </summary>
    [Fact]
    public void A_write_after_a_reanchoring_by_a_later_tick_keeps_its_order()
    {
        // latency above one tick (about 605 samples): tick 39 lands after the render position but before tick 40's target
        var s = new OplScheduler(Rate, latencySamples: 2000);
        s.Enqueue(new OplWrite(1, 0x20, 0x01));
        s.Render(new short[Rate]); // stall: tick 40 would land in the past
        foreach (var (r, v) in ToneOn) s.Enqueue(new OplWrite(40, r, v));
        Assert.Equal(2, s.Anchorings);
        long reanchored = s.LastTarget;
        s.Enqueue(new OplWrite(39, 0x43, 0x3f)); // earlier tick, queued later
        Assert.True(s.LastTarget >= reanchored, $"target {s.LastTarget} before the re-anchored write at {reanchored}");
        Assert.Equal(2, s.Anchorings);
        var pcm = new short[Rate / 2];
        s.Render(pcm);
        Assert.Equal(0, s.Pending);
        // silent after the writes (the key on sounds for one chip sample before the mute, OplStream)
        int start = (int)(reanchored - (s.Rendered - pcm.Length)) + 50;
        Assert.True(pcm.AsSpan(Math.Max(0, start)).ToArray().Max(v => Math.Abs((int)v)) < 100, "the mute was applied before the key on");
    }

    [Fact]
    public void Slow_device_keeps_every_write_on_its_own_sample_position()
    {
        // R9K-2: the device plays 5 % slower than the host clock (about 73 timer ticks per second, one write per tick);
        // a forward correction must not pile writes up on one sample position while the render position catches up
        const int latency = 2205;
        var s = new OplScheduler(Rate, latency);
        int perTick = (int)(Rate * 16384.0 / 1_193_182 * 0.95);
        var block = new short[perTick];
        long previous = -1, maxLag = 0;
        for (int tick = 1; tick <= 120 * 73; tick++)
        {
            s.Enqueue(new OplWrite(tick, 0x20, 0x01));
            Assert.True(s.LastTarget > previous, $"tick {tick}: target {s.LastTarget} not after {previous}");
            previous = s.LastTarget;
            maxLag = Math.Max(maxLag, s.LastTarget - s.Rendered);
            s.Render(block);
        }
        Assert.Equal(1, s.Anchorings);
        Assert.True(s.Corrections > 0);
        Assert.InRange(maxLag, 1, 4L * latency + Rate / 10 + Rate / 10); // stays near the re-anchoring limit
    }

    [Fact]
    public void Write_after_a_pause_of_a_second_or_more_jumps_ahead_cleanly()
    {
        var s = new OplScheduler(Rate, latencySamples: 2205);
        s.Enqueue(new OplWrite(0, 0x20, 0x01));
        s.Render(new short[Rate / 4]);
        s.Enqueue(new OplWrite(300, 0x20, 0x01));     // about 4 s of host time later, device only played 0.25 s
        Assert.Equal(2, s.Anchorings);
        Assert.Equal(Rate / 4 + 2205, s.LastTarget);
        Assert.Equal(0, s.Corrections);
    }

    [Fact]
    public void Sound_log_counts_dry_device_runs_and_reports_every_period()
    {
        var output = new FakeOutput();
        using var audio = new HostAudio(output);
        var text = new StringWriter();
        var log = new SoundLog(text, TimeSpan.FromSeconds(1));
        audio.Update(0, Frame60);
        output.Taken = output.Total; // the device played everything: dry at the next update
        audio.Update(1, Frame60);
        Assert.Equal(1, audio.Starved);
        Assert.Equal(HostAudio.BoostStep, audio.Boost);
        log.Update(TimeSpan.FromMilliseconds(400), audio);
        log.Update(TimeSpan.FromMilliseconds(100), audio);
        Assert.Equal("", text.ToString());
        Assert.Equal(TimeSpan.FromMilliseconds(400), log.Longest);
        log.Update(TimeSpan.FromMilliseconds(500), audio);
        Assert.StartsWith("Ton-Log 1 s: Leerlauf 1, Neuverankerungen 0, Korrekturen 0, Sprünge 0, wartend 0, "
                          + $"Füllziel {audio.FillTarget} (kleinster Füllstand 0), Vorlauf {audio.Lead}, Abweichung ",
            text.ToString());
        Assert.Contains("längstes Update 500.0 ms", text.ToString());
        Assert.Equal(TimeSpan.Zero, log.Longest);
        Assert.Equal(-1, audio.LowestQueued);
    }

    /// <summary>
    /// Key off and on of one tick through the scheduler: the note is struck again (the writes reach the chip one after the
    /// other, as from the original's driver; #285–#287).
    /// </summary>
    [Fact]
    public void Key_off_and_on_in_one_tick_retrigger_the_note()
    {
        var s = new OplScheduler(Rate, latencySamples: 0);
        foreach (var (reg, value) in new (byte, byte)[]
                 {
                     (0x20, 0x01), (0x40, 0x3f), (0x60, 0xfa), (0x80, 0xf5), (0x23, 0x01), (0x43, 0x00), (0x63, 0xfa),
                     (0x83, 0xf5), (0xc0, 0x00), (0xa0, 0x44), (0xb0, 0x32),
                 })
            s.Enqueue(new OplWrite(0, reg, value));
        var buffer = new short[Rate];
        s.Render(buffer);
        Assert.True(buffer.AsSpan(Rate - 4410).ToArray().Max(v => Math.Abs((int)v)) < 50, "the note has died away");
        long tick = OplClock.TimerTick.Hz is var hz ? (long)Math.Ceiling(hz) : 0; // the tick after one second
        s.Enqueue(new OplWrite(tick, 0xb0, 0x12));
        s.Enqueue(new OplWrite(tick, 0xb0, 0x32));
        var after = new short[Rate / 4];
        s.Render(after);
        Assert.True(after.Max(v => Math.Abs((int)v)) > 1000, "the key-on edge was lost");
    }
}
