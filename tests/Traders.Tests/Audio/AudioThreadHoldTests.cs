using System.Collections.Concurrent;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Xunit.Abstractions;

namespace Traders.Tests.Audio;

/// <summary>
/// The audio thread while the bug report holds the game (<see cref="SoundHold"/>, #486), on a simulated clock and a device that keeps what is
/// heard: silent at once, no click, then on at the same sample; no tick of the sound lost, doubled or moved.
/// </summary>
public class AudioThreadHoldTests(ITestOutputHelper output)
{
    private const int Rate = 44_100, Chunk = 256;

    /// <summary>
    /// Takes a chunk every period and keeps the samples, silence where there are none. With <paramref name="burst"/> it takes whole chunks at once
    /// every so many samples, as SDL2 does over WASAPI (<see cref="SimulatedSdlDevice"/>).
    /// </summary>
    private sealed class HearingDevice(bool canReplace = true, int burst = 0) : IPcmOutput
    {
        // with their number in the thread's stream; −1: silence the thread put in between
        private readonly Queue<(short Sample, long Place)> _queue = new();
        private long _next, _periods;
        private bool _sounds;
        public List<short> Heard { get; } = [];

        /// <summary>The samples of the stream taken from the queue, without the silence between.</summary>
        public List<short> Taken { get; } = [];

        /// <summary>Time each of them is taken at, by its place within the chunk.</summary>
        public List<double> TakenAt { get; } = [];
        public int SampleRate => Rate;
        public int DeviceSamples => Chunk;
        public int QueuedSamples => _queue.Count;

        public void Submit(ReadOnlySpan<short> samples)
        {
            bool silence = samples.IndexOfAnyExcept((short)0) < 0;
            _sounds |= !silence;
            foreach (short s in samples) _queue.Enqueue((s, silence && _sounds ? -1 : _next++));
        }

        void IPcmOutput.Replace(Func<int, short[]> replacement)
        {
            if (!canReplace) return;
            var before = _queue.ToArray();
            var samples = replacement(before.Length);
            _queue.Clear();
            for (int i = 0; i < samples.Length; i++) _queue.Enqueue((samples[i], before[i].Place));
            // the rest comes again
            foreach (var (_, place) in before.Skip(samples.Length).Where(b => b.Place >= 0).Take(1)) _next = place;
        }

        public void Advance(double seconds)
        {
            int period = burst > 0 ? burst : Chunk;
            for (; (_periods + 1) * (double)period / Rate <= seconds; _periods++)
                while (Heard.Count < (_periods + 1) * period)
                    for (int i = 0; i < Chunk; i++)
                    {
                        bool any = _queue.TryDequeue(out var s);
                        if (any && s.Place >= 0)
                        {
                            Assert.Equal(Taken.Count, s.Place); // every one once and in order
                            Taken.Add(s.Sample);
                            TakenAt.Add((_periods + 1) * (double)period / Rate + i / (double)Rate);
                        }
                        Heard.Add(any ? s.Sample : (short)0);
                    }
        }

        public void Dispose() { }
    }

    /// <summary>A steady tone from tick 20 on; keeps the ticks with their places.</summary>
    private sealed class Tone(Func<long> place) : ISoundPlayer
    {
        public event Action<OplWrite>? Written;
        public List<(long Tick, long Place)> Ticks { get; } = [];
        public List<SoundInstruction> Instructions { get; } = [];
        public void Execute(SoundInstruction instruction) => Instructions.Add(instruction);

        public void Tick(long tick, bool chained)
        {
            Ticks.Add((tick, place()));
            if (tick != 20) return;
            foreach (var (register, value) in new (byte, byte)[]
                     { (0x20, 0x21), (0x40, 0x3F), (0x60, 0xF0), (0x80, 0x00), (0x23, 0x21), (0x43, 0x00), (0x63, 0xF0), (0x83, 0x00), (0xA0, 0x98), (0xB0, 0x31) })
                Written?.Invoke(new OplWrite(tick, register, value));
        }
    }

    private sealed record Run(HearingDevice Device, Tone Player, AudioThread Thread);

