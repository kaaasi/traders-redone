using System.Collections.Concurrent;
using Traders.App;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Phases;
using Traders.Tests.Audio;

namespace Traders.Tests.App;

/// <summary>
/// The wiring of the window host (<see cref="HostLoop"/>, #475; review #473 F2): clock, program, instructions, time marks and audio
/// thread, on a simulated clock and device. <see cref="HostGame"/> only calls Load, Update and Dispose.
/// </summary>
public class HostLoopTests
{
    private const double WindowHz = 60;

    /// <summary>The loop with a program, its audio thread woken by the simulation instead of a thread.</summary>
    private sealed class Setup : IDisposable
    {
        public Setup(bool computingTime = true, bool device = true, Func<IPcmOutput>? output = null)
        {
            Program = HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime])
                .CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]));
            Sound = (HostSound)Program.SoundHost;
            if (device) Sound.Written += w => Writes.Add((w, Loop!.Audio!.Rendered));
            Device = AudioThreadProbe.Device(true, 465);
            Loop = new HostLoop(Program, Time, () => device ? output?.Invoke() ?? Device : null, Log, new SoundLog(SoundLog, TimeSpan.FromSeconds(10)),
                thread =>
                {
                    Started++;
                    Simulation = new(thread, Device.Advance, Time, 0.005, 0.015, 0);
                });
        }

        public ProgramHost Program { get; }
        public HostSound Sound { get; }
        public SimulatedSdlDevice Device { get; }
        public AudioThreadProbe.ManualTime Time { get; } = new();
        public HostLoop Loop { get; }
        public StringWriter Log { get; } = new();
        public StringWriter SoundLog { get; } = new();
        public AudioThreadProbe.Simulation? Simulation { get; private set; }
        public int Started { get; private set; }
        public List<(OplWrite Opl, long Sample)> Writes { get; } = [];
        private double _last;
        private bool _started;

        /// <summary>Updates up to <paramref name="seconds"/> at the window's rate; the thread wakes in between.</summary>
        public void Run(double seconds, Func<double, IReadOnlyCollection<byte>>? keys = null, Action? after = null)
        {
            // the first update takes no time, as MonoGame's
            for (double t = _started ? _last + 1 / WindowHz : 0; t < seconds; t += 1 / WindowHz)
            {
                _started = true;
                Simulation?.Until(t);
                Time.Seconds = t;
                Loop.Update(TimeSpan.FromSeconds(t - _last), keys?.Invoke(t) ?? []);
                _last = t;
                after?.Invoke();
            }
        }

        public void Dispose() => Loop.Dispose();
    }

    private static readonly (double At, byte Code)[] Keys = [(8, 0x40), (10, 0x3B), (12, 0x1C), (14, 0x1C)];

    private static IReadOnlyCollection<byte> Held(double t) => [.. Keys.Where(k => t >= k.At && t < k.At + 0.1).Select(k => k.Code)];

    /// <summary>
    /// Intro, menu and start of a game through the loop: the audio thread makes the OPL writes the player makes in the game's
    /// thread, in the same ticks; the data segment, retraces and display frames are the same in every update, with and
    /// without a sound device, with and without the computing time. Counter-checks (local), all red: no time mark; the mark with the
    /// clock before the update; the ticks after the frames; the player not handed over; the frame one too far.
    /// </summary>
    [GameDataTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_loop_plays_what_the_program_plays_without_it(bool computingTime)
    {
        const double seconds = 40;
        using var heard = new Setup(computingTime);
        using var silent = new Setup(computingTime, device: false);
        heard.Loop.Load();
        silent.Loop.Load();
        Assert.Equal((1, 0), (heard.Started, silent.Started));
        Assert.Null(silent.Loop.Audio);

        // the program and its sound as the host ran them in one thread (HostSound plays at once)
        var plain = HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime]).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]));
        var sound = (HostSound)plain.SoundHost;
        var writes = new List<OplWrite>();
        sound.Written += writes.Add;
        var clock = new HostClock();
        var timer = new TimerTicks();
        long tick = 0;
        double last = 0;
        heard.Run(seconds, Held, () =>
        {
            double t = heard.Time.Seconds;
            silent.Run(t + 0.5 / WindowHz, Held);
            var (ticks, frames) = clock.Advance(TimeSpan.FromSeconds(t - last));
            last = t;
            if (!plain.TicksSound)
                for (int i = 0; i < ticks; i++) sound.Tick(++tick, timer.Tick());
            if (frames > 0) plain.Frame(HostGame.TargetFrame(clock), Held(t));
            foreach (var other in new[] { heard, silent })
            {
                if (!other.Program.Core.Bytes.AsSpan().SequenceEqual(plain.Core.Bytes)) Assert.Fail($"{t:F3} s: the data segments differ");
                Assert.Equal((plain.LastFrame, plain.Time?.VideoFrame), (other.Program.LastFrame, other.Program.Time?.VideoFrame));
                Assert.Equal(sound.Game.LastInterrupt, other.Sound.Game.LastInterrupt);
                Assert.Equal(sound.PlaybackState, other.Sound.PlaybackState);
            }
        });
        var state = heard.Loop.Audio!.State;
        Assert.Equal((null, 0, 0, 0), (state.Error, state.Late, state.Shift, state.Starved));
        long until = heard.Writes[^1].Opl.Tick - 1;
        Assert.True(until > (seconds - 1) * HostClock.TimerHz);
        var expected = writes.Where(w => w.Tick <= until).ToList();
        Assert.True(expected.Count > 2000, $"{expected.Count} writes");
        Assert.Equal(expected, heard.Writes.Select(w => w.Opl).Where(w => w.Tick <= until));
        Assert.Contains("Ton-Log 10 s: Leerlauf 0, Wartezeit längste ", heard.SoundLog.ToString());
        Assert.Contains("Ton-Log 10 s: kein Tongerät", silent.SoundLog.ToString());
        Assert.Equal("", heard.Log.ToString());

        // every tick a constant time after the game's clock reached it, within the DOSBox chain (the marks carry the right time); what an
        // instruction writes itself carries the tick before the one it is played with
        heard.Device.Advance(heard.Time.Seconds + 0.2);
        var delays = heard.Writes.Where(w => w.Opl.Tick > 5 * 73 && w.Opl.Tick < until - 20)
            .Select(w => heard.Device.HeardAt(w.Sample) - w.Opl.Tick / HostClock.TimerHz).Order().ToList();
        Assert.InRange(delays[0], 0.055, 0.084);
        Assert.InRange(delays[delays.Count * 9 / 10], 0.055, 0.084);
        Assert.InRange(delays[^1], 0.055, 0.084 + 1 / HostClock.TimerHz);
    }

    /// <summary>
    /// Load waits for the music's tables, so the first update does not; an update before it is refused, and so is a second one. Counter-check
    /// (local): without the wait → red.
    /// </summary>
    [GameDataTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Load_waits_for_the_tables_before_the_first_update(bool device)
    {
        using var s = new Setup(device: device);
        Assert.False(s.Sound.Game.TablesReady);
        Assert.Throws<InvalidOperationException>(() => s.Loop.Update(TimeSpan.Zero, []));
        s.Loop.Load();
        Assert.True(s.Sound.Game.TablesReady);
        Assert.Throws<InvalidOperationException>(s.Loop.Load);
    }

    /// <summary>
    /// After the hand-over the game's thread has no way to the player; without a device the instructions do not pile up. Counter-check
    /// (local): <see cref="HostSound.Discard"/> without emptying the queue → red.
    /// </summary>
    [GameDataFact]
    public void The_player_belongs_to_the_thread_or_to_nobody()
    {
        using var s = new Setup();
        s.Loop.Load();
        Assert.Throws<InvalidOperationException>(() => s.Sound.Player);
        Assert.Throws<InvalidOperationException>(() => s.Sound.HandOver());

        using var silent = new Setup(device: false);
        silent.Loop.Load();
        silent.Run(12, Held);
        Assert.Throws<InvalidOperationException>(() => silent.Sound.Player);
        var queue = typeof(HostSound).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Select(f => f.GetValue(silent.Sound)).OfType<ConcurrentQueue<SoundInstruction>>().Single();
        Assert.Empty(queue);

        var late = HostSound.ForDirectory(TestGameData.DosDir, (_, _) => null);
        late.Tick(1, false);
        Assert.Throws<InvalidOperationException>(() => late.HandOver());
    }

    private sealed class BrokenDevice(SimulatedSdlDevice inner) : IPcmOutput
    {
        public bool Broken { get; set; }
        public int Disposed { get; private set; }
        public int SampleRate => inner.SampleRate;
        public int DeviceSamples => inner.DeviceSamples;
        public int QueuedSamples => inner.QueuedSamples;

        public void Submit(ReadOnlySpan<short> samples)
        {
            if (Broken) throw new InvalidOperationException("SDL_QueueAudio: device lost");
            inner.Submit(samples);
        }

        public void Dispose() => Disposed++;
    }

    /// <summary>
    /// The device fails in the middle of the intro: one line in the log, the program runs on as without a device. The device is closed
    /// once at the end.
    /// </summary>
    [GameDataFact]
    public void An_error_of_the_sound_is_reported_once_and_the_program_runs_on()
    {
        BrokenDevice? device = null;
        Setup? s = null;
        s = new Setup(output: () => device = new BrokenDevice(s!.Device));
        using var silent = new Setup(device: false);
        s.Loop.Load();
        silent.Loop.Load();
        s.Run(3, Held);
        device!.Broken = true;
        // not the simulation: it takes an error for a fault of the test
        for (int i = 0; i < 10; i++)
        {
            s.Time.Seconds += 0.01;
            s.Device.Advance(s.Time.Seconds);
            s.Loop.Audio!.Wake();
        }
        Assert.Equal("InvalidOperationException: SDL_QueueAudio: device lost", s.Loop.Audio!.State.Error);
        for (int i = 0; i < 600; i++) s.Loop.Update(TimeSpan.FromSeconds(1 / WindowHz), []);
        silent.Run(3, Held);
        for (int i = 0; i < 600; i++) silent.Loop.Update(TimeSpan.FromSeconds(1 / WindowHz), []);
        Assert.Equal("Ton: Fehler im Audiothread (InvalidOperationException: SDL_QueueAudio: device lost) – weiter ohne Ton" + Environment.NewLine,
            s.Log.ToString());
        Assert.True(s.Program.LastFrame > 600);
        Assert.Equal(silent.Program.LastFrame, s.Program.LastFrame);
        Assert.True(silent.Program.Core.Bytes.AsSpan().SequenceEqual(s.Program.Core.Bytes));
        Assert.Equal(0, device.Disposed);
        s.Loop.Dispose();
        s.Loop.Dispose();
        Assert.Equal(1, device.Disposed);
    }

    /// <summary>Without the original files there is no program and no sound: no device is opened, the clock runs.</summary>
    [Fact]
    public void Without_a_program_no_device_is_opened()
    {
        using var loop = new HostLoop(null, TimeProvider.System, () => throw new InvalidOperationException("no sound wanted"), TextWriter.Null);
        loop.Load();
        loop.Update(TimeSpan.FromSeconds(0.1), []);
        loop.Update(TimeSpan.FromSeconds(5), []); // HostGame.MaxStep
        Assert.Null(loop.Audio);
        Assert.Equal((long)(0.35 * HostClock.PitHz), loop.Clock.Clocks);
    }

    /// <summary>
    /// The loop as the program uses it, with the real thread on SDL's silent driver: starts, plays the intro and ends the thread before it
    /// closes the device.
    /// </summary>
    [GameDataFact]
    public void The_loop_starts_and_ends_the_real_thread()
    {
        var program = HostArguments.Parse([]).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]));
        var log = new StringWriter();
        var device = new SilentDevice();
        var loop = new HostLoop(program, TimeProvider.System, () => device, log);
        loop.Load();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var last = TimeSpan.Zero;
        while (loop.Audio!.State.Instructions < 10 && watch.Elapsed < TimeSpan.FromSeconds(20))
        {
            Thread.Sleep(10);
            var now = watch.Elapsed;
            loop.Update(now - last, []);
            last = now;
        }
        Assert.True(loop.Audio.State.Instructions >= 10);
        loop.Dispose();
        Assert.True(device.Disposed);
        long wakes = loop.Audio.State.Wakes;
        Thread.Sleep(50);
        Assert.Equal(wakes, loop.Audio.State.Wakes);
        Assert.Equal("", log.ToString());
    }

    /// <summary>Takes everything at once and always wants more.</summary>
    private sealed class SilentDevice : IPcmOutput
    {
        private int _queued;
        public volatile bool Disposed;
        public int SampleRate => SdlPcmOutput.DefaultSampleRate;
        public int DeviceSamples => 256;
        public int QueuedSamples => _queued = Math.Max(0, _queued - 256);
        public void Submit(ReadOnlySpan<short> samples) => _queued += samples.Length;
        public void Dispose() => Disposed = true;
    }
}
