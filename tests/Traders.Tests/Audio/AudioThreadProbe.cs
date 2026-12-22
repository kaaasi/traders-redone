using System.Globalization;
using Traders.App;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;

namespace Traders.Tests.Audio;

/// <summary>
/// Probe for the audio thread (#475, spur umbau/audiothread part 1): the port's first two minutes (intro, menu, week 0 with the
/// robot shop; keys of <see cref="SoundLatencyProbe"/>, computing time on) are recorded once – every timer tick, sound instruction and
/// OPL write with the display frame it belongs to – and then played over a simulated window whose updates now and then work 20–100 ms:
/// (a) <see cref="Today"/>: <see cref="HostAudio"/> filled by the game's thread after the work, as <see cref="HostGame"/> does it,
/// (b) <see cref="Thread"/>: the same instructions to the host's <see cref="AudioThread"/>, woken on the simulated clock.
/// Results and assumptions: docs/analyse/AUDIOTHREAD.md. Diagnosis only (<see cref="AudioThreadProbeRuns"/>).
/// </summary>
internal static class AudioThreadProbe
{
    public const int Rate = HostAudio.DefaultSampleRate, Chunk = SdlPcmOutput.RequestedDeviceSamples, WasapiPeriod = 441;

    /// <summary>One entry of the game: a tick (Command null) or an instruction given after tick <paramref name="Tick"/>.</summary>
    public readonly record struct Entry(long Frame, long Tick, SoundCommand? Command, string? File);

    /// <summary>A key-on (rising edge) of the OPL writes: tick, channel (0–8, drums 9–13), of the music or of an effect.</summary>
    public readonly record struct Note(long Tick, int Channel, bool Music);

    public readonly record struct Write(long Frame, OplWrite Opl, bool Music);

    public sealed record Trace(List<Entry> Entries, List<Write> Writes, List<Note> Notes);

    /// <summary>Finds the key-ons in a sequence of writes.</summary>
    public sealed class KeyOns
    {
        private readonly byte[] _keys = new byte[9];
        private byte _drums;

        public IEnumerable<int> Of(byte register, byte value)
        {
            if (register is >= 0xB0 and <= 0xB8)
            {
                int c = register - 0xB0;
                bool on = (value & 0x20) != 0 && _keys[c] == 0;
                _keys[c] = (byte)(value & 0x20);
                if (on) yield return c;
            }
            else if (register == 0xBD)
            {
                int now = (value & 0x20) != 0 ? value & 0x1F : 0, on = now & ~_drums;
                _drums = (byte)now;
                for (int i = 0; i < 5; i++)
                    if ((on >> i & 1) != 0) yield return 9 + i;
            }
        }
    }

    private static string? FileName(Dgroup state, ushort segment, ushort offset)
    {
        if (segment != DgroupLayout.Segment) return null;
        int end = Array.IndexOf(state.Bytes, (byte)0, offset);
        return System.Text.Encoding.ASCII.GetString(state.Bytes, offset, end - offset);
    }

    private static void Watch(HostSound sound, Action<OplWrite, bool> written)
    {
        sound.Effects.WrittenAt += w => written(w, false);
        sound.Music!.WrittenAt += w => written(w, true);
    }

