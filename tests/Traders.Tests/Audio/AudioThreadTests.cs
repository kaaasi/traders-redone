using System.Collections.Concurrent;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core.Sound;

namespace Traders.Tests.Audio;

/// <summary>
/// The audio thread (<see cref="AudioThread"/>, #475) without original files, on a simulated clock and device: a player with a "music"
/// of one note every 8 ticks and an "effect" of three notes (0, 3 and 6 ticks after its start), started every 40 ticks by a window whose
/// updates work long now and then. Devices: even and in WASAPI bursts; the thread waits 5 ms and wakes up to 15 ms late
/// (assumption for Windows, docs/analyse/AUDIOTHREAD.md §2).
/// </summary>
public class AudioThreadTests
{
    private const int EffectEvery = 40, Rate = AudioThreadProbe.Rate;

    /// <summary>Upper end of the DOSBox chain, event to sound (docs/analyse/TON.md §8), in ms.</summary>
    private const double DosboxChain = 84;

    private static readonly double Tick = Rate / HostClock.TimerHz;

    /// <summary>Notes the places of its music and effects in the stream; an effect is known by the number in BX.</summary>
    private sealed class FakePlayer : ISoundPlayer
    {
        private readonly List<ushort> _started = [];
        private readonly List<(ushort Number, long Start)> _playing = [];

        public AudioThread? Thread { get; set; }
        public List<(long Tick, long Sample)> Music { get; } = [];
        public List<(ushort Number, long Tick, long Sample)> Effects { get; } = [];
        public List<SoundInstruction> Executed { get; } = [];
        public List<(long Tick, bool Chained)> Ticks { get; } = [];
        public Action<SoundInstruction>? Executing { get; set; }

        public event Action<OplWrite>? Written;

        public void Execute(SoundInstruction instruction)
        {
            Executing?.Invoke(instruction);
            Executed.Add(instruction);
            _started.Add(instruction.Command.Bx);
        }

        void ISoundPlayer.Tick(long tick, bool chained)
        {
            Ticks.Add((tick, chained));
            foreach (ushort number in _started) _playing.Add((number, tick));
            _started.Clear();
            _playing.RemoveAll(p => tick - p.Start > 6);
            if (tick % 8 == 0)
            {
                Music.Add((tick, Thread!.Rendered));
                Written?.Invoke(new OplWrite(tick, 0xB0, (byte)(tick % 16 == 0 ? 0x20 : 0)));
            }
            foreach (var (number, start) in _playing)
                if (tick - start is 0 or 3 or 6) Effects.Add((number, tick, Thread!.Rendered));
        }
    }

    private static SoundInstruction Effect(long tick, int number) =>
        new(tick, new SoundCommand(SoundCommandKind.Effect, Bx: (ushort)number), null);

    /// <summary>A window on the simulated clock with the thread and its device.</summary>
    private sealed class Setup
    {
        private readonly double _speed;
        private double _last;

        /// <param name="speed">The device's clock against the computer's (1.01: it plays 1 % faster).</param>
        public Setup(bool bursts, int seed = 0, double wait = 0.005, double jitter = 0.015, double speed = 1)
        {
            _speed = speed;
            Device = AudioThreadProbe.Device(bursts, 465 + seed);
            Thread = new AudioThread(Player, Queue, Device, Time);
            Player.Thread = Thread;
            Simulation = new(Thread, s => Device.Advance(s * speed), Time, wait, jitter, seed);
        }

        public AudioThreadProbe.ManualTime Time { get; } = new();
        public SimulatedSdlDevice Device { get; }
        public FakePlayer Player { get; } = new();
        public ConcurrentQueue<SoundInstruction> Queue { get; } = new();
        public AudioThread Thread { get; }
        public HostClock Clock { get; } = new();
        public AudioThreadProbe.Simulation Simulation { get; }
        public bool GiveEffects { get; set; } = true;

        /// <summary>When the game's clock reached the tick of each effect given.</summary>
        public Dictionary<int, double> Given { get; } = [];

        private int _number;
        private long _tick;

        /// <summary>One update as HostLoop does it: the mark at the start, the effects of its ticks after the work.</summary>
        public void Update(double start, double work)
        {
            Simulation.Until(start);
            var step = TimeSpan.FromSeconds(Math.Min(start - _last, 0.25));
            _last = start;
            Clock.Advance(step);
            Queue.Enqueue(SoundInstruction.Mark(new(Clock.Clocks, Time.GetTimestamp())));
            Simulation.Until(start + work);
            for (; _tick < Clock.Ticks; _tick++)
                if (GiveEffects && (_tick + 1) % EffectEvery == 0)
                {
                    Given[++_number] = start - (Clock.Clocks - (_tick + 1.0) * HostClock.TimerDivisor) / HostClock.PitHz;
                    Queue.Enqueue(Effect(_tick + 1, _number));
                }
        }

        public void Updates(IEnumerable<(double Start, double Work)> updates, double from = 0)
        {
            foreach (var (start, work) in updates) Update(from + start, work);
        }

