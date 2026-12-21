using System.Globalization;
using Traders.App;
using Traders.App.Audio;
using Traders.App.Rendering;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Core;
using Traders.Core.Phases;

namespace Traders.Tests.Audio;

/// <summary>
/// Picture-to-sound offset of the host (fix ton-latenz, #447): the port as <see cref="HostGame"/> drives it – host updates of
/// a fixed or jittered length, the program's frames, its sound through <see cref="HostAudio"/> into a
/// <see cref="SimulatedSdlDevice"/> on the same wall clock – with the key sequence of the Windows final check
/// (<c>tools/dosbox/folgen/windows-abschluss.txt</c>: F6, F1, ENTER, ENTER at 30–36 s; week 0 with robot shop and Fat Mike).
/// For every key-on of the effect machine it gives the chain picture → sound: the model's offset (effect tick against the
/// display frame of the last picture change), the wall time of the update that made the write, the write's sample position in
/// the stream, the fill of SDL's queue and the wall time at which the sample is heard; for every picture change the wall time
/// and the 6-bit picture (for the hash of <c>tools/dosbox/bildfolge.py</c>). Diagnosis only.
/// </summary>
public static class SoundLatencyProbe
{
    public const int Rate = HostAudio.DefaultSampleRate;

    public sealed record KeyOn(long Tick, double ModelSeconds, long ModelFrame, double ChangeModelSeconds, double ChangeWall,
        double Wall, long Target, long Rendered, int Queued, double Heard);

    public sealed record Result(List<string> Shifts, List<KeyOn> KeyOns, List<(double Wall, long ModelFrame, double ModelSeconds)> Changes,
        int Underruns, int Anchorings, int Corrections, int MinQueued, int MaxQueued, int MinQueuedAfter, int MaxQueuedAfter, long Updates);

    /// <summary>Picture interior as bildfolge.py hashes it: 6-bit RGB, 4 pixels border off, rows 4–195, columns 4–315.</summary>
    public static byte[] Interior(ProgramHost host)
    {
        const int border = 4, w = FramePresenter.Width, h = FramePresenter.Height;
        var rgb = new byte[(w - 2 * border) * (h - 2 * border) * 3];
        var dac = host.ShownDac;
        int j = 0;
        for (int y = border; y < h - border; y++)
            for (int x = border; x < w - border; x++)
            {
                int c = host.ShownVram.Pixel(host.ShownDisplayStart, x, y);
                rgb[j++] = (byte)(dac[3 * c] & 0x3F);
                rgb[j++] = (byte)(dac[3 * c + 1] & 0x3F);
                rgb[j++] = (byte)(dac[3 * c + 2] & 0x3F);
            }
        return rgb;
    }