    public static Trace Record(double seconds)
    {
        var host = HostArguments.Parse([]).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]));
        var sound = (HostSound)host.SoundHost;
        var entries = new List<Entry>();
        var writes = new List<Write>();
        var notes = new List<Note>();
        var keyOns = new KeyOns();
        long frame = 0, tick = 0;
        int executed = 0;
        void Commands()
        {
            for (; executed < sound.Executed.Count; executed++)
            {
                var c = sound.Executed[executed];
                entries.Add(new(frame, tick, c, c is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Load }
                    ? FileName(host.Core, c.Bx, c.Cx) : null));
            }
        }
        var inner = host.Time!.TimerTick!;
        host.Time.TimerTick = () =>
        {
            Commands();
            tick++;
            entries.Add(new(frame, tick, null, null));
            return inner();
        };
        Watch(sound, (w, music) =>
        {
            writes.Add(new(frame, w, music));
            foreach (int c in keyOns.Of(w.Register, w.Value)) notes.Add(new(w.Tick, c, music));
        });
        var keys = new (double At, byte Code)[] { (30, 0x40), (32, 0x3B), (34, 0x1C), (36, 0x1C) };
        for (; frame < seconds * 70; frame++)
        {
            double t = frame / 70.0;
            host.Frame(frame, keys.Where(k => t >= k.At && t < k.At + 0.1).Select(k => k.Code).ToList());
            Commands();
        }
        return new Trace(entries, writes, notes);
    }

    /// <summary>The window: update n starts at a frame of the display and works for a while; the next one starts at the first
    /// frame after that. Usual work 1–3 ms.</summary>
    /// <param name="work">Length of a long update's work in s.</param>
    /// <param name="cluster">Long updates in a row.</param>
    /// <param name="interval">Time between two such groups in s.</param>
    public static IEnumerable<(double Start, double Work)> Updates(int hz, double work, int cluster, double interval, double seconds, int seed)
    {
        var random = new Random(seed);
        double start = 0, next = interval * 0.77;
        int left = 0;
        while (start < seconds)
        {
            if (start >= next)
            {
                left = cluster;
                next += interval;
            }
            double w = left-- > 0 ? work : 0.001 + 0.002 * random.NextDouble();
            yield return (start, w);
            start += Math.Max(1, Math.Ceiling(w * hz - 1e-9)) / hz;
        }
    }

    /// <summary>What was heard: gaps, tick → heard of the effects, distances of the notes against the game's ticks.</summary>
    /// <param name="Music">Distances of the music's notes off by more than 5 ms.</param>
    /// <param name="Effects">The same of the effects' notes.</param>
    public sealed record Result(int Underruns, double GapMs, double Median, double P99, double Max, int Music, double MusicMax,
        int Effects, double EffectsMax, int Notes, int Missing, long Late, long MostLate, long Sent);

    private const double WarmUp = 5;

    private static Result Measure(SimulatedSdlDevice device, double end, double gapBefore, List<Note> game, List<(Note Note, long Sample)> played,
        AudioThreadState? thread)
    {
        int underruns = device.UnderrunTimes.Count(t => t > WarmUp && t < end);
        double gap = device.GapSeconds - gapBefore;
        device.Advance(end + 0.2);
        var pairs = new List<(Note Note, double Model, double Heard)>();
        game = game.Where(n => n.Tick / HostClock.TimerHz < end - 0.5).ToList();
        var match = MatchByChannel(game, played);
        for (int i = 0; i < game.Count; i++)
        {
            double model = game[i].Tick / HostClock.TimerHz;
            if (model > WarmUp && match[i] >= 0) pairs.Add((game[i], model, device.HeardAt(played[match[i]].Sample)));
        }
        var delay = pairs.Where(p => !p.Note.Music).Select(p => (p.Heard - p.Model) * 1000).Order().ToList();
        List<double> Spacing(bool music) => pairs.Zip(pairs.Skip(1))
            .Where(p => p.First.Note.Music == music && p.Second.Note.Music == music && p.Second.Model - p.First.Model < 0.5)
            .Select(p => Math.Abs(p.Second.Heard - p.First.Heard - (p.Second.Model - p.First.Model)) * 1000).Order().ToList();
        List<double> music = Spacing(true), effects = Spacing(false);
        static double At(List<double> l, double q) => l.Count == 0 ? 0 : l[(int)Math.Min(l.Count - 1, q * l.Count)];
        return new(underruns, gap * 1000, At(delay, 0.5), At(delay, 0.99), At(delay, 1), music.Count(x => x > 5), At(music, 1),
            effects.Count(x => x > 5), At(effects, 1), pairs.Count, match.Count(m => m < 0), thread?.Late ?? 0, thread?.MostLate ?? 0, thread?.Instructions ?? 0);
    }

    /// <summary>
    /// <see cref="Match"/> for each channel on its own: an effect that comes late lets a note of an earlier one on another channel pass,
    /// which loses neither.
    /// </summary>
    private static int[] MatchByChannel(List<Note> game, List<(Note Note, long Sample)> played)
    {
        var match = new int[game.Count];
        foreach (var channel in Enumerable.Range(0, game.Count).GroupBy(i => (game[i].Music, game[i].Channel)))
        {
            List<int> from = [.. channel], to = [.. Enumerable.Range(0, played.Count).Where(j => (played[j].Note.Music, played[j].Note.Channel) == channel.Key)];
            var found = Match([.. from.Select(i => game[i])], [.. to.Select(j => played[j])]);
            for (int i = 0; i < from.Count; i++) match[from[i]] = found[i] < 0 ? -1 : to[found[i]];
        }
        return match;
    }

    /// <summary>
    /// The played note of every note of the game, −1 for none: the longest common sequence of source and channel (a late stop may
    /// let a note of the music through, a piece started in another sub-tick leaves its first row out), no note much before its tick.
    /// </summary>
    private static int[] Match(List<Note> game, List<(Note Note, long Sample)> played)
    {
        const int band = 60;
        int width = 2 * band + 1;
        var length = new int[game.Count + 1, width + 1];
        bool Same(int i, int j) => played[j].Note.Tick - game[i].Tick is > -5 and < 40 && game[i].Music == played[j].Note.Music && game[i].Channel == played[j].Note.Channel;
        // length[i, j − i + band]: longest common sequence of the notes from i and j on
        int Length(int i, int j) => i >= game.Count || j >= played.Count || Math.Abs(j - i) > band ? 0 : length[i, j - i + band];
        for (int i = game.Count - 1; i >= 0; i--)
            for (int j = Math.Min(played.Count - 1, i + band); j >= Math.Max(0, i - band); j--)
                length[i, j - i + band] = Math.Max(Same(i, j) ? 1 + Length(i + 1, j + 1) : 0, Math.Max(Length(i + 1, j), Length(i, j + 1)));
        var match = new int[game.Count];
        Array.Fill(match, -1);
        for (int i = 0, j = 0; i < game.Count && j < played.Count;)
            if (Same(i, j) && Length(i, j) == 1 + Length(i + 1, j + 1)) match[i++] = j++;
            else if (Length(i + 1, j) >= Length(i, j + 1)) i++;
            else j++;
        return match;
    }

    public static SimulatedSdlDevice Device(bool bursts, int seed) =>
        bursts ? new(Rate, Chunk, WasapiPeriod, 0.003, seed) : new(Rate, Chunk);

    /// <summary>Today's output: the writes of the update's ticks and the top-up come from the game's thread after its work.</summary>
    public static Result Today(Trace trace, SimulatedSdlDevice device, IEnumerable<(double Start, double Work)> updates)
    {
        using var audio = new HostAudio(device);
        var clock = new HostClock();
        var played = new List<(Note, long)>();
        var keyOns = new KeyOns();
        double previous = 0, previousTopUp = 0, end = 0, gapBefore = 0;
        int next = 0;
        foreach (var (start, work) in updates)
        {
            clock.Advance(TimeSpan.FromSeconds(start - previous));
            previous = start;
            audio.SetHostTime(clock.Clocks);
            end = start + work;
            if (start < WarmUp) gapBefore = device.GapSeconds;
            device.Advance(end);
            for (; next < trace.Writes.Count && trace.Writes[next].Frame <= HostGame.TargetFrame(clock); next++)
            {
                var (_, w, music) = trace.Writes[next];
                audio.Write(w.Tick, w.Register, w.Value);
                foreach (int c in keyOns.Of(w.Register, w.Value)) played.Add((new(w.Tick, c, music), audio.Scheduler!.LastTarget));
            }
            // the time between the top-ups, as TopUpTimer gives it (PR #473)
            audio.Update(TimeSpan.FromSeconds(end - previousTopUp));
            previousTopUp = end;
        }
        return Measure(device, end, gapBefore, trace.Notes, played, null);
    }

    /// <summary>A clock set by the simulation, in seconds.</summary>
    public sealed class ManualTime : TimeProvider
    {
        public double Seconds { get; set; }
        public override long TimestampFrequency => 1_000_000_000;
        public override long GetTimestamp() => (long)Math.Round(Seconds * TimestampFrequency);
    }

    /// <summary>
    /// The audio thread of the host on a simulated clock: wakes <paramref name="wait"/> s after its last wake-up and up to
    /// <paramref name="jitter"/> s late. Messages arrive between the wake-ups (<see cref="Until"/>, then into the queue).
    /// </summary>
    public sealed class Simulation(AudioThread thread, SimulatedSdlDevice device, ManualTime time, double wait, double jitter, int seed)
    {
        private readonly Random _random = new(seed);
        private double _wake;

        /// <summary>Runs device and thread up to <paramref name="seconds"/>.</summary>
        public void Until(double seconds)
        {
            for (; _wake <= seconds; _wake += wait + jitter * _random.NextDouble())
            {
                time.Seconds = _wake;
                device.Advance(_wake);
                thread.Wake();
                if (thread.State.Error is { } error) throw new InvalidOperationException(error);
            }
            time.Seconds = seconds;
        }

        /// <summary>The thread stands until <paramref name="seconds"/>, the device runs on.</summary>
        public void Stand(double seconds)
        {
            time.Seconds = _wake = seconds;
            device.Advance(seconds);
        }
    }

    /// <summary>
    /// The audio thread: wakes <paramref name="wait"/> s after its last wake-up and up to <paramref name="jitter"/> s late; the game's
    /// time mark arrives at the start of an update, its instructions when the update's work is done. <paramref name="writes"/>
    /// receives the OPL writes.
    /// </summary>
    public static Result Thread(Trace trace, SimulatedSdlDevice device, IEnumerable<(double Start, double Work)> updates,
        double wait, double jitter, int seed, List<OplWrite>? writes = null, Action<AudioThreadState>? state = null)
    {
        var sound = HostSound.ForDirectory(TestGameData.DosDir, (_, _) => null);
        var played = new List<(Note, long)>();
        var keyOns = new KeyOns();
        AudioThread? thread = null;
        Watch(sound, (w, music) =>
        {
            writes?.Add(w);
            foreach (int c in keyOns.Of(w.Register, w.Value)) played.Add((new(w.Tick - thread!.State.Shift, c, music), thread.Rendered));
        });
        var time = new ManualTime();
        var (player, instructions) = sound.HandOver();
        thread = new AudioThread(player, instructions, device, time);
        var simulation = new Simulation(thread, device, time, wait, jitter, seed);
        var clock = new HostClock();
        double previous = 0, end = 0, gapBefore = 0;
        int next = 0;
        foreach (var (start, work) in updates)
        {
            clock.Advance(TimeSpan.FromSeconds(start - previous));
            previous = start;
            end = start + work;
            if (start < WarmUp) gapBefore = device.GapSeconds;
            simulation.Until(start);
            instructions.Enqueue(SoundInstruction.Mark(new(clock.Clocks, time.GetTimestamp())));
            simulation.Until(end);
            for (; next < trace.Entries.Count && trace.Entries[next].Frame <= HostGame.TargetFrame(clock); next++)
                if (trace.Entries[next] is { Command: { } command } e) instructions.Enqueue(new(e.Tick, command, e.File));
            state?.Invoke(thread.State);
        }
        return Measure(device, end, gapBefore, trace.Notes, played, thread.State);
    }
}

