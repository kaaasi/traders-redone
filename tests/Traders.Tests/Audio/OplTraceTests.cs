using Traders.Audio.Opl;
using Traders.RefEmu;
using Traders.RefEmu.Machine;
using Traders.Tests.Sound;

namespace Traders.Tests.Audio;

/// <summary>
/// Real register sequences: FXDRIVER resident in the RefEmu, OPL writes up to and in the main menu (intro and menu
/// music) recorded with <see cref="OplTrace"/> and rendered by the synthesis. With OPL_WAV_OUT set, the trace text and a
/// WAV file are written there for the listening comparison with the video (M14) – never into the repository.
/// </summary>
public class OplTraceTests
{
    private static List<OplWrite> MenuTrace(double secondsAfterMenu, out OplTrace trace)
    {
        var p = OriginalProgram.Start(TestGameData.DosDir, runFxDriver: true);
        trace = new OplTrace(p.Machine);
        p.Machine.RunFor(OriginalProgram.MainMenuTime + secondsAfterMenu);
        return trace.Writes.Select(w => new OplWrite(w.Time, w.Register, w.Value)).ToList();
    }

    [GameDataFact]
    public void Menu_trace_renders_deterministically_with_sound()
    {
        double seconds = double.TryParse(Environment.GetEnvironmentVariable("OPL_WAV_SECONDS"),
            System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 5.0;
        var writes = MenuTrace(seconds, out var trace);
        Assert.True(writes.Count > 1000, $"only {writes.Count} OPL writes");
        Assert.Contains(writes, w => (w.Register & 0xf0) == 0xb0 && (w.Value & 0x20) != 0); // key on

        var first = OplRenderer.Render(writes, OplClock.Pit, 44_100, tailSeconds: 0.5);
        var second = OplRenderer.Render(writes, OplClock.Pit, 44_100, tailSeconds: 0.5);
        Assert.Equal(first, second);

        // clearly audible over most of the recording (music plays from the intro on)
        int window = 44_100 / 10, loud = 0, windows = 0;
        for (int i = 0; i + window <= first.Length; i += window, windows++)
            if (first.AsSpan(i, window).ToArray().Max(v => Math.Abs((int)v)) > 500) loud++;
        Assert.True(loud > windows / 2, $"{loud} of {windows} windows audible");

        string? outDir = Environment.GetEnvironmentVariable("OPL_WAV_OUT");
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
            using (var w = File.CreateText(Path.Combine(outDir, "opl-menu.txt"))) trace.WriteText(w);
            using var f = File.Create(Path.Combine(outDir, "opl-menu.wav"));
            OplRenderer.WriteWav(f, first, 44_100);
        }
    }

    [GameDataFact]
    public void Trace_text_of_the_refemu_reads_back_into_the_same_writes()
    {
        var writes = MenuTrace(0.0, out var trace);
        var sw = new StringWriter();
        trace.WriteText(sw);
        Assert.Equal(writes, OplRenderer.ReadTrace(new StringReader(sw.ToString())));
    }

    /// <summary>Log energy per 10 ms of <paramref name="pcm"/> from sample <paramref name="from"/> on, <paramref name="frames"/> frames.</summary>
    private static double[] Envelope(short[] pcm, long from, int frames)
    {
        const int hop = 441;
        var env = new double[frames];
        for (int f = 0; f < frames; f++)
        {
            double sum = 0;
            for (long i = from + (long)f * hop; i < from + (long)(f + 1) * hop; i++) sum += (double)pcm[i] * pcm[i];
            env[f] = 10 * Math.Log10(sum / hop + 1);
        }
        return env;
    }

    private static double Correlation(double[] a, double[] b)
    {
        double ma = a.Average(), mb = b.Average(), ab = 0, aa = 0, bb = 0;
        for (int i = 0; i < a.Length; i++)
        {
            ab += (a[i] - ma) * (b[i] - mb);
            aa += (a[i] - ma) * (a[i] - ma);
            bb += (b[i] - mb) * (b[i] - mb);
        }
        return ab / Math.Sqrt(aa * bb + 1e-18);
    }

    /// <summary>
    /// The intro as the player hears it (#285–#287): the port's writes (core, music driver, effect machine; ProgramHost without
    /// input, stamped with timer ticks) rendered as the host renders them, against the RefEmu's writes with their own times,
    /// both from the intro's start (int 64h function 01h) for ten seconds: the loudness envelope follows the original's
    /// (correlation of the 10 ms log energies ≥ 0.9, alignment within 0.1 s for the phase of the driver's timer) and no half
    /// second is silent. Writes of one tick on one sample (before the fix) lost the strokes of drums and voices: silence from
    /// 0.3 to 7 s, correlation 0.4.
    /// </summary>
    // Comparison of the rendered sound with the RefEmu's, not a routine differential (the writes themselves:
    // HostSoundOplDifferentialTests).
    [GameDataFact]
    public void Intro_of_the_port_sounds_like_the_originals_for_ten_seconds()
    {
        const int rate = ToneProbe.SampleRate, frames = 1000;
        var p = OriginalProgram.Start(TestGameData.DosDir, runFxDriver: true);
        var trace = new OplTrace(p.Machine);
        ushort entry = p.Machine.Mem.Read16(0, 0x64 * 4), driver = p.Machine.Mem.Read16(0, 0x64 * 4 + 2);
        double? started = null;
        p.Machine.AddCodeHook(driver, entry, m => { if (m.Cpu.Ax == 0x01) started ??= m.Seconds; });
        while (started is null || p.Machine.Seconds < started + 10.5) p.Machine.RunFor(0.25);
        var original = OplRenderer.Render(trace.Writes.Select(w => new OplWrite(w.Time, w.Register, w.Value)).ToList(),
            OplClock.Pit, rate, origin: 0, tailSeconds: 0);
        var reference = Envelope(original, (long)(started!.Value * rate), frames + 20);

        var (port, _) = ToneProbe.Port(TestGameData.DosDir, 10.5);
        long tick = port.Writes.First(w => w.Register == 0xbd && (w.Value & 0x20) != 0).Tick; // the start's percussion mode
        long from = OplClock.TimerTick.SampleAt(tick, rate);
        double best = -1;
        for (int lag = 0; lag <= 10; lag++) best = Math.Max(best, Correlation(reference.AsSpan(lag, frames).ToArray(), Envelope(port.Samples, from, frames)));
        var env = Envelope(port.Samples, from, frames);
        for (int f = 0; f + 50 <= frames; f += 50)
            Assert.True(env.Skip(f).Take(50).Max() > 30, $"port silent from {f / 100.0:F1} s");
        Assert.True(best >= 0.9, $"envelope correlation {best:F2}");
    }
}