        /// <summary>
        /// Time from the tick in which an effect starts (the one after its instruction) to its first note in ms, by number; without those
        /// not heard yet.
        /// </summary>
        public List<(int Number, double Ms)> Delays()
        {
            Device.Advance((Time.Seconds + 0.2) * _speed);
            return [.. Player.Effects.GroupBy(e => e.Number).Select(g => (Number: (int)g.Key,
                Ms: (Device.HeardAt(g.First().Sample) / _speed - Given[g.Key] - 1 / HostClock.TimerHz) * 1000)).Where(d => !double.IsNaN(d.Ms))];
        }
    }

    private static void MusicIsEven(Setup s, long fromTick = 73)
    {
        // the lead settles within the first second (ToneClock: up to 1 % nearer or farther; places are whole samples)
        foreach (var (a, b) in s.Player.Music.Zip(s.Player.Music.Skip(1)).Where(m => m.First.Tick > fromTick))
            Assert.InRange((b.Sample - a.Sample) / Tick - 8, -0.08 - 1 / Tick, 0.08 + 1 / Tick);
    }

    public static TheoryData<bool, int, int, int> Work()
    {
        var data = new TheoryData<bool, int, int, int>();
        foreach (bool bursts in new[] { false, true })
            foreach (int hz in new[] { 60, 120 })
                foreach (int ms in new[] { 20, 30, 34, 36, 40, 45, 66, 100 })
                    foreach (int cluster in new[] { 1, 5 }) data.Add(bursts, hz, ms, cluster);
        return data;
    }

    /// <summary>
    /// Updates that work 20–100 ms, one or five in a row every 5 s (34–45 ms at 60 Hz: review #473 F1, where the queue ran dry as
    /// long as the game's thread filled it): the device never does, the music's notes keep their distance to a millisecond, no effect is lost
    /// and the notes within one keep their distance, however late its instruction came.
    /// </summary>
    [Theory]
    [MemberData(nameof(Work))]
    public void Work_in_the_update_leaves_no_gap_and_moves_no_note(bool bursts, int hz, int ms, int cluster)
    {
        for (int seed = 0; seed < 2; seed++)
        {
            var s = new Setup(bursts, seed);
            s.Updates(AudioThreadProbe.Updates(hz, ms / 1000.0, cluster, 5, 20, seed));
            Assert.Equal(0, s.Device.Underruns);
            Assert.Equal(0, s.Thread.State.Starved);
            // the work is no burst of the device (#465): two chunks and a WASAPI period at most
            Assert.InRange(s.Thread.State.Burst, 256, bursts ? 2 * 256 + 441 : 256);
            MusicIsEven(s);
            Assert.True(s.Given.Count > 30);
            Assert.InRange(s.Player.Executed.Count, s.Given.Count - 1, s.Given.Count);
            Assert.Equal(Enumerable.Range(1, s.Player.Executed.Count), s.Player.Executed.Select(e => (int)e.Command.Bx));
            foreach (var e in s.Player.Effects.GroupBy(e => e.Number).Where(g => g.Count() == 3))
                Assert.Equal([0, 3, 6], e.Select(n => n.Tick - e.First().Tick));
        }
    }

    /// <summary>Update lengths of a computer that is slow or stalls again and again, up to <paramref name="seconds"/>.</summary>
    private static IEnumerable<(double Start, double Work)> Pattern(string name, double seconds)
    {
        var random = new Random(458);
        const double usual = 1.0 / 60;
        double start = 0;
        for (int n = 0; start < seconds; n++)
        {
            double length = name switch
            {
                "60 ms every 1.5 s" => n % 90 == 45 ? 0.060 : usual,
                "150 ms every 4.5 s" => n % 270 == 135 ? 0.150 : usual,
                "30-45 ms" => 0.030 + random.NextDouble() * 0.015,
                "50-80 ms" => 0.050 + random.NextDouble() * 0.030,
                "100 ms" => 0.100,
                "300 ms" => 0.300,
                "20 and 70 ms" => n % 2 == 0 ? 0.020 : 0.070,
                "60 Hz and 70 ms by turns" => (int)(start / 10) % 2 == 0 ? usual : 0.070,
                "loading" => (start % 10) switch { < 0.01 => 0.250, > 0.2 and < 1.96 => 0.100, _ => usual },
                "pause of 10 s" => n == 600 ? 10 : usual,
                _ => throw new ArgumentException(name),
            };
            // the work fills a long update
            yield return (start, length > 0.025 ? length - 0.001 : 0.001);
            start += length;
        }
    }