/// <summary>Runs the probe when TON_THREAD_OUT names a folder (not in CI).</summary>
public sealed class AudioThreadProbeFactAttribute : FactAttribute
{
    public AudioThreadProbeFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TON_THREAD_OUT"))) Skip = "TON_THREAD_OUT not set (local sound probe)";
        else Skip = TestGameData.SkipReason;
    }
}

public class AudioThreadProbeRuns
{
    [AudioThreadProbeFact]
    public void Work_in_the_update_today_and_with_an_audio_thread()
    {
        string dir = Environment.GetEnvironmentVariable("TON_THREAD_OUT")!;
        Directory.CreateDirectory(dir);
        string Env(string name, string value) => Environment.GetEnvironmentVariable(name) ?? value;
        double seconds = double.Parse(Env("TON_THREAD_SEKUNDEN", "120"), CultureInfo.InvariantCulture);
        double wait = double.Parse(Env("TON_THREAD_WARTEN", "0.005"), CultureInfo.InvariantCulture);
        double jitter = double.Parse(Env("TON_THREAD_WECKER", "0.015"), CultureInfo.InvariantCulture);
        int seeds = int.Parse(Env("TON_THREAD_LAEUFE", "3"), CultureInfo.InvariantCulture);
        double interval = double.Parse(Env("TON_THREAD_INTERVALL", "5"), CultureInfo.InvariantCulture);
        bool today = Env("TON_THREAD_HEUTE", "1") == "1";
        var trace = AudioThreadProbe.Record(seconds);
        var c = CultureInfo.InvariantCulture;
        using var w = File.CreateText(Path.Combine(dir, Env("TON_THREAD_NAME", "probe") + ".txt"));
        // how late the game hands its instructions over by itself (display frame against tick, without update length and work)
        var own = trace.Entries.Where(e => e.Command is not null)
            .Select(e => ((e.Frame + 1) / 70.0 - e.Tick / HostClock.TimerHz) * 1000).Order().ToList();
        w.WriteLine(string.Create(c, $"# instructions {own.Count}: frame end - tick min {own[0]:F1}, median {own[own.Count / 2]:F1}, p90 {own[own.Count * 9 / 10]:F1}, max {own[^1]:F1} ms; notes {trace.Notes.Count}; wait {wait * 1000} ms, wake-up up to {jitter * 1000} ms late"));
        w.WriteLine("system;device;hz;work_ms;pattern;underruns;gap_ms;delay_median;delay_p99;delay_max;music_over_5ms;music_max;effects_over_5ms;effects_max;notes;missing;late;most_late_ticks;sent");
        foreach (bool bursts in new[] { false, true })
            foreach (int hz in new[] { 60, 120 })
                foreach (int ms in new[] { 0, 20, 30, 36, 45, 66, 100 })
                    foreach (var (pattern, cluster) in ms == 0 ? [("ruhig", 0)] : new[] { ("selten", 1), ("gehaeuft", 5) })
                        foreach (bool thread in today ? [false, true] : new[] { true })
                        {
                            var all = Enumerable.Range(0, seeds).AsParallel().Select(seed =>
                            {
                                var device = AudioThreadProbe.Device(bursts, 465 + seed);
                                var updates = AudioThreadProbe.Updates(hz, ms / 1000.0, cluster, interval, seconds, seed);
                                return thread ? AudioThreadProbe.Thread(trace, device, updates, wait, jitter, seed)
                                    : AudioThreadProbe.Today(trace, device, updates);
                            }).ToList();
                            w.WriteLine(string.Create(c, $"{(thread ? "thread" : "heute")};{(bursts ? "schub" : "gleich")};{hz};{ms};{pattern};{all.Sum(r => r.Underruns)};{all.Sum(r => r.GapMs):F0};{all.Average(r => r.Median):F1};{all.Max(r => r.P99):F1};{all.Max(r => r.Max):F1};{all.Sum(r => r.Music)};{all.Max(r => r.MusicMax):F1};{all.Sum(r => r.Effects)};{all.Max(r => r.EffectsMax):F1};{all.Sum(r => r.Notes)};{all.Sum(r => r.Missing)};{all.Sum(r => r.Late)};{all.Max(r => r.MostLate)};{all.Sum(r => r.Sent)}"));
                            w.Flush();
                        }
    }
}
