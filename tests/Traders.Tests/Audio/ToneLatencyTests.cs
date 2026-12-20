using Traders.App;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core.Sound;
using Traders.Tests.Sound;
using Xunit.Abstractions;

namespace Traders.Tests.Audio;

/// <summary>
/// Fix ton-latenz (#447): delay of the host's sound path from a write's timer tick (and from the picture of the frame that
/// issued an effect) to the device, in a simulated host loop with a device that takes 512 samples at a time
/// (<see cref="ToneProbe.SimulatedDevice"/>; device and system latency after the take left out). Numbers in
/// <c>docs/analyse/ton-latenz.md</c>. Counter-check (probe before the fix with a device playing sample by sample; fixed queue of
/// three buffers of 1/60 s and a latency of another three from the render position): 60 Hz 66.8 ms, after a stall of 150 ms
/// 166.8 ms for good, after a start of 200 ms 250 ms – red against the bounds below.
/// </summary>
public class ToneLatencyTests(ITestOutputHelper log)
{
    private const int Rate = 44_100;

    private static readonly (byte Reg, byte Value)[] Voice =
    [
        (0x20, 0x01), (0x40, 0x3f), (0x60, 0xf0), (0x23, 0x21), (0x43, 0x00), (0x63, 0xf0), (0x83, 0x08), (0xc0, 0x01), (0xa0, 0x44),
    ];

    public sealed record Result(List<(long Tick, double Ms)> Delays, int Underruns, long UnderrunSamples, HostAudio Audio,
        List<(double Seconds, int Queued, int Fill)> Fills);

    /// <summary>
    /// Host loop for <paramref name="seconds"/>: updates from <paramref name="interval"/> (seconds since the start, update
    /// number → interval in s), a key on every 73 ticks (about 1 s) and a key off 30 ticks later. Delay of a key on: first
    /// loud device sample minus the tick's time, in ms of host time.
    /// </summary>
    public static Result Run(double seconds, Func<double, int, double> interval, double speed = 1)
    {
        var device = new ToneProbe.SimulatedDevice(Rate) { Speed = speed };
        var audio = new HostAudio(device);
        var clock = new HostClock();
        long tick = 0;
        double now = 0;
        var on = new List<long>();
        var fills = new List<(double, int, int)>();
        foreach (var (r, v) in Voice) audio.Write(0, r, v);
        for (int n = 0; now < seconds; n++)
        {
            double dt = interval(now, n);
            now += dt;
            var (ticks, _) = clock.Advance(TimeSpan.FromSeconds(dt));
            for (int i = 0; i < ticks; i++)
            {
                tick++;
                if (tick % 73 == 10) { audio.Write(tick, 0xb0, 0x32); on.Add(tick); }
                if (tick % 73 == 40) audio.Write(tick, 0xb0, 0x12);
            }
            device.PlayTo((long)(now * Rate));
            audio.Update(tick, TimeSpan.FromSeconds(dt));
            fills.Add((now, audio.LastQueued, audio.FillTarget));
        }
        var played = device.Played.ToArray();
        var delays = new List<(long, double)>();
        int from = 0;
        foreach (long t in on)
        {
            double wall = t * 16384.0 / HostClock.PitHz * Rate * speed; // in device samples
            int i = Math.Max(from, (int)wall);
            while (i < played.Length && Math.Abs((int)played[i]) < 1000) i++;
            if (i >= played.Length) break;
            delays.Add((t, (i - wall) / speed * 1000.0 / Rate));
            from = i + Rate / 4;
        }
        return new Result(delays, device.Underruns, device.UnderrunSamples, audio, fills);
    }

    private void Report(string name, Result r)
    {
        var d = r.Delays.Select(x => x.Ms).ToList();
        log.WriteLine($"{name}: {d.Count} Einsätze, Versatz {d.Min():F1}–{d.Max():F1} ms (Mittel {d.Average():F1}), " +
                      $"Unterläufe {r.Underruns} ({r.UnderrunSamples} Samples), Sprünge {r.Audio.Scheduler!.Jumps}, " +
                      $"Füllziel {r.Audio.FillTarget}, Vorlauf {r.Audio.Lead}");
    }

