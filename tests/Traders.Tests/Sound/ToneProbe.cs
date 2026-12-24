using System.Globalization;
using Traders.App;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Menus;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.RefEmu.Hardware;
using Traders.RefEmu.Machine;
using Traders.Tests.Audio;

namespace Traders.Tests.Sound;

/// <summary>
/// Sound diagnosis of lane ton (round 12, part 1; issues #285–#287): the program start up to the main menu and then the menu
/// without input, on three layers – the RefEmu with the resident FXDRIVER (the oracle), the port's sound output stamped with
/// timer ticks (core, effect machine, music driver, no host timing) and the host path (the program in <see cref="HostLoop"/>, its
/// <see cref="AudioThread"/> on a simulated sound device). Each run gives its OPL writes, its sound
/// events with times and a WAV; <c>tools/ton_messung.py</c> measures the WAVs against the DOSBox recording relative to a marker.
/// </summary>
public static class ToneProbe
{
    public const int SampleRate = 44_100;

    /// <summary>A sound event with its time in seconds since the run's start.</summary>
    public readonly record struct Event(double Seconds, string What);

    public sealed record Run(string Name, short[] Samples, List<Event> Events, List<OplWrite> Writes, OplClock Clock)
    {
        /// <summary>Seconds since the run's start of the first sample (the first write).</summary>
        public double Origin { get; init; }

        public void Save(string dir)
        {
            Directory.CreateDirectory(dir);
            using (var f = File.Create(Path.Combine(dir, Name + ".wav"))) OplRenderer.WriteWav(f, Samples, SampleRate);
            using var w = File.CreateText(Path.Combine(dir, Name + "-events.txt"));
            w.WriteLine($"# {Name}: times in seconds since the run's start; WAV sample 0 = {Origin.ToString("F4", CultureInfo.InvariantCulture)} s");
            foreach (var e in Events) w.WriteLine($"{e.Seconds.ToString("F4", CultureInfo.InvariantCulture)} {e.What}");
            using var o = File.CreateText(Path.Combine(dir, Name + "-opl.txt"));
            o.WriteLine($"# {Name}: OPL writes, seconds since the run's start, register, value");
            foreach (var x in Writes)
                o.WriteLine($"{(x.Tick / Clock.Hz).ToString("F5", CultureInfo.InvariantCulture)} {x.Register:X2} {x.Value:X2}");
        }
    }

