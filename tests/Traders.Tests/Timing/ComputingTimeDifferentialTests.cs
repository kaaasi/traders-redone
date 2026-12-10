using Traders.App;
using Traders.Tests.Sound;
using Xunit.Abstractions;

namespace Traders.Tests.Timing;

/// <summary>
/// The time axis of the moving sequences (#429, finding docs/routines/0D73_00D3_rechenzeit.md): the same game in the RefEmu
/// (3 000 000 instructions per second, FXDRIVER resident, as <see cref="DosboxProbe"/>) and in the port as the window host runs
/// it (computing time on, <see cref="HostArguments.CreateProgram"/>), driven by <see cref="DosboxProbe"/> (same clock value, the
/// menu keys after as many menu passes). For every retrace wait 0D73:00D3 of a week call the number of display frames it
/// takes – 1 + the frames the original computes before it – is equal, retrace by retrace, so every picture of a movement comes
/// on the same frame relative to the one before. Only a wait whose work loads a file (a load pause, user decision on #426)
/// may take the port fewer frames.
/// </summary>
public class ComputingTimeDifferentialTests(ITestOutputHelper output)
{
    private sealed record Wait(string Label, long Frames, bool Load, long Work = 0);

    /// <summary>The RefEmu of the last <see cref="Original"/> run (diagnostics).</summary>
    private static Traders.RefEmu.Machine.PcMachine? Machine;