    /// <summary>
    /// Steady host loops (60 Hz, 120 Hz, 59 Hz screen): the delay from tick to device is the lead (fill target plus guard)
    /// plus up to one device buffer and one tick, at 60 Hz below 52 ms (before: 66.8 ms), the device never runs dry and the
    /// scheduler never jumps.
    /// </summary>
    [Theory]
    [InlineData(60.0, 52)]
    [InlineData(120.0, 44)]
    [InlineData(59.0, 53)]
    public void Steady_host_loop_keeps_the_delay_in_its_band(double hz, double boundMs)
    {
        var r = Run(30, (_, _) => 1 / hz);
        Report($"{hz} Hz", r);
        Assert.Equal(0, r.Underruns);
        Assert.Equal(0, r.Audio.Scheduler!.Jumps);
        double lead = r.Audio.Lead * 1000.0 / Rate;
        double buffer = (r.Audio.DeviceSamples + 605) * 1000.0 / Rate; // one device buffer and one tick (16384/1193182 s)
        Assert.All(r.Delays, x => Assert.InRange(x.Ms, lead - buffer, lead + buffer));
        Assert.All(r.Delays, x => Assert.True(x.Ms <= boundMs, $"tick {x.Tick}: {x.Ms:F1} ms"));
        // the fill before each top-up stays in the band (0, fill target]: never dry, never above the target
        Assert.All(r.Fills.Where(f => f.Seconds > 2.5), f => Assert.InRange(f.Queued, 1, f.Fill));
    }

    /// <summary>
    /// A stall (window moved, debugger) of 150 ms after 10 s, or a start of 200 ms: the device runs dry, the scheduler jumps
    /// once and the delay is back in its band within three seconds (the glide from the start's cautious fill target) – before the fix it stayed 100 ms or 200 ms later for good.
    /// Counter-check: <c>error &gt; JumpSamples</c> branch removed → the delay after the stall glides back at 1 % (red).
    /// </summary>
    [Theory]
    [InlineData(10.0, 0.15)]
    [InlineData(0.0, 0.2)]
    [InlineData(10.0, 0.25)]
    public void A_stall_costs_no_lasting_delay(double at, double stall)
    {
        bool done = false;
        var r = Run(30, (now, n) =>
        {
            if (!done && now >= at) { done = true; return stall; }
            return 1 / 60.0;
        });
        Report($"Hänger {stall * 1000} ms bei {at} s", r);
        // band of the steady loop: lead plus one device buffer and one tick (the phase of the device's takes against the
        // updates shifts by the stall, so the delay may settle anywhere in it)
        double band = (r.Audio.Lead + r.Audio.DeviceSamples + 605) * 1000.0 / Rate;
        var after = r.Delays.Where(x => x.Tick / HostClock.TimerHz > at + stall + 3).ToList();
        Assert.NotEmpty(after);
        Assert.All(after, x => Assert.True(x.Ms <= band, $"tick {x.Tick}: {x.Ms:F1} ms after the stall (band {band:F1})"));
        Assert.True(r.Audio.Scheduler!.Jumps <= 1, $"{r.Audio.Scheduler.Jumps} jumps");
    }

    /// <summary>
    /// A slow machine: updates every 16–50 ms at random, every 40th one 90 ms (below the stall bound of 100 ms). The fill target
    /// follows the longest update and the device runs dry only while the window learns it (first two seconds), never after;
    /// the delay stays below 125 ms (the fill target's upper bound of 100 ms, the guard, one device buffer and one tick).
    /// </summary>
    [Fact]
    public void Slow_machine_runs_without_underruns_once_the_fill_target_has_followed()
    {
        var rng = new Random(7);
        var r = Run(60, (_, n) => n % 40 == 39 ? 0.09 : 0.016 + rng.NextDouble() * 0.034);
        Report("langsamer Rechner", r);
        // dry runs after the first two seconds: count updates finding an empty queue
        Assert.Equal(0, r.Fills.Count(f => f.Seconds > 2 && f.Queued == 0));
        Assert.All(r.Delays.Where(x => x.Tick / HostClock.TimerHz > 2), x => Assert.InRange(x.Ms, 0, 125));
        Assert.InRange(r.Audio.FillTarget, r.Audio.MinFillSamples, r.Audio.MaxFillSamples);
    }