    /// <summary>
    /// The original (TRADERS.BAT: FXDRIVER resident, then T.EXE) from the start to <paramref name="secondsAfterMenu"/> after the
    /// main menu is entered (192D:0007), with the standard answer of the code request (OriginalProgram.Start).
    /// </summary>
    public static Run RefEmu(string dosDir, double secondsAfterMenu)
    {
        var p = OriginalProgram.Start(dosDir, runFxDriver: true);
        var m = p.Machine;
        var events = new List<Event>();
        var trace = new OplTrace(m);
        ushort entry = m.Mem.Read16(0, 0x64 * 4), driver = m.Mem.Read16(0, 0x64 * 4 + 2);
        m.AddCodeHook(driver, entry, mm =>
        {
            var c = mm.Cpu;
            if (c.Ax is 0x10 or 0x12) return; // buffers, state polls
            string name = c.Ax == SoundCommand.Load ? " " + mm.Mem.ReadAsciiz(c.Bx, c.Cx) : "";
            events.Add(new(mm.Seconds, $"int64 fn {c.Ax:X2} bx {c.Bx:X4}{name}"));
        });
        static ushort Arg(PcMachine mm, int i) => mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 4 + 2 * i));
        m.AddCodeHook(p.Segment(0x218B), 0x0094, mm => events.Add(new(mm.Seconds, $"218B:0094({Arg(mm, 0)}, {Arg(mm, 1)})")));
        m.AddCodeHook(p.Segment(0x218B), 0x0153, mm => events.Add(new(mm.Seconds, "218B:0153 stop")));
        m.AddCodeHook(p.Segment(0x21A7), 0x0054, mm => events.Add(new(mm.Seconds, $"21A7:0054 effect {Arg(mm, 1):X2}")));
        m.AddCodeHook(p.Segment(0x21FD), 0x0687, mm => events.Add(new(mm.Seconds, "21FD:0687 code request")));
        double? menu = null;
        m.AddCodeHook(p.Segment(0x192D), 0x0007, mm =>
        {
            menu ??= mm.Seconds;
            events.Add(new(mm.Seconds, "192D:0007 main menu"));
        });
        m.AddCodeHook(p.Segment(0x27C6), 0x037A, mm => events.Add(new(mm.Seconds, "27C6:037A timer on")));
        // OriginalProgram.Start schedules the four digits of the code request at 14.0 + 0.4 i s after loading T.EXE
        for (int i = 0; i < 4; i++) events.Add(new(m.Seconds + 14.0 + 0.4 * i, "key 1 (scheduled)"));
        while (menu is null ? m.Seconds < 60 : m.Seconds < menu + secondsAfterMenu) m.RunFor(0.25);
        var writes = trace.Writes.Select(w => new OplWrite(w.Time, w.Register, w.Value)).ToList();
        events.Sort((a, b) => a.Seconds.CompareTo(b.Seconds));
        var samples = OplRenderer.Render(writes, OplClock.Pit, SampleRate, origin: 0, tailSeconds: 0);
        return new Run("refemu", samples, events, writes, OplClock.Pit);
    }

    /// <summary>A device that plays its queue in real time from the start; underruns are played as silence.</summary>
    public sealed class SimulatedDevice(int sampleRate) : IPcmOutput
    {
        private long _submitted;

        public int SampleRate => sampleRate;

        /// <summary>Everything the device played, silence of underruns included.</summary>
        public List<short> Played { get; } = [];

        public long UnderrunSamples { get; private set; }

        public int Underruns { get; private set; }

        private readonly Queue<short> _queue = new();

        /// <summary>It plays sample by sample up to the position given; the audio thread sizes its reserve for a usual period.</summary>
        public int DeviceSamples => SdlPcmOutput.RequestedDeviceSamples;

        public int QueuedSamples => _queue.Count;

        /// <summary>Plays up to sample position <paramref name="position"/> (seconds · rate since the start).</summary>
        public void PlayTo(long position)
        {
            bool dry = false;
            while (Played.Count < position)
            {
                if (_queue.Count > 0) { Played.Add(_queue.Dequeue()); dry = false; }
                else
                {
                    if (!dry && _submitted > 0) Underruns++;
                    dry = true;
                    Played.Add(0);
                    if (_submitted > 0) UnderrunSamples++;
                }
            }
        }

        public void Submit(ReadOnlySpan<short> samples)
        {
            foreach (var s in samples) _queue.Enqueue(s);
            _submitted += samples.Length;
        }

        public void Dispose() { }
    }

    /// <summary>Updates every 1/60 s, no input, until <paramref name="secondsAfterMenu"/> after the main menu; notes its steps.</summary>
    private static double Updates(ProgramHost host, double secondsAfterMenu, double jitter, int seed, List<Event> events, Action<double, double> update)
    {
        double now = 0, menu = -1, longest = 0;
        int step = -1;
        var rng = new Random(seed);
        while (menu < 0 || now < menu + secondsAfterMenu)
        {
            double dt = Math.Max(0, 1 / 60.0 * (1 + jitter * (rng.NextDouble() * 2 - 1)));
            longest = Math.Max(longest, dt);
            now += dt;
            update(now, dt);
            if (host.Machine.NextStep != step)
            {
                step = host.Machine.NextStep;
                events.Add(new(now, $"step {step} {host.Machine.Status}"));
            }
            if (menu < 0 && host.Menu.Menu is { RandomCalls.Count: > 0 }) { menu = now; events.Add(new(now, "main menu (first random call)")); }
        }
        return longest;
    }

    private static ProgramHost Program(string dosDir) => new(dosDir, new RecordedClock([0x1234]), new NoSaveFile());

    /// <summary>
    /// The port for <paramref name="secondsAfterMenu"/> after the main menu, its sound played in the caller's thread: the tick-stamped
    /// writes rendered at their ticks.
    /// </summary>
    public static Run Port(string dosDir, double secondsAfterMenu)
    {
        var host = Program(dosDir);
        var sound = (HostSound)host.SoundHost;
        var clock = new HostClock();
        var timer = new TimerTicks();
        var writes = new List<OplWrite>();
        var events = new List<Event>();
        sound.Written += writes.Add;
        int commands = 0;
        long tick = 0;
        Updates(host, secondsAfterMenu, 0, 1, events, (now, dt) =>
        {
            var (ticks, frames) = clock.Advance(TimeSpan.FromSeconds(dt));
            for (int i = 0; i < ticks; i++) sound.Tick(++tick, timer.Tick());
            if (frames > 0) host.Frame(HostGame.TargetFrame(clock), []);
            for (; commands < sound.Executed.Count; commands++)
            {
                var c = sound.Executed[commands];
                if (c is { Kind: SoundCommandKind.Driver, Function: 0x10 or 0x12 }) continue;
                events.Add(new(now, $"tick {tick} {c}"));
            }
        });
        return new Run("port", OplRenderer.Render(writes, OplClock.TimerTick, SampleRate, origin: 0, tailSeconds: 0), events, writes, OplClock.TimerTick);
    }

    /// <summary>
    /// The same program as the window host runs it: updates of 1/60 s, jittered by <paramref name="jitter"/> · random, the audio thread
    /// woken every 5 ms and up to 15 ms late (docs/analyse/AUDIOTHREAD.md §2). Returns what the simulated device played.
    /// </summary>
    public static Run Host(string dosDir, double secondsAfterMenu, double jitter = 0, int seed = 1)
    {
        var host = Program(dosDir);
        var device = new SimulatedDevice(SampleRate);
        var time = new AudioThreadProbe.ManualTime();
        AudioThreadProbe.Simulation? simulation = null;
        var writes = new List<OplWrite>();
        var events = new List<Event>();
        ((HostSound)host.SoundHost).Written += writes.Add;
        using var loop = new HostLoop(host, time, () => device, TextWriter.Null,
            start: thread => simulation = new(thread, s => device.PlayTo((long)(s * SampleRate)), time, 0.005, 0.015, seed));
        loop.Load();
        double end = 0;
        double longest = Updates(host, secondsAfterMenu, jitter, seed, events, (now, dt) =>
        {
            simulation!.Until(end = now);
            loop.Update(TimeSpan.FromSeconds(dt), []);
        });
        var state = loop.Audio!.State;
        events.Add(new(end, $"host: underruns {device.Underruns} ({device.UnderrunSamples} samples), late instructions {state.Late}, " +
                            $"shift {state.Shift} ticks, longest update {longest * 1000:F1} ms"));
        return new Run("host", [.. device.Played], events, writes, OplClock.TimerTick);
    }

    /// <summary>
    /// The writes of <paramref name="run"/> (timer ticks) rendered with <paramref name="spacing"/> PIT clocks between the writes of
    /// one tick, as the original's driver and effect machine space them by their I/O waits (about 35 µs in the RefEmu), instead
    /// of all on the tick's sample; the last write of a tick stays inside the tick. The counter-check of part 1 (before
    /// OplStream gave the chip one write per sample, the unspaced render lost the strokes; since then both sound alike).
    /// </summary>
    public static Run Spaced(Run run, int spacing = 42)
    {
        var spaced = new List<OplWrite>(run.Writes.Count);
        long last = -1;
        int k = 0;
        foreach (var w in run.Writes)
        {
            k = w.Tick == last ? k + 1 : 0;
            last = w.Tick;
            spaced.Add(new OplWrite(w.Tick * 0x4000 + Math.Min(k * spacing, 0x3FFF), w.Register, w.Value));
        }
        var samples = OplRenderer.Render(spaced, OplClock.Pit, SampleRate, origin: 0, tailSeconds: 0);
        return new Run(run.Name + "-gestaffelt", samples, run.Events, spaced, OplClock.Pit);
    }

    /// <summary>
    /// Key-on retriggers inside one timer tick that the chip cannot see when all writes of the tick land on one sample: per key
    /// (melodic channel 0–8 via B0h–B8h bit 5, rhythm BD/SD/TT/CY/HH via BDh bits 4–0) the ticks in which the key goes off
    /// and on again and ends where it began (no net change, so ymfm's per-sample key state sees no edge), and all ticks with
    /// an off-to-on change inside the tick.
    /// </summary>
    public static SortedDictionary<string, (int Retriggers, int Lost)> LostRetriggers(IEnumerable<OplWrite> writes)
    {
        var result = new SortedDictionary<string, (int Retriggers, int Lost)>();
        var state = new Dictionary<string, int>();
        foreach (var tick in writes.GroupBy(w => w.Tick))
        {
            var seen = new Dictionary<string, List<int>>();
            foreach (var w in tick)
            {
                IEnumerable<(string Key, int On)> keys = w.Register switch
                {
                    >= 0xB0 and <= 0xB8 => [($"ch{w.Register - 0xB0}", (w.Value >> 5) & 1)],
                    0xBD => [("BD", (w.Value >> 4) & 1), ("SD", (w.Value >> 3) & 1), ("TT", (w.Value >> 2) & 1),
                        ("CY", (w.Value >> 1) & 1), ("HH", w.Value & 1)],
                    _ => [],
                };
                foreach (var (key, on) in keys)
                {
                    if (!seen.TryGetValue(key, out var list)) seen[key] = list = [state.GetValueOrDefault(key)];
                    list.Add(on);
                    state[key] = on;
                }
            }
            foreach (var (key, seq) in seen)
            {
                bool retrigger = false;
                for (int i = 1; i + 1 < seq.Count; i++) if (seq[i] == 0 && seq[i + 1] == 1) retrigger = true;
                if (!retrigger) continue;
                var (r, l) = result.GetValueOrDefault(key);
                result[key] = (r + 1, l + (seq[0] == seq[^1] ? 1 : 0));
            }
        }
        return result;
    }

    private sealed class NoSaveFile : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;

        public bool SaveGame(Dgroup state) => false;

        public bool CalibrationFailed(int stick, int step) => false;
    }
}

