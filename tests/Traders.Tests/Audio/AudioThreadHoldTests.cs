using System.Collections.Concurrent;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;

namespace Traders.Tests.Audio;

/// <summary>
/// The audio thread while the bug report holds the game (<see cref="SoundHold"/>, #486), on a simulated clock and a device that keeps what is
/// heard: silent at once, no click, then on at the same sample; no tick of the sound lost, doubled or moved.
/// </summary>
public class AudioThreadHoldTests
{
    private const int Rate = 44_100, Chunk = 256;

    /// <summary>Takes a chunk every period and keeps the samples, silence where there are none.</summary>
    private sealed class HearingDevice(bool canReplace = true) : IPcmOutput
    {
        private readonly Queue<short> _queue = new();
        public List<short> Heard { get; } = [];

        /// <summary>The samples taken from the queue, without the silence between.</summary>
        public List<short> Taken { get; } = [];
        public int SampleRate => Rate;
        public int DeviceSamples => Chunk;
        public int QueuedSamples => _queue.Count;

        public void Submit(ReadOnlySpan<short> samples)
        {
            foreach (short s in samples) _queue.Enqueue(s);
        }

        void IPcmOutput.Replace(Func<int, short[]> replacement)
        {
            if (!canReplace) return;
            var samples = replacement(_queue.Count);
            _queue.Clear();
            Submit(samples);
        }

        public void Advance(double seconds)
        {
            while ((Heard.Count + Chunk) / (double)Rate <= seconds)
                for (int i = 0; i < Chunk; i++)
                {
                    bool any = _queue.TryDequeue(out short s);
                    if (any) Taken.Add(s);
                    Heard.Add(any ? s : (short)0);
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
    /// the given times; the thread wakes every 5–7 ms and <paramref name="late"/> s after a hold begins or ends.
    /// </summary>
    private static Run Play(double seconds, (double At, double For)[] holds, double late = 0, bool canReplace = true)
    {
        var time = new AudioThreadProbe.ManualTime();
        var device = new HearingDevice(canReplace);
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
            queue.Enqueue(new SoundInstruction(0, default, null, null, new SoundHold(true, time.GetTimestamp())));
            wake = Math.Min(wake, time.Seconds + late);
            held += holds[next].For;
            Until(game + held);
            queue.Enqueue(new SoundInstruction(0, default, null, null, new SoundHold(false, time.GetTimestamp())));
            wake = Math.Min(wake, time.Seconds + late);
            Until(time.Seconds + Math.Min(late, 0.01));
            next++;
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

        // what is heard: the steady tone has a largest step from sample to sample; the holds bring no larger one
        static int Step(IEnumerable<short> s) => s.Zip(s.Skip(1)).Max(p => Math.Abs(p.First - p.Second));
        int from = (int)(0.5 * Rate);
        int step = Step(plain.Device.Heard.Skip(from));
        Assert.InRange(step, 100, 5000);
        Assert.InRange(Step(run.Device.Heard.Skip(from)), 0, step + step / 10);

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

        // without the silence the same samples as without holds, but for the fades: the tone goes on at the same sample
        List<short> sound = run.Device.Taken, whole = plain.Device.Taken;
        int fades = 0, both = Math.Min(sound.Count, whole.Count);
        Assert.InRange(both, (int)(3.9 * Rate), 4 * Rate);
        for (int i = 0; i < both; i++)
            if (sound[i] != whole[i]) fades++;
        Assert.InRange(fades, 1, holds.Length * 2 * ((int)(AudioThread.FadeSeconds * Rate) + 1));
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