    /// <summary>
    /// The device's clock 0.2 % faster or slower than the host's (separate oscillators): the scheduler follows without
    /// jumps and without dry runs, the delay stays in the band of the steady loop. Before the fix a slower device let the
    /// delay grow up to the re-anchoring limit (four latencies and 100 ms).
    /// </summary>
    [Theory]
    [InlineData(1.002)]
    [InlineData(0.998)]
    public void Device_clock_drift_is_followed(double speed)
    {
        var r = Run(60, (_, _) => 1 / 60.0, speed);
        Report($"Gerätetakt {speed}", r);
        Assert.Equal(0, r.Underruns);
        Assert.Equal(0, r.Audio.Scheduler!.Jumps);
        Assert.All(r.Delays.Where(x => x.Tick / HostClock.TimerHz > 5), x => Assert.InRange(x.Ms, 25, 55));
    }

    /// <summary>
    /// Picture to sound with the real effect machine (T.EXE, effect 1, no music driver): the host processes the frame that
    /// issues the effect in its update and shows it with that update's draw. The effect machine starts on the next timer tick,
    /// as the original's (model part, 0–13.7 ms, the same in DOSBox); the host adds the lead and up to one device buffer.
    /// At 60 Hz the whole chain picture → device is below 65 ms (before the fix: model part plus 67 ms and more).
    /// </summary>
    [GameDataFact]
    public void Effect_sounds_within_the_bound_after_its_frame()
    {
        var sound = new HostSound(File.ReadAllBytes(TestGameData.Dos("T.EXE")), null, _ => null, (_, _) => null);
        var device = new ToneProbe.SimulatedDevice(Rate);
        var audio = new HostAudio(device);
        var writes = new List<OplWrite>();
        sound.Written += w =>
        {
            writes.Add(w);
            audio.Write(w.Tick, w.Register, w.Value);
        };
        sound.Execute([
            new SoundCommand(SoundCommandKind.EffectsReset),
            new SoundCommand(SoundCommandKind.TickCallback, Bx: SoundControl.EffectsSegment, Cx: SoundControl.EffectsTick),
        ]);
        var clock = new HostClock();
        var timer = new TimerTicks();
        long tick = 0, issued = -1;
        double now = 0, shown = -1;
        const long Frame = 140; // 2 s
        while (now < 4)
        {
            double dt = 1 / 60.0;
            now += dt;
            var (ticks, _) = clock.Advance(TimeSpan.FromSeconds(dt));
            for (int i = 0; i < ticks; i++) sound.Tick(++tick, timer.Tick());
            if (shown < 0 && HostGame.TargetFrame(clock) >= Frame)
            {
                sound.Execute([new SoundCommand(SoundCommandKind.Effect, Bx: 1)]);
                shown = now; // drawn after this update
                issued = tick;
            }
            device.PlayTo((long)(now * Rate));
            audio.Update(tick, TimeSpan.FromSeconds(dt));
        }
        var effect = writes.Where(w => w.Tick > issued).ToList();
        Assert.NotEmpty(effect);
        double model = effect[0].Tick * 16384.0 / HostClock.PitHz - shown;
        // the effect's own rise: rendered at its ticks, first loud sample after its first write
        var ideal = OplRenderer.Render(writes, OplClock.TimerTick, Rate, origin: 0, tailSeconds: 0.5);
        int idealOn = Array.FindIndex(ideal, (int)(shown * Rate), s => Math.Abs((int)s) > 1000);
        var played = device.Played.ToArray();
        int on = Array.FindIndex(played, (int)(shown * Rate), s => Math.Abs((int)s) > 1000);
        Assert.True(idealOn > 0 && on > 0, $"no effect heard (ideal {idealOn}, device {on})");
        double total = (on - shown * Rate) * 1000 / Rate, host = (on - idealOn) * 1000.0 / Rate;
        log.WriteLine($"Bild → erster Effektschreibzugriff {model * 1000:F1} ms, Bild → Effekt am Gerät {total:F1} ms " +
                      $"({on - (long)(shown * Rate)} Samples), davon Host {host:F1} ms ({on - idealOn} Samples), Vorlauf {audio.Lead}");
        Assert.InRange(model, 0, 16384.0 / HostClock.PitHz + 0.0005);
        Assert.InRange(host, 0, (audio.Lead + audio.DeviceSamples + 605) * 1000.0 / Rate);
        Assert.True(total < 65, $"picture to sound {total:F1} ms");
    }
}
