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
/// Picture-to-sound offset of the host (fix ton-latenz, #447): the port as <see cref="HostGame"/> drives it – <see cref="HostLoop"/>
/// with updates of given lengths, its <see cref="AudioThread"/> woken on the same simulated wall clock and filling a
/// <see cref="SimulatedSdlDevice"/> – with the key sequence of the Windows final check
/// (<c>tools/dosbox/folgen/windows-abschluss.txt</c>: F6, F1, ENTER, ENTER at 30–36 s; week 0 with robot shop and Fat Mike).
/// For every key-on of the effect machine it gives the chain picture → sound: the model's offset (effect tick against the
/// display frame of the last picture change), the wall time of the wake-up that made the write, the write's sample position in
/// the stream, the fill of SDL's queue and the wall time at which the sample is heard; for every picture change the wall time
/// and the 6-bit picture (for the hash of <c>tools/dosbox/bildfolge.py</c>). Diagnosis only.
/// </summary>
public static class SoundLatencyProbe
{
    public sealed record KeyOn(long Tick, double ModelSeconds, double ChangeModelSeconds, double ChangeWall, double Wall, long Target, int Queued,
        double Heard);

    public sealed record Result(List<KeyOn> KeyOns, List<(double Wall, double ModelSeconds)> Changes, int Underruns, AudioThreadState Sound, long Updates);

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
    /// <param name="updates">Update length in seconds by update number (default: 1/60, vsync).</param>
    /// <param name="device">Sound device (default: <see cref="SimulatedSdlDevice"/> with 256-sample periods; #465: bursts).</param>
    /// <param name="wakeUp">How late the audio thread wakes at most, in seconds (docs/analyse/AUDIOTHREAD.md §2).</param>
    /// <param name="soundLog">Receives the lines of <see cref="SoundLog"/> (10 s) when given.</param>
    /// <param name="pictures">Called with wall time and interior of every picture change from <paramref name="picturesFrom"/> s on.</param>
    public static Result Run(bool computingTime, double seconds, Func<long, double>? updates = null, SimulatedSdlDevice? device = null,
        double wakeUp = 0.015, TextWriter? soundLog = null, Action<double, byte[]>? pictures = null, double picturesFrom = double.MaxValue)
    {
        var host = HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime])
            .CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]));
        device ??= new SimulatedSdlDevice(SdlPcmOutput.DefaultSampleRate);
        var time = new AudioThreadProbe.ManualTime();
        AudioThreadProbe.Simulation? simulation = null;
        using var loop = new HostLoop(host, time, () => device, TextWriter.Null, soundLog is null ? null : new SoundLog(soundLog, TimeSpan.FromSeconds(10)),
            thread => simulation = new(thread, device.Advance, time, 0.005, wakeUp, 447));
        var made = new List<(long Tick, double Wall, long Target, int Queued)>();
        ((HostSound)host.SoundHost).Effects.WrittenAt += w =>
        {
            if (w.Register is >= 0xB0 and <= 0xB8 && (w.Value & 0x20) != 0)
                made.Add((w.Tick - loop.Audio!.State.Shift, time.Seconds, loop.Audio.Rendered, device.QueuedSamples));
        };
        loop.Load();
        // keys of windows-abschluss.txt (TASTE <key> 100 …): F6, F1, ENTER, ENTER
        var keys = new (double At, byte Code)[] { (30, 0x40), (32, 0x3B), (34, 0x1C), (36, 0x1C) };
        var changes = new List<(double Wall, double ModelSeconds)>();
        byte[]? previous = null;
        double wall = 0;
        long count = 0;
        while (wall < seconds && host.Machine.Status != ProgramStatus.Ended)
        {
            double step = updates?.Invoke(count) ?? 1.0 / 60;
            count++;
            wall += step;
            simulation!.Until(wall);
            loop.Update(TimeSpan.FromSeconds(step), [.. keys.Where(k => wall >= k.At && wall < k.At + 0.1).Select(k => k.Code)]);
            var picture = Interior(host);
            if (previous is null || !previous.AsSpan().SequenceEqual(picture))
            {
                changes.Add((wall, (host.Time?.VideoFrame ?? host.LastFrame) / 70.0));
                if (wall >= picturesFrom) pictures?.Invoke(wall, picture);
            }
            previous = picture;
        }
        int underruns = device.Underruns;
        device.Advance(wall + 0.2); // the queued rest is pulled (the gaps after the end do not count)
        var keyOns = made.Select(k =>
        {
            double model = k.Tick / HostClock.TimerHz;
            var last = changes.LastOrDefault(c => c.ModelSeconds <= model);
            return new KeyOn(k.Tick, model, last.ModelSeconds, last.Wall, k.Wall, k.Target, k.Queued, device.HeardAt(k.Target));
        }).ToList();
        return new Result(keyOns, changes, underruns, loop.Audio!.State, count);
    }

    public static string Report(Result r)
    {
        var ci = CultureInfo.InvariantCulture;
        var w = new StringWriter(ci);
        w.WriteLine(string.Create(ci, $"# updates {r.Updates}, underruns {r.Underruns}, {r.Sound}"));
        w.WriteLine("# tick model_s change_model_s change_wall_s write_wall_s target queued heard_s " +
                    "model_ms host_ms(heard-wall_of_change-model) picture_to_sound_ms tick_to_heard_ms");
        foreach (var k in r.KeyOns)
        {
            double model = (k.ModelSeconds - k.ChangeModelSeconds) * 1000, total = (k.Heard - k.ChangeWall) * 1000;
            w.WriteLine(string.Create(ci,
                $"{k.Tick} {k.ModelSeconds:F4} {k.ChangeModelSeconds:F4} {k.ChangeWall:F4} {k.Wall:F4} {k.Target} {k.Queued} {k.Heard:F4} {model:F1} {total - model:F1} {total:F1} {(k.Heard - k.ModelSeconds) * 1000:F1}"));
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
        }, picturesFrom: 60, updates: stalls ? Stalls : null);
        File.WriteAllText(Path.Combine(dir, name + "-latenz.txt"), SoundLatencyProbe.Report(r));
    }

    /// <summary>
    /// Update lengths with stalls as on a real start and a busy PC: the first update after the window opens 0.25 s (MonoGame's first
    /// frame: window, GL context, JIT), then every 1200th update (20 s) one of 77 ms (another program, a long frame), else 1/60 s.
    /// </summary>
    private static double Stalls(long update) => update == 0 ? 0.25 : 1.0 / 60 + (update % 1200 == 600 ? 0.06 : 0);
}