    /// <summary>
    /// The host's updates of 1/64 s for <paramref name="seconds"/> of the game, an instruction after each, held at the given game times for
    /// the given times; the thread wakes every 5–7 ms and <paramref name="late"/> s after a hold begins or ends. With <paramref name="again"/> a
    /// second hold of 0.3 s follows each so many seconds behind its end.
    /// </summary>
    private static Run Play(double seconds, (double At, double For)[] holds, double late = 0, bool canReplace = true, int burst = 0, double again = 0)
    {
        var time = new AudioThreadProbe.ManualTime();
        var device = new HearingDevice(canReplace, burst);
        var queue = new ConcurrentQueue<SoundInstruction>();
        AudioThread? thread = null;
        var player = new Tone(() => thread!.Rendered);
        thread = new AudioThread(player, queue, device, time);
        var random = new Random(486);
        double wake = 0, held = 0;
        void Until(double at)
        {
            for (; wake <= at; wake += 0.005 + 0.002 * random.NextDouble()) Wake(wake);
            time.Seconds = at;
        }
        void Wake(double at)
        {
            time.Seconds = at;
            device.Advance(at);
            thread!.Wake();
            Assert.Null(thread.State.Error);
        }
        int next = 0;
        for (int update = 0; update / 64.0 < seconds; update++)
        {
            double game = update / 64.0;
            Until(game + held);
            long clocks = (long)(game * HostClock.PitHz);
            queue.Enqueue(SoundInstruction.Mark(new HostTime(clocks, time.GetTimestamp())));
            queue.Enqueue(new SoundInstruction(clocks / HostClock.TimerDivisor, default, null));
            if (next == holds.Length || game < holds[next].At) continue;
            Hold(game, holds[next++].For);
            if (again == 0) continue;
            Until(game + held + again);
            Hold(game + again, 0.3);
        }
        void Hold(double game, double length)
        {
            queue.Enqueue(new SoundInstruction(0, default, null, null, new SoundHold(true, time.GetTimestamp())));
            wake = Math.Min(wake, time.Seconds + late);
            held += length;
            Until(game + held);
            queue.Enqueue(new SoundInstruction(0, default, null, null, new SoundHold(false, time.GetTimestamp())));
            wake = Math.Min(wake, time.Seconds + late);
            Until(time.Seconds + Math.Min(late, 0.01));
        }
        return new Run(device, player, thread);
    }

    /// <summary>
    /// Counter-checks (local), all red: no fade out; no fade in; the samples taken back dropped; the thread's time not stopped; the queue left to
    /// the device.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0.0005)]
    [InlineData(0.004)]
    public void A_hold_is_silence_and_nothing_else(double late)
    {
        (double At, double For)[] holds = [(1, 2.5), (1.5, 0.02), (2, 0.25), (3, 61.7)];
        var plain = Play(4, []);
        var run = Play(4, holds, late);

        // ticks: one after the other, evenly, and as many as without the holds
        SameTicks(plain, run);
        double tick = Rate * (double)HostClock.TimerDivisor / HostClock.PitHz;
        foreach (var r in new[] { plain, run })
            Assert.All(r.Player.Ticks.Zip(r.Player.Ticks.Skip(1)), p => Assert.InRange(p.Second.Place - p.First.Place, tick * 0.985 - 1, tick * 1.015 + 1));
        Assert.Equal((0, 0, 0), ((int)run.Thread.State.Late, run.Thread.State.Shifts, run.Thread.State.Starved));
        int played = Math.Min(plain.Player.Instructions.Count, run.Player.Instructions.Count);
        Assert.InRange(played, 250, 256);
        Assert.Equal(plain.Player.Instructions.Take(played), run.Player.Instructions.Take(played));

        NoClick(plain, run);

        // silence begins within the fade, a chunk of the device and the thread's delay, and lasts as long as the hold
        double before = 0;
        foreach (var (at, length) in holds)
        {
            int start = (int)((at + before) * Rate), quiet = start + (int)((AudioThread.FadeSeconds + late) * Rate) + 2 * Chunk;
            int end = (int)((at + before + length) * Rate) - Chunk; // a chunk is taken at its end
            Assert.All(run.Device.Heard.Take(end).Skip(quiet), s => Assert.Equal(0, s));
            if (length > 0.05) Assert.True(run.Device.Heard.Skip(end + 2000).Take(400).Any(s => Math.Abs((int)s) > 500), $"no sound after the hold at {at} s");
            before += length;
        }

        SameSound(plain, run, holds.Length);
    }