    /// <summary>
    /// A slow computer, stalls that come back every few seconds and changes between the two (reviews 2026-12-20-ton-latenz and
    /// -ton-stockung, where the queue filled by the game's thread ran dry): no gap, even music, every effect once and in order.
    /// The delay stays within what the updates themselves cost: <paramref name="mostMs"/> is a tenth above the longest one measured (300 ms
    /// are more than the game takes over at once, so its clock falls behind the sound's all the time).
    /// </summary>
    [Theory]
    [InlineData("60 ms every 1.5 s", 105)]
    [InlineData("150 ms every 4.5 s", 185)]
    [InlineData("30-45 ms", 140)]
    [InlineData("50-80 ms", 190)]
    [InlineData("100 ms", 255)]
    [InlineData("300 ms", 620)]
    [InlineData("20 and 70 ms", 135)]
    [InlineData("60 Hz and 70 ms by turns", 200)]
    [InlineData("loading", 230)]
    [InlineData("pause of 10 s", 84)]
    public void A_slow_computer_leaves_no_gap(string pattern, double mostMs)
    {
        foreach (bool bursts in new[] { false, true })
        {
            var s = new Setup(bursts);
            s.Updates(Pattern(pattern, 40));
            Assert.Equal((0, 0), (s.Device.Underruns, s.Thread.State.Starved));
            MusicIsEven(s);
            Assert.InRange(s.Player.Executed.Count, s.Given.Count - 1, s.Given.Count);
            Assert.Equal(Enumerable.Range(1, s.Player.Executed.Count), s.Player.Executed.Select(e => (int)e.Command.Bx));
            var delays = s.Delays().Where(d => d.Number > 5).Select(d => d.Ms).Order().ToList();
            Assert.InRange(delays[^1], 0, mostMs);
        }
    }

    /// <summary>
    /// A first update of 0.25 s (window, JIT) and one of 0.2 s every 10 s: a second after each the effects are heard as in calm play again.
    /// Before #447 every stall stayed in the delay for good (docs/analyse/TON.md §8). Counter-check (local): a delay never made up → red.
    /// </summary>
    [Fact]
    public void Stalls_do_not_add_up_in_the_delay()
    {
        var s = new Setup(true);
        var stalls = new List<double>();
        double start = 0;
        for (int n = 0; start < 100; n++)
        {
            bool stall = n % 600 == 0;
            double length = !stall ? 1.0 / 60 : n == 0 ? 0.25 : 0.2;
            if (stall) stalls.Add(start + length);
            s.Update(start, stall ? length - 0.001 : 0.001);
            start += length;
        }
        Assert.Equal(0, s.Device.Underruns);
        Assert.InRange(s.Thread.State.Late, 2, stalls.Count);
        var delays = s.Delays();
        Assert.True(delays.Max(d => d.Ms) > 100, "no effect fell into a stall");
        var settled = delays.Where(d => !stalls.Any(t => s.Given[d.Number] - t is > -0.3 and < 1)).Select(d => d.Ms).ToList();
        Assert.True(settled.Count > 100);
        Assert.InRange(settled.Max(), 0, DosboxChain);
    }

    /// <summary>
    /// An instruction whose tick lies ahead of the game's clock waits for it: the computing time runs the work of a retrace at once, its
    /// ticks up to 50 ms ahead (#429).
    /// </summary>
    [Fact]
    public void An_instruction_ahead_of_the_clock_waits_for_its_tick()
    {
        var s = new Setup(true) { GiveEffects = false };
        for (int n = 0; n < 600; n++)
        {
            s.Update(n / 60.0, 0.001);
            if (n % 30 == 0) s.Queue.Enqueue(Effect(s.Clock.Ticks + n / 30 % 5, n));
        }
        Assert.Equal((0, 0), (s.Thread.State.Late, s.Thread.State.Shift));
        // executed with the tick it was given
        Assert.InRange(s.Player.Executed.Count, 19, 20);
        Assert.All(s.Player.Executed, e => Assert.Equal((long)(e.Command.Bx / 60.0 * HostClock.TimerHz + 1e-6) + e.Command.Bx / 30 % 5, e.Tick));
    }

    /// <summary>
    /// A burst counts at once and for half a minute (#471 F1: larger ones come now and then, the fill must not swing with them): an even
    /// device takes 20 ms of samples ahead once.
    /// </summary>
    [Fact]
    public void A_burst_is_held_for_half_a_minute()
    {
        var device = AudioThreadProbe.Device(false, 465);
        var time = new AudioThreadProbe.ManualTime();
        var player = new FakePlayer();
        var thread = new AudioThread(player, new ConcurrentQueue<SoundInstruction>(), device, time);
        player.Thread = thread;
        double ahead = 0;
        void Until(double seconds)
        {
            for (; time.Seconds < seconds; time.Seconds += 0.005)
            {
                device.Advance(time.Seconds + ahead);
                thread.Wake();
            }
        }
        Until(45);
        var calm = thread.State;
        Assert.Equal(256, calm.Burst);
        ahead = 0.020;
        Until(45.1);
        var burst = thread.State;
        Assert.InRange(burst.Burst, 2 * 256, 0.020 * Rate + 256);
        Assert.True(burst.Fill > calm.Fill, $"fill {burst.Fill}, before the burst {calm.Fill}");
        while (time.Seconds < 74.9)
        {
            Until(time.Seconds + 1);
            Assert.Equal((burst.Burst, burst.Fill), (thread.State.Burst, thread.State.Fill));
        }
        Until(86);
        Assert.Equal((calm.Burst, calm.Fill), (thread.State.Burst, thread.State.Fill));
    }