/// <summary>Probe only when TON_PROBE_OUT names an output directory (local diagnosis, not part of the CI run).</summary>
public sealed class ToneProbeFactAttribute : FactAttribute
{
    public ToneProbeFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TON_PROBE_OUT"))) Skip = "TON_PROBE_OUT not set (local sound probe)";
        else Skip = TestGameData.SkipReason;
    }
}

public class ToneProbeRuns
{
    private static string Out => Environment.GetEnvironmentVariable("TON_PROBE_OUT")!;

    private static double Seconds => double.TryParse(Environment.GetEnvironmentVariable("TON_PROBE_SECONDS"),
        CultureInfo.InvariantCulture, out var s) ? s : 110;

    [ToneProbeFact]
    public void RefEmu_from_start_to_the_menu() => ToneProbe.RefEmu(TestGameData.DosDir, Seconds).Save(Out);

    [ToneProbeFact]
    public void Port_and_host_from_start_to_the_menu()
    {
        var port = ToneProbe.Port(TestGameData.DosDir, Seconds);
        port.Save(Out);
        ToneProbe.Host(TestGameData.DosDir, Seconds).Save(Out);
        ToneProbe.Spaced(port).Save(Out);
        using var w = File.CreateText(Path.Combine(Out, "port-retrigger.txt"));
        w.WriteLine("# key: retriggers inside one tick, of these lost on one sample (no net change)");
        foreach (var (key, (r, l)) in ToneProbe.LostRetriggers(port.Writes)) w.WriteLine($"{key} {r} {l}");
        // host updates with jitter (TON_PROBE_JITTER = fraction of 1/60 s, e.g. 3 for 0–67 ms)
        if (double.TryParse(Environment.GetEnvironmentVariable("TON_PROBE_JITTER"), CultureInfo.InvariantCulture, out var jitter))
            (ToneProbe.Host(TestGameData.DosDir, Seconds, jitter) with { Name = "host-jitter" }).Save(Out);
    }
}