    /// <param name="computingTime">Host with the original's computing time (default of the window host).</param>
    /// <param name="seconds">Wall time of the run.</param>
    /// <param name="update">Host update length in seconds (vsync: 1/60).</param>
    /// <param name="jitter">Extra length of an update, uniform in [0, jitter] s (seeded).</param>
    /// <param name="device">Sound device (default: <see cref="SimulatedSdlDevice"/> with 256-sample periods; #465: bursts).</param>
    /// <param name="soundLog">Receives the lines of <see cref="SoundLog"/> (10 s) when given.</param>
    /// <param name="updates">Update length in seconds by update number instead of <paramref name="update"/>.</param>
    /// <param name="pictures">Called with wall time and interior of every picture change from <paramref name="picturesFrom"/> s on.</param>
    public static Result Run(bool computingTime, double seconds, double update = 1.0 / 60, double jitter = 0,
        Action<double, byte[]>? pictures = null, double picturesFrom = double.MaxValue, int seed = 447,
        Func<long, double>? stall = null, bool hostTime = true, SimulatedSdlDevice? device = null, TextWriter? soundLog = null,
        Func<long, double>? updates = null)
    {
        var args = HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime]);
        var host = args.CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]));
        var sound = (HostSound)host.SoundHost;
        device ??= new SimulatedSdlDevice(Rate);
        using var audio = new HostAudio(device);
        var log = soundLog is null ? null : new SoundLog(soundLog, TimeSpan.FromSeconds(10));
        var shifts = new List<string>();
        double wall = 0;
        sound.Written += w =>
        {
            var sc = audio.Scheduler!;
            int a = sc.Anchorings, c = sc.Corrections;
            long playing = sc.Rendered - device.QueuedSamples;
            audio.Write(w.Tick, w.Register, w.Value);
            if (sc.Anchorings != a || sc.Corrections != c)
                shifts.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{(sc.Anchorings != a ? "anchor" : "correct")} wall {wall:F4} tick_s {w.Tick / HostClock.TimerHz:F4} lead {sc.LastTarget - playing} rendered-playing {sc.Rendered - playing}"));
        };
        var clock = new HostClock();
        var timer = new TimerTicks();
        long tick = 0;
        var pending = new List<(long Tick, double Wall, long Target, long Rendered, int Queued)>();
        sound.Effects.WrittenAt += w =>
        {
            if (w.Register is >= 0xB0 and <= 0xB8 && (w.Value & 0x20) != 0)
                pending.Add((w.Tick, wall, audio.Scheduler!.LastTarget, audio.Scheduler.Rendered, device.QueuedSamples));
        };
        // keys of windows-abschluss.txt (TASTE <key> 100 …): F6, F1, ENTER, ENTER
        var keys = new (double At, byte Code)[] { (30, 0x40), (32, 0x3B), (34, 0x1C), (36, 0x1C) };
        var held = new HashSet<byte>();
        var changes = new List<(double Wall, long ModelFrame, double ModelSeconds)>();
        var keyOns = new List<KeyOn>();
        var random = new Random(seed);
        byte[]? previous = null;
        int minQ = int.MaxValue, maxQ = 0, minA = int.MaxValue, maxA = 0;
        long count = 0;
        long ModelFrame() => host.Time?.VideoFrame ?? host.LastFrame;
        while (wall < seconds && host.Machine.Status != ProgramStatus.Ended)
        {
            double step = (updates?.Invoke(count) ?? update) + jitter * random.NextDouble() + (stall?.Invoke(count) ?? 0);
            wall += step;
            device.Advance(wall);
            var (ticks, frames) = clock.Advance(TimeSpan.FromSeconds(step));
            if (hostTime) audio.SetHostTime(clock.Clocks);
            if (!host.TicksSound)
                for (int i = 0; i < ticks; i++) sound.Tick(++tick, timer.Tick());
            held.Clear();
            foreach (var (at, code) in keys)
                if (wall >= at && wall < at + 0.1) held.Add(code);
            if (frames > 0) host.Frame(HostGame.TargetFrame(clock), held);
            int before = device.QueuedSamples;
            audio.Update(TimeSpan.FromSeconds(step));
            log?.Update(TimeSpan.FromSeconds(step), audio);
            count++;
            if (count > 10)
            {
                minQ = Math.Min(minQ, before);
                maxQ = Math.Max(maxQ, before);
                minA = Math.Min(minA, device.QueuedSamples);
                maxA = Math.Max(maxA, device.QueuedSamples);
            }
            var picture = Interior(host);
            if (previous is null || !previous.AsSpan().SequenceEqual(picture))
            {
                long f = ModelFrame();
                changes.Add((wall, f, f / 70.0));
                if (wall >= picturesFrom) pictures?.Invoke(wall, picture);
            }
            previous = picture;
            foreach (var p in pending)
            {
                double model = p.Tick / HostClock.TimerHz;
                var last = changes.LastOrDefault(c => c.ModelSeconds <= model);
                keyOns.Add(new KeyOn(p.Tick, model, ModelFrame(), last.ModelSeconds, last.Wall, p.Wall, p.Target, p.Rendered,
                    p.Queued, double.NaN));
            }
            pending.Clear();
        }
        int underruns = device.Underruns;
        device.Advance(wall + 0.2); // the queued rest is pulled (the gaps after the end do not count)
        for (int i = 0; i < keyOns.Count; i++) keyOns[i] = keyOns[i] with { Heard = device.HeardAt(keyOns[i].Target) };
        var s = audio.Scheduler!;
        return new Result(shifts, keyOns, changes, underruns, s.Anchorings, s.Corrections, minQ, maxQ, minA, maxA, count);
    }

    public static string Report(Result r)
    {
        var ci = CultureInfo.InvariantCulture;
        var w = new StringWriter(ci);
        w.WriteLine($"# updates {r.Updates}, underruns {r.Underruns}, anchorings {r.Anchorings}, corrections {r.Corrections}, " +
                    $"queued before update {r.MinQueued}..{r.MaxQueued}, after {r.MinQueuedAfter}..{r.MaxQueuedAfter} samples");
        foreach (var x in r.Shifts) w.WriteLine("# " + x);
        w.WriteLine("# tick model_s change_model_s change_wall_s write_wall_s target rendered queued heard_s " +
                    "model_ms host_ms(heard-wall_of_change-model) picture_to_sound_ms tick_to_heard_ms");
        foreach (var k in r.KeyOns)
        {
            double model = (k.ModelSeconds - k.ChangeModelSeconds) * 1000, total = (k.Heard - k.ChangeWall) * 1000;
            w.WriteLine(string.Create(ci,
                $"{k.Tick} {k.ModelSeconds:F4} {k.ChangeModelSeconds:F4} {k.ChangeWall:F4} {k.Wall:F4} {k.Target} {k.Rendered} {k.Queued} {k.Heard:F4} {model:F1} {total - model:F1} {total:F1} {(k.Heard - k.ModelSeconds) * 1000:F1}"));
        }
        return w.ToString();
    }
}