    /// <summary>What is heard: the steady tone has a largest step from sample to sample; the holds bring no larger one.</summary>
    private static void NoClick(Run plain, Run run)
    {
        static int Step(IEnumerable<short> s) => s.Zip(s.Skip(1)).Max(p => Math.Abs(p.First - p.Second));
        int from = (int)(0.5 * Rate);
        int step = Step(plain.Device.Heard.Skip(from));
        Assert.InRange(step, 100, 5000);
        Assert.InRange(Step(run.Device.Heard.Skip(from)), 0, step + step / 10);
    }

    /// <summary>Without the silence the same samples as without holds, but for the fades: the tone goes on at the same sample.</summary>
    private static void SameSound(Run plain, Run run, int holds)
    {
        List<short> sound = run.Device.Taken, whole = plain.Device.Taken;
        int fades = 0, both = Math.Min(sound.Count, whole.Count);
        Assert.InRange(both, (int)(3.9 * Rate), 4 * Rate);
        for (int i = 0; i < both; i++)
            if (sound[i] != whole[i]) fades++;
        Assert.InRange(fades, 1, holds * 2 * ((int)(AudioThread.FadeSeconds * Rate) + 1));
    }

    /// <summary>
    /// Held again before the device has played what it was given at the end of the hold before – the rest of the fade, the silence, the fade-in:
    /// again no click, no sample lost or doubled. The holds are as short as 1 ms, so that the fade-out is still queued.
    /// Counter-checks (local), all red: the silence or the fade not remembered as given; the samples still queued taken as played; the
    /// second fade-out from the full level.
    /// </summary>
    [Theory]
    [InlineData(0.001)]
    [InlineData(0.004)]
    [InlineData(0.006)]
    [InlineData(0.008)]
    [InlineData(0.010)]
    [InlineData(0.013)]
    public void A_second_hold_right_behind_the_first_makes_no_click(double again)
    {
        foreach (int burst in new[] { 0, 441 })
        {
            (double At, double For)[] holds = [.. Enumerable.Range(0, 20).Select(i => (0.8 + i * 0.15, i % 2 == 0 ? 0.001 : 0.2 + i * 0.0013))];
            Run plain = Play(4, [], burst: burst), run = Play(4, holds, burst: burst, again: again);
            SameTicks(plain, run);
            NoClick(plain, run);
            SameSound(plain, run, 2 * holds.Length);
        }
    }

    /// <summary>Time from each tick of the game to the moment the device takes it, in ms, without the time held; ticks behind the last one taken are left out.</summary>
    private static double[] Delays(Run run, (double At, double For)[] holds)
    {
        const double tick = (double)HostClock.TimerDivisor / HostClock.PitHz;
        var delays = new List<double>();
        double held = 0;
        int next = 0;
        foreach (var (number, place) in run.Player.Ticks)
        {
            if (place >= run.Device.TakenAt.Count) break;
            double at = run.Device.TakenAt[(int)place];
            while (next < holds.Length && at >= holds[next].At + held + holds[next].For) held += holds[next++].For;
            delays.Add((at - held - number * tick) * 1000);
        }
        return [.. delays];
    }

    /// <summary>
    /// However often the game was held, the sound stays as far behind it as in the run without: over all within 2 ms, in every single second within
    /// 10 ms – a period of the device, which goes on in another phase –, on a device that takes even periods and on one with bursts; no instruction comes late, no tick is renumbered. Before the review
    /// (F4) the sound came up to 25 ms later. Counter-checks (local), all red: no silence for the samples faded out; the fade taken off the
    /// device's place instead (the proposal of the review: up to 146 ms earlier after 30 holds, late instructions); the device's new phase counted as a burst.
    /// </summary>
    [Theory]
    [InlineData(0, 45, 2)]
    [InlineData(0, 10, 12)]
    [InlineData(0, 3, 30)]
    [InlineData(0, 1, 60)]
    [InlineData(441, 45, 2)]
    [InlineData(441, 10, 12)]
    [InlineData(441, 3, 30)]
    [InlineData(441, 1, 60)]
    public void The_sound_stays_as_far_behind_the_game_as_before(int burst, double every, int count)
    {
        const double start = 45; // the bursts of the device's start no longer count (AudioThread.Hold)
        var random = new Random(486);
        (double At, double For)[] holds = [.. Enumerable.Range(0, count).Select(i => (start + i * every, 0.5 + 1.5 * random.NextDouble()))];
        double end = holds[^1].At + 10;
        Run plain = Play(end, [], burst: burst), run = Play(end, holds, burst: burst);
        foreach (var r in new[] { plain, run }) Assert.Equal((0L, 0, 0), (r.Thread.State.Late, r.Thread.State.Shifts, r.Thread.State.Starved));
        var later = Delays(run, holds).Zip(Delays(plain, []), (a, b) => a - b).Skip((int)(start * HostClock.TimerHz)).ToArray();
        var seconds = later.Chunk((int)HostClock.TimerHz).Select(c => c.Average()).ToArray();
        output.WriteLine($"PROBE burst {burst}, every {every} s: mean {later.Average():F2}, seconds {seconds.Min():F2} to {seconds.Max():F2} ms, {later.Length} ticks");
        Assert.InRange(later.Average(), -2, 2);
        Assert.All(seconds, s => Assert.InRange(s, -10, 10));
    }

