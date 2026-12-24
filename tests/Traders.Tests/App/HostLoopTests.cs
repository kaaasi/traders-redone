using System.Collections.Concurrent;
using Traders.App;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.Tests.Audio;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// The wiring of the window host (<see cref="HostLoop"/>, #475; review #473 F2): clock, program, instructions, time marks and audio
/// thread, on a simulated clock and device. <see cref="HostGame"/> only calls Load, Update and Dispose.
/// </summary>
public class HostLoopTests(ITestOutputHelper output)
{
    private const double WindowHz = 60;

    /// <summary>The loop with a program, its audio thread woken by the simulation instead of a thread.</summary>
    private sealed class Setup : IDisposable
    {
        public Setup(bool computingTime = true, bool device = true, Func<IPcmOutput>? output = null, IMenuHost? menuHost = null,
            double windowHz = WindowHz)
        {
            _windowHz = windowHz;
            Program = HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime])
                .CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]), menuHost);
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
        private readonly double _windowHz;
        private double _last;
        private bool _started;

        /// <summary>Updates up to <paramref name="seconds"/> at the window's rate; the thread wakes in between.</summary>
        public void Run(double seconds, Func<double, IReadOnlyCollection<byte>>? keys = null, Action? after = null)
        {
            // the first update takes no time, as MonoGame's
            for (double t = _started ? _last + 1 / _windowHz : 0; t < seconds; t += 1 / _windowHz)
            {
                _started = true;
                Simulation?.Until(t);
                Time.Seconds = t;
                Loop.Update(TimeSpan.FromSeconds(t - _last), keys?.Invoke(t) ?? []);
                _last = t;
                after?.Invoke();
            }
        }

        /// <summary>One update with the keys held.</summary>
        public void Step(params byte[] held) => Run(_started ? _last + 1.5 / _windowHz : 0.5 / _windowHz, _ => held);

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
        Assert.Empty(Queue(silent.Sound));

        var late = HostSound.ForDirectory(TestGameData.DosDir, (_, _) => null);
        late.Tick(1, false);
        Assert.Throws<InvalidOperationException>(() => late.HandOver());
    }

    /// <summary>The original's menu host with a load that reports success and leaves the state alone: the game goes on without a load.</summary>
    private sealed class WithoutLoad(IMenuHost inner) : IMenuHost
    {
        public bool LoadGame(Dgroup state) => true;
        public bool SaveGame(Dgroup state) => inner.SaveGame(state);
        public bool CalibrationFailed(int stick, int step) => inner.CalibrationFailed(stick, step);
    }

    /// <summary>The start of a call of the week: the saved fields as the file holds them and the random state DS:10D2.</summary>
    private sealed record PhaseStart(int Week, int Call, byte[] Fields, uint Random);

    /// <summary>
    /// The saved fields of <paramref name="state"/> in the file's layout. <see cref="SaveGame.Write(Dgroup)"/> sets the loop variables
    /// of 2336:000A, hence on a copy.
    /// </summary>
    private static byte[] Fields(Dgroup state) => SaveGame.Write(Copy(state));

    private static Dgroup Copy(Dgroup state) => new(state.Bytes.ToArray());

    /// <summary>
    /// Games played in step by the same keys, an update of each at a time (140 Hz: at most one frame per update, so what a frame did
    /// is seen before the next one). The keys follow the state of the first; <see cref="After"/> looks at them after every update.
    /// </summary>
    private sealed class Players(params Setup[] all)
    {
        private readonly Setup _first = all[0];

        public Action? After { get; set; }

        private void Step(params byte[] held)
        {
            foreach (var s in all) s.Step(held);
            After?.Invoke();
        }

        public void Until(string what, double seconds, Func<Setup, bool> reached, params byte[] held)
        {
            for (double end = _first.Time.Seconds + seconds; !reached(_first);)
            {
                Assert.True(_first.Time.Seconds < end, $"{what}: not reached within {seconds} s");
                Step(held);
            }
        }

        public void Wait(double seconds)
        {
            for (double end = _first.Time.Seconds + seconds; _first.Time.Seconds < end;) Step();
        }

        public void Press(byte key, double pause = 1.5)
        {
            for (double end = _first.Time.Seconds + 0.1; _first.Time.Seconds < end;) Step(key);
            Wait(pause);
        }

        private static int Passes(Setup s) => s.Program.Menu.Menu?.RandomCalls.Count(c => c.Argument == 1) ?? 0;

        private static int Top(Setup s) => s.Program.Core.S16(MenuLayout.PlaqueTop);

        /// <summary>Until the main menu, entered for the <paramref name="calls"/>th time, takes keys.</summary>
        public void ToMainMenu(int calls) =>
            Until($"main menu {calls}", 60, s => s.Program.Menu.Calls == calls && Passes(s) >= 5);

        /// <summary>F8 in the main menu: 192D:0F96 sets the plaque's top to 1Bh (0FB7), then its fades.</summary>
        public void OpenDiskMenu()
        {
            Until("disk menu", 5, s => Top(s) == 0x1B, MenuKeys.F8);
            Wait(3);
        }

        /// <summary>RETURN in the disk menu, and the main menu after it.</summary>
        public void CloseDiskMenu()
        {
            int passes = Passes(_first);
            Press(MenuKeys.Enter, 0);
            Until("main menu after the disk menu", 10, s => Passes(s) >= passes + 5);
        }

        /// <summary>RETURN in the main menu with a game in progress: the dialog 192D:12A6.</summary>
        public void OpenContinueDialog()
        {
            Press(MenuKeys.Enter, 0);
            Until("continue dialog", 5, s => Top(s) == 0x32);
            Wait(3);
        }

        /// <summary>A in the dialog up to the report (call 3), then the calls up to the trade (call 23); returns their starts.</summary>
        public List<PhaseStart> ContinueToTrade()
        {
            var starts = new List<PhaseStart>();
            int seen = 0;
            var before = After;
            After = () =>
            {
                before?.Invoke();
                if (_first.Program.Machine.WeekMachine is not { } w || w.NextStep == seen || _first.Program.Menu.Menu!.Result is null) return;
                seen = w.NextStep;
                starts.Add(new(w.Week, seen, Fields(_first.Program.Core), _first.Program.Core.U32(DgroupLayout.RandomSeed)));
            };
            Until("report", 10, _ => seen == WeekSteps.ReportCall, MenuKeys.A);
            Until("trade", 600, _ => seen == WeekSteps.TradeCall);
            Wait(5);
            After = before;
            return starts;
        }
    }

    /// <summary>
    /// Saving and loading as a player does it (review of round 12, #483): <see cref="HostLoop"/> with <see cref="SaveFileHost"/> and
    /// the simulated sound device; a game of four computers is left at the report of week 1 with backspace, saved with F8/S, every
    /// saved field is then changed in memory, and L, RETURN, RETURN, A go on with the file. A second game gets the same keys, but its L
    /// loads nothing and nothing was changed (<see cref="WithoutLoad"/>): from the load on up to the trade of the week (call 23) the
    /// whole data segment – saved fields, money and stocks, random state DS:10D2 – and the OPL writes of the audio thread are the same in
    /// every update, and the sound runs on (no gap, no instruction left). Then a fresh program: S without a game writes
    /// nothing, L loads the file, the report starts with the saved week and the calls up to the trade have the fields and random
    /// states of the game that went on (its DS:10D2 is set to that game's in the dialog: the file does not hold it, 2336:000A).
    /// Counter-checks (local), all red: a saved field left out of <see cref="SaveGame.Read"/>; a load that reports success without
    /// reading the file; the load without DS:08FA = 1; a random number drawn by the load; the sound commands dropped after a load.
    /// </summary>
    [GameDataTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_game_saved_and_loaded_over_the_menu_goes_on_with_its_sound(bool computingTime)
    {
        const double hz = 140;
        string folder = Path.Combine(Path.GetTempPath(), "traders-f8-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(folder, SaveGame.FileName);
        try
        {
            using var loaded = new Setup(computingTime, menuHost: new SaveFileHost(folder), windowHz: hz);
            using var plain = new Setup(computingTime, menuHost: new WithoutLoad(new SaveFileHost(folder + "-ohne")), windowHz: hz);
            loaded.Loop.Load();
            plain.Loop.Load();
            var play = new Players(loaded, plain);
            play.ToMainMenu(1);
            play.Press(MenuKeys.Enter, 0);
            play.Until("report of week 1", 600, s => s.Program.Machine.WeekMachine is { Week: 1, NextStep: WeekSteps.ReportCall });
            play.Wait(2);
            play.Until("main menu after the abort", 10, s => s.Program.Menu.Calls == 2, 0x0E);
            play.ToMainMenu(2);
            play.OpenDiskMenu();
            Assert.False(File.Exists(file));
            play.Press(MenuKeys.S);
            var core = loaded.Program.Core;
            byte[] saved = Fields(core);
            Assert.Equal(saved, File.ReadAllBytes(file));
            Assert.Equal(saved, Fields(plain.Program.Core));

            // every saved field and the field origin worked out from them (192D:0058) other than in the file
            foreach (var slot in SaveGame.Slots)
                for (int i = 0; i < slot.Width; i++) core.Set(slot.Offset + i, (byte)(core.U8(slot.Offset + i) ^ 0x55));
            Assert.False(core.Bytes.AsSpan().SequenceEqual(plain.Program.Core.Bytes));
            uint random = core.U32(DgroupLayout.RandomSeed);
            play.Press(MenuKeys.L);
            Assert.Equal(saved, File.ReadAllBytes(file));
            Assert.Equal(random, core.U32(DgroupLayout.RandomSeed)); // the disk menu 192D:10F8 and the load draw no random number
            long instructions = loaded.Loop.Audio!.State.Instructions;
            int writes = loaded.Writes.Count, updates = 0;
            play.After = () =>
            {
                updates++;
                var (a, b) = (loaded.Program.Core.Bytes, plain.Program.Core.Bytes);
                if (!a.AsSpan().SequenceEqual(b))
                    Assert.Fail($"{loaded.Time.Seconds:F3} s: loaded and unloaded game differ at " +
                        string.Join(" ", Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).Take(20).Select(i => $"DS:{i:X4}")));
                Assert.Equal((plain.Program.LastFrame, plain.Program.Time?.VideoFrame), (loaded.Program.LastFrame, loaded.Program.Time?.VideoFrame));
            };
            play.CloseDiskMenu();
            play.OpenContinueDialog();
            random = core.U32(DgroupLayout.RandomSeed);
            var calls = play.ContinueToTrade();
            Assert.Equal((1, WeekSteps.ReportCall), (calls[0].Week, calls[0].Call));
            Assert.Equal(saved, calls[0].Fields);
            Assert.Equal(WeekSteps.TradeCall, calls[^1].Call);
            Assert.NotEqual(saved, calls[^1].Fields); // the week changed the state
            Assert.Equal(plain.Writes, loaded.Writes);
            AssertSound(loaded, writes, instructions);

            using var fresh = new Setup(computingTime, menuHost: new SaveFileHost(folder), windowHz: hz);
            fresh.Loop.Load();
            var again = new Players(fresh);
            var time = File.GetLastWriteTimeUtc(file);
            again.ToMainMenu(1);
            again.OpenDiskMenu();
            again.Press(MenuKeys.S);
            Assert.Equal((time, 0), (File.GetLastWriteTimeUtc(file), fresh.Program.Core.U8(MenuLayout.GameInProgress)));
            Assert.Equal(saved, File.ReadAllBytes(file));
            Assert.NotEqual(saved, Fields(fresh.Program.Core));
            again.Press(MenuKeys.L);
            Assert.Equal(saved, Fields(fresh.Program.Core));
            instructions = fresh.Loop.Audio!.State.Instructions;
            writes = fresh.Writes.Count;
            again.CloseDiskMenu();
            again.OpenContinueDialog();
            fresh.Program.Core.Set(DgroupLayout.RandomSeed, random);
            var after = again.ContinueToTrade();
            Assert.Equal(calls.Select(c => (c.Week, c.Call)), after.Select(c => (c.Week, c.Call)));
            foreach (var (a, b) in calls.Zip(after))
            {
                Assert.True(a.Random == b.Random, $"week {a.Week} call {a.Call}: DS:10D2 {a.Random:X8}, after a fresh start {b.Random:X8}");
                Assert.True(a.Fields.AsSpan().SequenceEqual(b.Fields), $"week {a.Week} call {a.Call}: the saved fields differ after a fresh start");
            }
            AssertSound(fresh, writes, instructions);
            output.WriteLine($"{updates} updates and {calls.Count} calls compared: {string.Join(" ", calls.Select(c => c.Call))}");
        }
        finally
        {
            foreach (var f in new[] { folder, folder + "-ohne" })
                if (Directory.Exists(f)) Directory.Delete(f, true);
        }
    }

    /// <summary>
    /// The sound since the load, when <paramref name="writes"/> OPL writes and <paramref name="instructions"/> instructions were
    /// made: instructions of the game executed and none left, OPL writes up to the end, and in the whole run no empty queue, no gap,
    /// no shift of the ticks and no error.
    /// </summary>
    private void AssertSound(Setup s, int writes, long instructions)
    {
        var state = s.Loop.Audio!.State;
        output.WriteLine($"{s.Writes.Count - writes} OPL writes, {state.Instructions - instructions} of {state.Instructions} instructions since the load; " +
                         $"underruns {s.Device.Underruns}, {state}");
        Assert.Equal((null, 0, 0, 0L), (state.Error, state.Starved, s.Device.Underruns, state.Shift));
        // one tick late now and then is the calm play with the computing time (AudioThread.Spare: 1 of 10 656 instructions)
        Assert.True(state.Late <= 2 && state.MostLate <= 1, $"{state.Late} instructions late, up to {state.MostLate} ticks");
        Assert.Equal("", s.Log.ToString());
        Assert.True(state.Instructions > instructions + 20, $"{state.Instructions - instructions} instructions since the load");
        var times = s.Writes.Skip(writes).Select(w => w.Opl.Tick / HostClock.TimerHz).ToList();
        Assert.True(times.Count > 1000, $"{times.Count} OPL writes since the load");
        double pause = times.Append(s.Time.Seconds).Zip(times.Skip(1).Append(s.Time.Seconds), (a, b) => b - a).Max();
        output.WriteLine($"longest time without an OPL write {pause:F2} s");
        Assert.True(pause < 5, $"no OPL write for {pause:F2} s after the load");
        // one more second without updates: what is in the queue now is executed
        s.Simulation!.Until(s.Time.Seconds + 1);
        Assert.Empty(Queue(s.Sound));
    }

    /// <summary>The instructions of the game not yet taken by the audio thread.</summary>
    private static ConcurrentQueue<SoundInstruction> Queue(HostSound sound) =>
        typeof(HostSound).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Select(f => f.GetValue(sound)).OfType<ConcurrentQueue<SoundInstruction>>().Single();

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