    private static (List<Wait> Waits, DosboxProbe.Output Run) Original(string scenario)
    {
        var waits = new List<Wait>();
        var run = DosboxProbe.RefEmu(TestGameData.DosDir, Path.GetTempPath(), scenario, (p, o) =>
        {
            var m = p.Machine;
            long exitFrame = -1;
            bool load = false;
            // a load pause: the resource loader brings a picture (186C:0002) or a file (186C:0AB1) in the work before the wait
            m.AddCodeHook(p.Segment(0x186C), 0x0002, _ => load = true);
            m.AddCodeHook(p.Segment(0x186C), 0x0AB1, _ => load = true);
            long exitInstr = 0, entryInstr = 0;
            m.AddCodeHook(p.Segment(0x0D73), 0x00D3, mm => entryInstr = mm.Cpu.InstructionCount);
            Machine = m;
            m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
            {
                long frame = mm.FrameNumber;
                if (exitFrame >= 0) waits.Add(new Wait(o.Label, frame - exitFrame, load, entryInstr - exitInstr));
                exitFrame = frame;
                exitInstr = mm.Cpu.InstructionCount;
                load = false;
            });
        });
        return (waits, run);
    }

    private static List<Wait> Port(string scenario, DosboxProbe.Output original)
    {
        var waits = new List<Wait>();
        var gates = original.PassesAtKey.Where(k => DosboxProbe.Scenario(scenario)[k.Key] is DosboxProbe.Key).ToDictionary();
        DosboxProbe.Port(TestGameData.DosDir, Path.GetTempPath(), scenario, original.Clock, gates, (host, _) =>
        {
            var time = host.Time ?? throw new InvalidOperationException("computing time off");
            time.Waited = frames => waits.Add(new Wait(
                host.Machine.WeekMachine is { } wm ? $"w{wm.Week}c{wm.NextStep}" : $"p{host.Machine.NextStep}", frames, false, time.LastWork));
        });
        return waits;
    }

    internal void Probe(string scenario, int call, int weeks)
    {
        var (original, run) = Original(scenario);
        output.WriteLine($"RefEmu: {Machine!.Interrupts} hardware interrupts, {Machine.InterruptInstructions} instructions, " +
                         $"mean {Machine.InterruptInstructions / (double)Math.Max(1, Machine.Interrupts):F1}, timer period {Machine.Pit.Channel0Period}");
        var port = Port(scenario, run);
        for (int w = 0; w < weeks; w++)
        {
            string label = $"w{w}c{call}";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            output.WriteLine($"{label}: original {a.Count} waits, {a.Sum(x => x.Frames)} frames; port {b.Count} waits, {b.Sum(x => x.Frames)} frames");
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
                if (a[i].Frames != b[i].Frames) sb.Append($"{i}{(a[i].Load ? "L" : "")}:{a[i].Frames}/{b[i].Frames} ");
            output.WriteLine(sb.ToString());
            if (Environment.GetEnvironmentVariable("PROBE_WORK_OUT") is { Length: > 0 } path)
                File.AppendAllLines(path, Enumerable.Range(0, Math.Min(a.Count, b.Count)).Select(i =>
                    $"{label},{i},{a[i].Frames},{b[i].Frames},{a[i].Work},{b[i].Work},{(a[i].Load ? 1 : 0)}"));
        }
    }

    private void Compare(string scenario, int call, int weeks)
    {
        var (original, run) = Original(scenario);
        var port = Port(scenario, run);
        int checkedWeeks = 0;
        for (int w = 0; w < weeks; w++)
        {
            string label = $"w{w}c{call}";
            var a = original.Where(x => x.Label == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            if (a.Count == 0) break;
            output.WriteLine($"{label}: original {a.Count} waits, {a.Sum(x => x.Frames)} frames; port {b.Count} waits, {b.Sum(x => x.Frames)} frames");
            Assert.True(a.Count == b.Count, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            var wrong = new List<string>();
            for (int i = 0; i < a.Count; i++)
                if (a[i].Load ? b[i].Frames > a[i].Frames : a[i].Frames != b[i].Frames)
                    wrong.Add($"{i}{(a[i].Load ? " (load)" : "")}: {a[i].Frames}/{b[i].Frames}");
            output.WriteLine($"{label} differing waits (original/port frames): {string.Join(", ", wrong)}");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} waits differ: {string.Join(", ", wrong.Take(20))}");
            checkedWeeks++;
        }
        Assert.True(checkedWeeks >= 2, $"only {checkedWeeks} weeks of call {call}");
        // the port is never slower than the original: it charges only instructions the original executes
    }

    /// <summary>
    /// Fat Mike in weeks 0 to 2: every wait equal, the moving sequences of #429 (3 frames per step: the objects 23CD:071C and
    /// 06E9 of the large figure) and the picture built by the command list (wait 40) and the indicator texts (wait 74)
    /// included; only load pauses may be shorter.
    /// Counter-check (local): the objects charged nothing → red at the first step of the sequence; before the command list,
    /// the page routines and the numbers were charged, waits 40 and 74 were shorter in the port.
    /// </summary>
    // [DIFFERENTIAL] 0D73:00D3 – Fat Mike (call 26) on the time axis, weeks 0 to 2
    // [DIFFERENTIAL] 1F63:000F – its moving sequences
    [GameDataFact]
    public void Fat_Mike_takes_the_frames_of_the_original_retrace_by_retrace() => Compare("wochen", 26, 3);
}

/// <summary>
/// Measuring probe for the time axis of other week calls (only with RETRACE_PROBE_OUT set, not a check): RefEmu and port as
/// in <see cref="ComputingTimeDifferentialTests"/>, the waits that differ per week, and with PROBE_WORK_OUT one CSV row per
/// wait (label, index, frames original/port, work original/port, load). RETRACE_PROBE_SCENARIO (default roboterkauf),
/// RETRACE_PROBE_CALL (default 18), RETRACE_PROBE_WEEKS (default 4).
/// </summary>
public class ComputingTimeProbe(ITestOutputHelper output)
{
    [RetraceProbeFact]
    public void Record() => new ComputingTimeDifferentialTests(output).Probe(
        Environment.GetEnvironmentVariable("RETRACE_PROBE_SCENARIO") ?? "roboterkauf",
        int.Parse(Environment.GetEnvironmentVariable("RETRACE_PROBE_CALL") ?? "18"),
        int.Parse(Environment.GetEnvironmentVariable("RETRACE_PROBE_WEEKS") ?? "4"));
}