/// <summary>Runs the probe when TON_LATENZ_OUT names a folder (not in CI): report and picture changes for the hashes.</summary>
public sealed class SoundLatencyProbeFactAttribute : TheoryAttribute
{
    public SoundLatencyProbeFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TON_LATENZ_OUT"))) Skip = "TON_LATENZ_OUT not set (local sound probe)";
        else Skip = TestGameData.SkipReason;
    }
}

public class SoundLatencyProbeRuns
{
    [SoundLatencyProbeFact]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Windows_final_check_week_0(bool computingTime, bool stalls)
    {
        string dir = Environment.GetEnvironmentVariable("TON_LATENZ_OUT")!;
        Directory.CreateDirectory(dir);
        string name = (computingTime ? "port" : "port-ohne") + (stalls ? "-stau" : "");
        double seconds = double.Parse(Environment.GetEnvironmentVariable("TON_LATENZ_SEKUNDEN") ?? "200", CultureInfo.InvariantCulture);
        using var bin = File.Create(Path.Combine(dir, name + "-bilder.bin"));
        using var idx = File.CreateText(Path.Combine(dir, name + "-bilder.txt"));
        var r = SoundLatencyProbe.Run(computingTime, seconds, pictures: (wall, rgb) =>
        {
            idx.WriteLine(wall.ToString("F4", CultureInfo.InvariantCulture));
            bin.Write(rgb);
        }, picturesFrom: 60, stall: stalls ? Stall : null);
        File.WriteAllText(Path.Combine(dir, name + "-latenz.txt"), SoundLatencyProbe.Report(r));
    }

    /// <summary>
    /// Host stalls as on a real start and a busy PC: the first update after the window opens 0.25 s (MonoGame's first frame:
    /// window, GL context, JIT), then every 1200th update (20 s) one of 60 ms (another program, a long frame).
    /// </summary>
    public static double Stall(long update) => update == 0 ? 0.25 : update % 1200 == 600 ? 0.06 : 0;
}