    /// <summary>
    /// A device whose clock is far off (SDL's dummy driver plays 16 % too fast): nothing piles up on one place and nothing runs dry; the ticks
    /// stay even and only <see cref="ToneClock.Shift"/> follows, so the delay does not grow (R9K-2).
    /// </summary>
    [Theory]
    [InlineData(0.95)]
    [InlineData(1.01)]
    [InlineData(1.05)]
    [InlineData(1.16)]
    public void A_device_far_off_the_clock_neither_piles_up_nor_runs_dry(double speed)
    {
        var s = new Setup(false, speed: speed);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 60, 0));
        Assert.Equal(0, s.Device.Underruns);
        MusicIsEven(s);
        var delays = s.Delays().Where(d => d.Number > 5).Select(d => d.Ms).ToList();
        Assert.InRange(delays.Max() - delays.Min(), 0, 50);
    }

    /// <summary>
    /// The port with the key sequence of the Windows final check (<see cref="SoundLatencyProbe"/>, 200 s, with computing time, updates of
    /// 1/60 s ± 0.5 ms) on the bursting device: no gap, and every key-on is heard no later than the DOSBox chain after its tick.
    /// </summary>
    [GameDataFact]
    public void Windows_final_check_on_the_bursting_device()
    {
        var log = new StringWriter();
        var random = new Random(2);
        var r = SoundLatencyProbe.Run(true, 200, _ => 1.0 / 60 + (random.NextDouble() - 0.5) * 0.001, AudioThreadProbe.Device(true, 465), soundLog: log);
        Assert.Equal((null, 0, 0, 0), (r.Sound.Error, r.Underruns, r.Sound.Starved, r.Sound.Shift));
        Assert.DoesNotContain("Leerlauf ×", log.ToString());
        var delays = r.KeyOns.Where(k => k.Wall > 5).Select(k => (k.Heard - k.ModelSeconds) * 1000).Where(d => !double.IsNaN(d)).ToList();
        Assert.True(delays.Count > 50);
        Assert.InRange(delays.Max(), 0, DosboxChain);
    }

    /// <summary>
    /// Usual updates: no instruction is late – its effect starts in the first tick after it, as in the game's thread – and all are
    /// heard the same time after their tick, no later than the DOSBox chain. The clock of the sound keeps the game's tick numbers.
    /// </summary>
    [Theory]
    [InlineData(false, 60)]
    [InlineData(false, 120)]
    [InlineData(true, 60)]
    [InlineData(true, 120)]
    public void Usual_updates_hand_over_in_time(bool bursts, int hz)
    {
        var s = new Setup(bursts);
        s.Updates(AudioThreadProbe.Updates(hz, 0, 0, 5, 40, 0));
        var state = s.Thread.State;
        Assert.Equal((0, 0, 0), (state.Late, state.Shift, state.Shifts));
        Assert.All(s.Player.Effects.GroupBy(e => e.Number), g => Assert.Equal(g.Key * EffectEvery + 1, g.First().Tick));
        // the sound ticks as the game's handler: every fourth is passed on
        Assert.Equal(1, s.Player.Ticks[0].Tick);
        Assert.All(s.Player.Ticks, t => Assert.Equal(t.Tick % 4 == 0, t.Chained));
        var delays = s.Delays().Where(d => d.Number > 5).Select(d => d.Ms).ToList();
        Assert.True(delays.Count > 50);
        Assert.InRange(delays.Max(), 0, DosboxChain);
        // one device period, and what the largest bursts found in the course of the run add to the lead
        Assert.InRange(delays.Max() - delays.Min(), 0, bursts ? 12 : 7);
    }

    /// <summary>
    /// The game's first 50 s (intro, menu with its music, start of a game): the thread with driver and effect machine, fed only with the
    /// instructions, makes the same OPL writes in the same ticks as the player in the game's thread, as long as none is late.
    /// Counter-check (local): an instruction sent with the tick before its own → red.
    /// </summary>
    [GameDataFact]
    public void Instructions_in_time_give_the_same_opl_writes()
    {
        var trace = AudioThreadProbe.Record(50);
        var writes = new List<OplWrite>();
        var r = AudioThreadProbe.Thread(trace, AudioThreadProbe.Device(true, 465), AudioThreadProbe.Updates(60, 0, 0, 5, 50, 0), 0.005, 0.015, 0, writes);
        Assert.Equal(0, r.Late);
        long until = writes[^1].Tick - 1;
        Assert.True(until > 49 * HostClock.TimerHz);
        var game = trace.Writes.Select(w => w.Opl).Where(w => w.Tick <= until).ToList();
        Assert.True(game.Count > 5000, $"{game.Count} writes");
        Assert.Equal(game, writes.Where(w => w.Tick <= until));
    }

    /// <summary>
    /// Late instructions: the first runs before the next tick made, the ones behind it keep their distance to it, also one that came in
    /// time; a pause of half a second makes the delay up. After more than ten seconds of play, as almost always.
    /// </summary>
    [Fact]
    public void Instructions_behind_a_late_one_keep_their_distance()
    {
        var s = new Setup(false);
        s.GiveEffects = false;
        // longer than Patience: until then no delay would be made up, even if the late one were not remembered (review #476 F1)
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 12, 0));
        Assert.True(s.Player.Ticks[^1].Tick > AudioThread.Patience);
        long next = s.Player.Ticks[^1].Tick + 1;
        long[] after = [next - 9, next - 6, next - 2, next + 6, next + 45, next + 47];
        for (int i = 0; i < after.Length; i++) s.Queue.Enqueue(Effect(after[i], 1000 + i));
        var started = new List<long>();
        s.Player.Executing = _ => started.Add(s.Player.Ticks[^1].Tick + 1);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 1, 0).Where(u => u.Start > 0), from: s.Time.Seconds);
        Assert.Equal(Enumerable.Range(1000, 6), s.Player.Executed.Select(e => (int)e.Command.Bx));
        Assert.Equal([8, 8, 8, 8, 0, 0], started.Select((before, i) => before - after[i] - 1));
        Assert.Equal((1, 8), (s.Thread.State.Late, s.Thread.State.MostLate));
    }

    [Theory]
    [InlineData(0, 5, 0, 0)]
    [InlineData(6, 5, 0, 6)]
    [InlineData(6, 35, 0, 6)]
    [InlineData(6, 36, 0, 0)]
    [InlineData(40, 36, 0, 22)] // a pause gives half of itself at most
    [InlineData(6, 5, 728, 6)]
    [InlineData(6, 5, 729, 4)]
    [InlineData(6, 0, 729, 6)]
    [InlineData(1, 1, 729, 0)]
    public void A_delay_is_made_up_in_a_pause_or_after_ten_seconds(long delay, long distance, long sinceLate, long expected) =>
        Assert.Equal(expected, AudioThread.Delay(delay, distance, sinceLate));

    /// <summary>
    /// The game stands for 3 s (window moved): it takes over 0.25 s and loses the rest. The music goes on evenly through it, and the
    /// effects after it are heard as long after their tick as before, although the game's ticks are now 200 behind the sound's.
    /// </summary>
    [Fact]
    public void Time_the_game_loses_moves_neither_the_music_nor_later_effects()
    {
        var s = new Setup(true);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 10, 0));
        int before = s.Given.Count;
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 10, 1), from: s.Time.Seconds + 3);
        Assert.Equal(0, s.Device.Underruns);
        MusicIsEven(s);
        Assert.InRange(s.Thread.State.Shift, (long)(2.7 * HostClock.TimerHz), (long)(2.85 * HostClock.TimerHz));
        Assert.Equal(1, s.Thread.State.Shifts);
        var delays = s.Delays();
        double usual = delays.Where(d => d.Number > 3 && d.Number < before).Max(d => d.Ms);
        var later = delays.Where(d => d.Number > before + 2).Select(d => d.Ms).ToList();
        Assert.True(later.Count > 10);
        Assert.All(later, d => Assert.InRange(d, usual - 21, usual + 21)); // ToneClock.MostPulled
    }

    /// <summary>
    /// The audio thread itself stands for 0.4 s: one gap, then effects are heard as long after their tick as before – the ticks that
    /// fell into the gap are not made up by a longer delay.
    /// </summary>
    [Fact]
    public void A_gap_does_not_stay_in_the_delay()
    {
        var s = new Setup(true);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 10, 0));
        int before = s.Given.Count;
        double resume = s.Time.Seconds + 0.4;
        s.Simulation.Stand(resume);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 10, 1), from: resume);
        Assert.Equal(1, s.Thread.State.Starved);
        MusicIsEven(s);
        var delays = s.Delays();
        double usual = delays.Where(d => d.Number > 3 && d.Number < before).Max(d => d.Ms);
        var later = delays.Where(d => d.Number > before + 4).Select(d => d.Ms).ToList();
        Assert.True(later.Count > 8);
        Assert.All(later, d => Assert.InRange(d, usual - 25, usual + 25));
        Assert.InRange(s.Thread.State.Shift, -18, -12); // 0.4 s less what the queue held and the 0.15 s the game lost too
    }

    /// <summary>
    /// A calm half minute on the bursting device: once the queue is found empty, but the device never lacks samples – it has just taken
    /// the last ones. <see cref="AudioThreadState.Starved"/> counts empty queues, not gaps (review #476 F3).
    /// </summary>
    [Fact]
    public void An_empty_queue_need_not_be_a_gap()
    {
        var s = new Setup(true, seed: 1);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 30, 1));
        Assert.Equal((1, 0), (s.Thread.State.Starved, s.Device.Underruns));
        Assert.InRange(s.Thread.State.LastStarvedWait, 0.019, AudioThread.FirstWait);
    }

    /// <summary>
    /// A real gap after a wait of 30 ms while the queue was filled for 10: <see cref="AudioThreadState.CoveredWait"/> is taken after the
    /// wake-up and covers that wait already, so the two in one line of the log do not tell a gap from an empty queue without one.
    /// </summary>
    [Fact]
    public void The_covered_wait_after_a_gap_includes_its_wait()
    {
        var s = new Setup(false, wait: 0.005, jitter: 0.001);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 45, 0));
        Assert.Equal((0, 0, AudioThread.LeastWait), (s.Thread.State.Starved, s.Device.Underruns, s.Thread.State.CoveredWait));
        double late = s.Time.Seconds + 0.03;
        s.Simulation.Stand(late);
        s.Thread.Wake();
        Assert.Equal(1, s.Thread.State.Starved);
        Assert.True(s.Device.Underruns > 0);
        Assert.InRange(s.Thread.State.LastStarvedWait, 0.03, AudioThread.MostWait);
        Assert.Equal(s.Thread.State.LastStarvedWait, s.Thread.State.CoveredWait);
    }

    /// <summary>
    /// The fill follows the measured waits: 20 ms assumed at first, 10 ms at least, a longer wait at once and for half a minute, no more
    /// than 35 ms. The delay goes down with it, without moving a note of the music.
    /// </summary>
    [Fact]
    public void The_fill_follows_the_measured_wait()
    {
        var s = new Setup(false, wait: 0.005, jitter: 0.001);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 20, 0));
        int first = AudioThread.FillFor(AudioThread.FirstWait, Rate, 256, 256), least = AudioThread.FillFor(AudioThread.LeastWait, Rate, 256, 256);
        Assert.Equal((1280, 768), (first, least));
        Assert.Equal(first, s.Thread.State.Fill);
        int lead = s.Thread.State.Lead;
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 40, 0), from: s.Time.Seconds + 0.01);
        Assert.Equal(least, s.Thread.State.Fill);
        Assert.InRange(lead - s.Thread.State.Lead, first - least - 20, first - least + 20);
        Assert.InRange(s.Thread.State.LongestWait, 0.005, 0.0061);
        Assert.Equal(0, s.Device.Underruns);
        MusicIsEven(s);
        // one wake-up 100 ms late: a gap, then the most the queue is filled for
        double late = s.Time.Seconds + 0.1;
        s.Time.Seconds = late;
        s.Device.Advance(late);
        s.Thread.Wake();
        Assert.Equal(AudioThread.FillFor(AudioThread.MostWait, Rate, 256, 256), s.Thread.State.Fill);
        Assert.Equal(1, s.Thread.State.Starved);
        Assert.InRange(s.Thread.State.LastStarvedWait, 0.1, 0.12);
        Assert.InRange(s.Thread.State.LongestWait, 0.1, 0.12);
    }

    /// <summary>
    /// The samples a queue holds outlast the wait they are for on a device that runs a burst ahead, for every device period.
    /// </summary>
    [Fact]
    public void The_fill_covers_the_wait_and_a_burst()
    {
        foreach (int chunk in new[] { 128, 256, 441, 512, 1024 })
            foreach (int burst in new[] { 0, chunk, chunk + 441 })
                for (int ms = 1; ms <= 40; ms++)
                {
                    int fill = AudioThread.FillFor(ms / 1000.0, Rate, chunk, burst);
                    Assert.Equal(0, fill % chunk);
                    // at most ⌊(wait + burst − chunk) / chunk⌋ + 1 periods are taken; one more is spare
                    Assert.InRange(fill - (ms * Rate / 1000.0 + Math.Max(burst, chunk) - chunk), chunk, 2 * chunk + 1);
                }
    }

    /// <summary>The allowance is the usual distance of the updates and 6 ms; long updates now and then do not raise it, 50 ms is the most.</summary>
    [Theory]
    [InlineData(60, 22.7)]
    [InlineData(120, 14.3)]
    [InlineData(144, 12.9)]
    [InlineData(10, 56)]
    public void The_allowance_follows_the_updates(int hz, double ms)
    {
        var s = new Setup(false);
        s.Updates(AudioThreadProbe.Updates(hz, 0.066, 1, 2, 12, 0));
        Assert.InRange(s.Thread.State.Allowance * 1000, ms - 0.1, ms + 0.1);
    }

    /// <summary>
    /// A sound card 0.1 % faster or slower than the computer's clock: after ten minutes the effects are heard as long after their tick as in
    /// the first, and no tick has been moved.
    /// </summary>
    [Theory]
    [InlineData(1.001)]
    [InlineData(0.999)]
    public void A_drifting_device_is_followed(double speed)
    {
        var clock = new ToneClock(Rate, 256) { Lead = 3000 };
        double now = 0;
        long made = 0;
        var off = new List<double>();
        for (int i = 0; i < 120_000; i++, now += 0.005)
        {
            long taken = (long)(now * Rate * speed / 256) * 256;
            clock.Device(now, taken);
            if (i % 3 == 0) clock.Mark(now, (long)(now * HostClock.PitHz));
            clock.Follow(made);
            made = Math.Max(made, taken + 1280);
            for (; clock.NextPlace < made; clock.Advance())
                // when the device takes the sample of this tick, against the time of the game's tick
                off.Add(clock.NextPlace / (Rate * speed) - clock.NextTick / HostClock.TimerHz);
        }
        Assert.Equal((0, 0), (clock.Shift, clock.Shifts));
        Assert.True(off.Count > 43_000);
        Assert.InRange(off[100], (clock.Lead - 2 * 256) / Rate, clock.Lead / Rate);
        Assert.All(off.Skip(100), o => Assert.InRange(o, off[100] - 0.004, off[100] + 0.004));
    }

    /// <summary>The clock starts with the game's: a game already 18 ticks on (a first update of 0.25 s) starts at tick 19, not at 1.</summary>
    [Fact]
    public void The_ticks_start_with_the_games()
    {
        var s = new Setup(false);
        s.Time.Seconds = 0;
        s.Queue.Enqueue(SoundInstruction.Mark(new(18 * HostClock.TimerDivisor + 5, 0)));
        s.Queue.Enqueue(Effect(0, 1));
        s.Updates([(0.25, 0.001), (0.27, 0.001), (0.6, 0.001)]);
        Assert.Equal(19, s.Player.Ticks[0].Tick);
        Assert.True(s.Player.Ticks[1] == (20, true)); // 20 is a multiple of four
        Assert.Equal(18, s.Player.Executed[0].Tick);
    }

    /// <summary>
    /// An error in the thread (the driver, the device) ends the sound and nothing else: it is kept once, later wake-ups neither play nor
    /// throw, and the queue does not fill up.
    /// </summary>
    [Fact]
    public void An_error_ends_the_sound_only()
    {
        var s = new Setup(false);
        s.Updates(AudioThreadProbe.Updates(60, 0, 0, 5, 1, 0));
        s.Player.Executing = _ => throw new InvalidDataException("no such effect");
        long now = s.Player.Ticks[^1].Tick;
        s.Queue.Enqueue(Effect(now, 1));
        s.Queue.Enqueue(Effect(now, 2));
        s.Time.Seconds += 0.02;
        s.Device.Advance(s.Time.Seconds);
        s.Thread.Wake();
        Assert.Equal("InvalidDataException: no such effect", s.Thread.State.Error);
        long submitted = s.Device.Submitted, wakes = s.Thread.State.Wakes;
        s.Player.Executing = null;
        for (int i = 0; i < 10; i++)
        {
            s.Queue.Enqueue(Effect(now, 3));
            s.Queue.Enqueue(SoundInstruction.Mark(new(0, 0)));
            s.Thread.Wake();
            Assert.Empty(s.Queue);
        }
        Assert.Equal((submitted, wakes), (s.Device.Submitted, s.Thread.State.Wakes));
        Assert.DoesNotContain(s.Player.Executed, e => e.Command.Bx == 3 && e.Tick > now);
        Assert.Equal("InvalidDataException: no such effect", s.Thread.State.Error);
    }

    /// <summary>A device in real time that counts how it is used.</summary>
    private sealed class RealTimeDevice : IPcmOutput
    {
        private readonly long _start = System.Diagnostics.Stopwatch.GetTimestamp();
        private long _submitted;
        private volatile bool _disposed;

        public ManualResetEventSlim? Block { get; init; }
        public ManualResetEventSlim Blocked { get; } = new();
        public int AfterDispose;
        public bool Disposed => _disposed;
        public int Threads => _threads.Count;
        private readonly ConcurrentDictionary<int, bool> _threads = new();

        public int SampleRate => Rate;
        public int DeviceSamples => 256;

        public int QueuedSamples
        {
            get
            {
                Used();
                long taken = (long)(System.Diagnostics.Stopwatch.GetElapsedTime(_start).TotalSeconds * Rate / 256) * 256;
                return (int)Math.Max(0, Interlocked.Read(ref _submitted) - taken);
            }
        }

        public void Submit(ReadOnlySpan<short> samples)
        {
            Used();
            if (Block is not null)
            {
                Blocked.Set();
                Block.Wait();
            }
            Interlocked.Add(ref _submitted, samples.Length);
        }

        private void Used()
        {
            if (_disposed) Interlocked.Increment(ref AfterDispose);
            _threads[Environment.CurrentManagedThreadId] = true;
        }

        public void Dispose() => _disposed = true;
    }

    /// <summary>
    /// The real thread, fed from this one for a second: every instruction once and in order, one thread on the device, and none after the
    /// end, which comes in time and closes the device. No times are checked. Counter-check (local): the device closed before the
    /// thread has ended → red.
    /// </summary>
    [Fact]
    public void The_real_thread_executes_every_instruction_once_and_ends()
    {
        var device = new RealTimeDevice();
        var player = new FakePlayer();
        var queue = new ConcurrentQueue<SoundInstruction>();
        var thread = new AudioThread(player, queue, device, TimeProvider.System);
        player.Thread = thread;
        thread.Start();
        Assert.Throws<InvalidOperationException>(thread.Start);
        var clock = new HostClock();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var last = TimeSpan.Zero;
        int number = 0;
        void Update()
        {
            var now = watch.Elapsed;
            clock.Advance(now - last);
            last = now;
            queue.Enqueue(SoundInstruction.Mark(new(clock.Clocks, TimeProvider.System.GetTimestamp())));
            for (int i = 0; i < 3 && number < 150; i++) queue.Enqueue(Effect(clock.Ticks, ++number));
        }
        while (watch.ElapsedMilliseconds < 1000)
        {
            Update();
            Thread.Sleep(10);
        }
        while (thread.State.Instructions < number && watch.ElapsedMilliseconds < 20_000)
        {
            Update();
            Thread.Sleep(10);
        }
        thread.Dispose();
        thread.Dispose();
        int wakes = (int)thread.State.Wakes;
        Assert.Null(thread.State.Error);
        Assert.True(device.Disposed);
        Assert.Equal(150, number);
        Assert.Equal(Enumerable.Range(1, number), player.Executed.Select(e => (int)e.Command.Bx));
        Assert.Equal(1, device.Threads);
        Assert.True(player.Ticks.Count > 10);
        Assert.Equal(player.Ticks.Select(t => t.Tick), Enumerable.Range((int)player.Ticks[0].Tick, player.Ticks.Count).Select(t => (long)t));
        Thread.Sleep(50);
        Assert.Equal((0, wakes), (device.AfterDispose, (int)thread.State.Wakes));
        Assert.Throws<InvalidOperationException>(thread.Start);
    }

    /// <summary>
    /// A thread that hangs in the device does not hold the end of the program up for more than about a second; the device then stays
    /// open, because the thread may still be in it.
    /// </summary>
    [Fact]
    public void A_hanging_device_does_not_hold_up_the_end()
    {
        using var block = new ManualResetEventSlim();
        var device = new RealTimeDevice { Block = block };
        var player = new FakePlayer();
        var thread = new AudioThread(player, new ConcurrentQueue<SoundInstruction>(), device, TimeProvider.System);
        player.Thread = thread;
        thread.Start();
        Assert.True(device.Blocked.Wait(20_000));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        thread.Dispose();
        Assert.InRange(watch.Elapsed, AudioThread.EndTimeout * 0.9, TimeSpan.FromSeconds(15));
        Assert.False(device.Disposed);
        block.Set();
    }

    /// <summary>
    /// The sound log shows the waits measured, gaps, late instructions and shifts of the clock, each event once, and a summary per period.
    /// </summary>
    [Fact]
    public void The_sound_log_shows_waits_gaps_and_late_instructions()
    {
        var text = new StringWriter();
        var log = new SoundLog(text, TimeSpan.FromSeconds(1));
        var state = new AudioThreadState(100, 0.0073, 0.0052, 0.0011, 0.010, 0, 0, 1280, 697, 0.0143, 2608, 40, 0, 0, 0, 0, null);
        void Update(int ms) => log.Update(TimeSpan.FromMilliseconds(ms), state);
        Update(400);
        Assert.Equal("", text.ToString());
        state = state with { Starved = 2, LastStarvedWait = 0.0412, Late = 3, MostLate = 4, Shift = -7, Shifts = 1 };
        Update(16);
        const string tail = ", Füllung 1280, Schub 697, Vorlauf 2608 Samples, Frist 14.3 ms, Update 16.0 ms";
        Assert.Equal(["Ton-Log 0.416 s: Leerlauf ×2, Wartezeit 41.2 ms (gedeckt 10.0)" + tail,
            "Ton-Log 0.416 s: verspätete Anweisungen ×3, höchstens 4 Ticks" + tail,
            "Ton-Log 0.416 s: Tonuhr versetzt von 0 auf -7 Ticks" + tail, ""], text.ToString().Split(Environment.NewLine));
        text.GetStringBuilder().Clear();
        state = state with { Wakes = 190, Instructions = 52 };
        Update(584);
        Assert.Equal("Ton-Log 1 s: Leerlauf 2, Wartezeit längste 7.3 / mittlere 5.2 ms (gedeckt 10.0), Rechenzeit längste 1.1 ms, geweckt 190×, "
            + "Anweisungen 52, verspätet 3 (höchstens 4 Ticks), Füllung 1280, Schub 697, Vorlauf 2608 Samples, Frist 14.3 ms, "
            + "Versatz -7 Ticks (1×), längstes Update 584.0 ms" + Environment.NewLine, text.ToString());
        text.GetStringBuilder().Clear();
        state = state with { Wakes = 290, Error = "X: y" };
        Update(1000);
        Assert.Contains("geweckt 100×, Anweisungen 0, verspätet 0 ", text.ToString());
        Assert.EndsWith(", beendet: X: y" + Environment.NewLine, text.ToString());
        text.GetStringBuilder().Clear();
        log.Update(TimeSpan.FromSeconds(1), null);
        Assert.Equal("Ton-Log 3 s: kein Tongerät" + Environment.NewLine, text.ToString());
    }
}