    /// <summary>A device that cannot give its queue back plays it out; the ticks go on right all the same.</summary>
    [Fact]
    public void A_device_that_keeps_its_queue_plays_it_out()
    {
        var plain = Play(3, []);
        var run = Play(3, [(1, 2)], canReplace: false);
        Assert.Null(run.Thread.State.Error);
        SameTicks(plain, run);
    }

    /// <summary>Every tick once and in order; the runs end within a few ticks of each other, as the last wake-up falls.</summary>
    private static void SameTicks(Run plain, Run run)
    {
        foreach (var r in new[] { plain, run })
            Assert.Equal(Enumerable.Range(1, r.Player.Ticks.Count).Select(i => (long)i), r.Player.Ticks.Select(t => t.Tick));
        Assert.InRange(run.Player.Ticks.Count, plain.Player.Ticks.Count - 4, plain.Player.Ticks.Count + 4);
    }

    /// <summary>
    /// The thread takes note of a hold a moment late and goes on at once: its own time, at which the hold began, is then behind the time it had looked at
    /// last. It stands still for that moment and does not run backwards (review F5). Counter-check (local), red: the time taken as it is.
    /// </summary>
    [Fact]
    public void The_time_of_the_thread_does_not_run_backwards()
    {
        var time = new AudioThreadProbe.ManualTime();
        var queue = new ConcurrentQueue<SoundInstruction>();
        using var thread = new AudioThread(new Tone(() => 0), queue, new HearingDevice(), time);
        void Hold(bool begin) => queue.Enqueue(new SoundInstruction(0, default, null, null, new SoundHold(begin, time.GetTimestamp())));
        void Wake(double at)
        {
            time.Seconds = at;
            thread.Wake();
            Assert.Null(thread.State.Error);
        }
        Wake(0);
        time.Seconds = 0.001;
        Hold(true);
        Wake(0.005);
        time.Seconds = 2;
        Hold(false);
        Wake(2);
        // waits: 0, 5 ms, none
        Assert.Equal(3, thread.State.Wakes);
        Assert.Equal(0.005 / 3, thread.State.MeanWait, 1e-6);
        Wake(2.010); // 11 ms after the hold's begin, 6 after the last look
        Assert.Equal(0.011 / 4, thread.State.MeanWait, 1e-6);
    }

    /// <summary>A hold before the first sound, a second hold right behind the first and an end while held do no harm.</summary>
    [Fact]
    public void Holds_at_odd_moments()
    {
        var run = Play(1, [(0, 1), (0.015, 0.001), (0.03, 0.001), (0.046, 3)]);
        Assert.Equal(Enumerable.Range(1, run.Player.Ticks.Count).Select(i => (long)i), run.Player.Ticks.Select(t => t.Tick));
        var time = new AudioThreadProbe.ManualTime();
        var queue = new ConcurrentQueue<SoundInstruction>();
        var thread = new AudioThread(new Tone(() => 0), queue, new HearingDevice(), time);
        thread.Start();
        thread.Hurry();
        queue.Enqueue(new SoundInstruction(0, default, null, null, new SoundHold(true, 0)));
        thread.Hurry();
        Thread.Sleep(30);
        thread.Dispose();
        thread.Hurry();
        Assert.Null(thread.State.Error);
    }
}
