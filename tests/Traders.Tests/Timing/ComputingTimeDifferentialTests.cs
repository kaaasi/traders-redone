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
    private sealed record Wait(string Label, long Frames, bool Load, long Work = 0, long OwnWork = 0, long Interrupts = 0,
        long ExitOffset = 0, long PollInterrupts = 0);

    /// <summary>The RefEmu of the last <see cref="Original"/> run (diagnostics).</summary>
    private static Traders.RefEmu.Machine.PcMachine? Machine;

    /// <summary>Histogram of the interrupt lengths of the last <see cref="Original"/> run (buckets of 50 instructions).</summary>
    private static readonly Dictionary<long, int> Lengths = [];

    /// <summary>Random numbers of the port's battle fields in the last <see cref="Port"/> run (diagnostics).</summary>
    private static readonly List<long> FieldDraws = [];

    private static long LastDraws = -1;

    /// <summary>Key clicks of the last <see cref="Port"/> run, and those with effect points of the core waiting (review P3-3).</summary>
    private static int Clicks, ClicksWithPoints;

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
            long exitInstr = 0, entryInstr = 0, exitOwn = 0, entryOwn = 0;
            m.AddCodeHook(p.Segment(0x0D73), 0x00D3, mm =>
            {
                entryInstr = mm.Cpu.InstructionCount;
                entryOwn = mm.Cpu.InstructionCount - mm.InterruptInstructions;
            });
            Machine = m;
            if (Environment.GetEnvironmentVariable("TR_REF_PHASE") is { Length: > 0 } refPhase)
            {
                // probe (#429 A066): the timer phase of the original moved at every lineup start 0535:000A
                var field = typeof(Traders.RefEmu.Machine.PcMachine).GetField("_nextTimerIrq",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                m.AddCodeHook(p.Segment(0x0535), 0x000A, mm => field.SetValue(mm, mm.Now + long.Parse(refPhase)));
            }
            Lengths.Clear();
            m.InterruptEnded = n => Lengths[n / 50 * 50] = Lengths.GetValueOrDefault(n / 50 * 50) + 1;
            m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
            {
                long frame = mm.FrameNumber;
                long period = mm.Vga.FramePeriod, offset = mm.Now % period - (period - period * 45 / 449);
                long poll = mm.InterruptInstructions - (entryInstr - entryOwn);
                if (exitFrame >= 0) waits.Add(new Wait(o.Label, frame - exitFrame, load, entryInstr - exitInstr, entryOwn - exitOwn,
                    ExitOffset: offset * 3_000_000 / Traders.RefEmu.Hardware.Pit.ClockHz, PollInterrupts: poll));
                exitFrame = frame;
                exitInstr = mm.Cpu.InstructionCount;
                exitOwn = mm.Cpu.InstructionCount - mm.InterruptInstructions;
                load = false;
            });
        });
        return (waits, run);
    }

    private static List<Wait> Port(string scenario, DosboxProbe.Output original)
    {
        var waits = new List<Wait>();
        Clicks = ClicksWithPoints = 0;
        var gates = original.PassesAtKey.Where(k => DosboxProbe.Scenario(scenario)[k.Key] is DosboxProbe.Key).ToDictionary();
        DosboxProbe.Port(TestGameData.DosDir, Path.GetTempPath(), scenario, original.Clock, gates, (host, _) =>
        {
            var time = host.Time ?? throw new InvalidOperationException("computing time off");
            // review P3-3 (#432): a key click's effect would take the point of a core effect still waiting in the queue
            var sound = (Traders.App.Sound.HostSound)host.SoundHost;
            host.Clicks.Clicking += () =>
            {
                Clicks++;
                if (sound.EffectPoints.Count > 0) ClicksWithPoints++;
            };
            time.Waited = frames =>
            {
                waits.Add(new Wait(host.Machine.WeekMachine is { } wm ? $"w{wm.Week}c{wm.NextStep}" : $"p{host.Machine.NextStep}",
                    frames, false, time.LastWork, Interrupts: time.LastInterruptWork));
                if (host.Robots?.Field is { } f && f.Draws != LastDraws) FieldDraws.Add(LastDraws = f.Draws);
            };
        });
        return waits;
    }

    internal void Probe(string scenario, int call, int weeks)
    {
        var (original, run) = Original(scenario);
        output.WriteLine($"RefEmu: {Machine!.Interrupts} hardware interrupts, {Machine.InterruptInstructions} instructions, " +
                         $"mean {Machine.InterruptInstructions / (double)Math.Max(1, Machine.Interrupts):F1}, timer period {Machine.Pit.Channel0Period}");
        output.WriteLine("interrupt lengths: " + string.Join(" ", Lengths.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value}")));
        var port = Port(scenario, run);
        output.WriteLine("battle field draws: " + string.Join(" ", FieldDraws));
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
                    $"{label},{i},{a[i].Frames},{b[i].Frames},{a[i].Work},{b[i].Work},{(a[i].Load ? 1 : 0)},{a[i].OwnWork},{b[i].Interrupts},{a[i].Label},{a[i].ExitOffset},{a[i].PollInterrupts}"));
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

    /// <summary>
    /// The robot purchase (call 18) of the scenario roboterkauf in weeks 0 to 3 (FXDRIVER, the window host's computing time):
    /// for every wait of the shop (up to its last flip) the counted work of the port equals the original's work without hardware
    /// interrupts; the
    /// set-up (an [APPROX] amount) and the battle field 1E7E:0004 ([APPROX] per random number) take the original's frames (±1).
    /// The shop's frames in each week are at least the original's less <see cref="ShopShort"/> and at most <see cref="ShopSlack"/> more (A065, A066): the timer
    /// interrupts run the effect machine's ticks with their exact instruction counts and the effects from their point in the
    /// work on, but the interrupts' phase is the port's own, so single steps at the frame boundary may take a frame more or
    /// less than in the original.
    /// Counter-check (local, #429 A065): interrupts of a fixed pattern instead of the effect machine's counts → week 0 445
    /// frames (30 fewer); effects at the end of the work instead of their point → week 0 510 frames.
    /// </summary>
    // [DIFFERENTIAL] 1C68:00FC – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 27C6:03E4 – timer interrupts with the effect machine's ticks in the shop's frames
    // [DIFFERENTIAL] 1E7E:0004 – frames of the battle field
    [GameDataFact]
    public void Robot_purchase_counts_the_work_of_the_original_in_four_weeks()
    {
        var (original, run) = Original("roboterkauf");
        var port = Port("roboterkauf", run);
        int battles = 0;
        for (int w = 0; w < 4; w++)
        {
            string label = $"w{w}c18";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            Assert.True(a.Count == b.Count && a.Count > 400, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            int field = a.FindIndex(1, x => x.Frames > 20);
            // with a battle: the fade-out 21FD:037D(47h) of 1C68:000B (eight stages of five waits) comes between shop and field;
            // its first stage holds the take-over 1C68:03C8, 21AF:0472 and 006B, which are not counted
            int shopEnd = field < 0 ? a.Count : field - 40;
            var wrong = new List<string>();
            for (int i = 1; i < shopEnd; i++)
                if (i != SetUpWait && a[i].OwnWork != b[i].Work) wrong.Add($"{i}: {a[i].OwnWork}/{b[i].Work}");
            long fa = a.Take(shopEnd).Skip(1).Sum(x => x.Frames), fb = b.Take(shopEnd).Skip(1).Sum(x => x.Frames);
            output.WriteLine($"{label}: shop waits 1–{shopEnd - 1}: original {fa} frames, port {fb}; set-up {a[SetUpWait].Frames}/{b[SetUpWait].Frames}" +
                             (field < 0 ? "" : $"; battle field {a[field].Frames}/{b[field].Frames}"));
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} shop waits differ in the counted work: {string.Join(", ", wrong.Take(20))}");
            Assert.True(fb >= fa - ShopShort && fb - fa <= ShopSlack, $"{label}: shop {fa} frames in the original, {fb} in the port");
            Assert.True(a[SetUpWait].Frames == b[SetUpWait].Frames, $"{label}: set-up {a[SetUpWait].Frames}/{b[SetUpWait].Frames} frames");
            if (field >= 0)
            {
                battles++;
                Assert.True(Math.Abs(a[field].Frames - b[field].Frames) <= 1, $"{label}: battle field {a[field].Frames}/{b[field].Frames} frames");
            }
        }
        Assert.True(battles >= 2, $"only {battles} battle fields");
        // review P3-3: a key click never finds an effect point of the core waiting, so it cannot take one (TypewriterClicks
        // flushes the core's commands first, and every 21A7:0054 of the shop issues one effect)
        output.WriteLine($"key clicks {Clicks}, with effect points waiting {ClicksWithPoints}");
        Assert.True(Clicks > 0 && ClicksWithPoints == 0, $"{ClicksWithPoints} of {Clicks} key clicks found effect points waiting");
    }

    /// <summary>
    /// The lineup 0535:000A after the battle field in call 18 of the scenario roboterkauf, weeks 1 to 3 (#429, A063): for every
    /// wait from the third after the field to the last one before the battle (the original's waits in 0EDE are
    /// labelled with k) the counted work of the port equals the original's without hardware interrupts – the lineup AI 12C8, the
    /// lineup loop 0535:012B with its routines, the set-up 00B4 with the computers' plans 12C8:003B. Exceptions: the waits up to
    /// the second after the field (its [APPROX] amount, the preparation 0EDE and the strength panels, 656 instructions short), and <see cref="LineupSlack"/> instructions in the first pass after
    /// the fade-in.
    /// </summary>
    // [DIFFERENTIAL] 0535:012B – instruction count per frame in the whole game (weeks 1 to 3)
    // [DIFFERENTIAL] 12C8:0539 – instruction count per frame in the whole game
    // [DIFFERENTIAL] 0535:00B4 – instruction count per frame in the whole game (with 12C8:003B)
    [GameDataFact]
    public void Lineup_counts_the_work_of_the_original()
    {
        var (original, run) = Original("roboterkauf");
        var port = Port("roboterkauf", run);
        int weeks = 0;
        for (int w = 1; w < 4; w++)
        {
            string label = $"w{w}c18";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            int field = a.FindIndex(1, x => x.Frames > 20);
            if (field < 0) continue;
            int end = a.FindIndex(field, x => x.Label.EndsWith('k'));
            if (end < 0) end = a.Count;
            var wrong = new List<string>();
            for (int i = field + 3; i < end; i++)
            {
                long diff = a[i].OwnWork - b[i].Work;
                if (diff != 0 && !(diff > 0 && diff <= LineupSlack)) wrong.Add($"{i - field}: {a[i].OwnWork}/{b[i].Work}");
            }
            long fa = a.Skip(field + 2).Take(end - field - 2).Sum(x => x.Frames), fb = b.Skip(field + 2).Take(end - field - 2).Sum(x => x.Frames);
            output.WriteLine($"{label}: lineup waits {field + 2}–{end - 1}: original {fa} frames, port {fb}");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} lineup waits differ in the counted work (index after the field: original/port): {string.Join(", ", wrong.Take(20))}");
            weeks++;
        }
        Assert.True(weeks >= 2, $"only {weeks} lineups");
    }

    /// <summary>
    /// The planting phase 0609:0004 (call 8) of the scenario roboterkauf in weeks 0 to 3 (#429 A063, PR #432): the field loop
    /// 0609:03E0 with 0E9E:037A, 21FD:0245, 0609:047B (with its routines and 21FD:01BA), 064D (without its handlers), 1FE0 and
    /// the waiting computer turn 135D:000E, and the wait loop 21FD:0004 (mode 1) count the original's work. For every wait
    /// that loads nothing the port's work is at most the original's (it charges only what the original executes), and the
    /// share of waits with exactly the original's work is at least <see cref="PlantingEqualShare"/>. Counted since PR #432
    /// continuation 1: the computer's choice 135D:000E, the handlers of 064D with their drawing routines. Not counted yet
    /// (A063): the field's set-up (wait 40: 0609:1BE5 with 1C83 and 13C5, 0825:06CB, 21FD:026C) and the own instructions of the
    /// status and panel pictures (waits 72–76, under 700 each). Those take a frame less than in the original in at most
    /// <see cref="PlantingShortWaits"/> waits per week.
    /// </summary>
    // [DIFFERENTIAL] 0609:03E0 – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 135D:000E – instruction count per frame in the whole game (computer turns of the planting)
    // [DIFFERENTIAL] 0609:064D – instruction count per frame in the whole game (with its handlers)
    // [DIFFERENTIAL] 21FD:0004 – instruction count per frame in the whole game (mode 1)
    [GameDataFact]
    public void Planting_counts_the_work_of_the_original()
    {
        var (original, run) = Original("roboterkauf");
        var port = Port("roboterkauf", run);
        for (int w = 0; w < 4; w++)
        {
            string label = $"w{w}c8";
            var a = original.Where(x => x.Label == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            Assert.True(a.Count == b.Count && a.Count > 500, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            var more = new List<string>();
            var shorter = new List<string>();
            int equal = 0, compared = 0;
            for (int i = 1; i < a.Count; i++)
            {
                if (a[i].Load) continue;
                compared++;
                if (a[i].OwnWork == b[i].Work) equal++;
                if (b[i].Work > a[i].OwnWork) more.Add($"{i}: {a[i].OwnWork}/{b[i].Work}");
                if (b[i].Frames > a[i].Frames) more.Add($"{i}: {a[i].Frames}/{b[i].Frames} frames");
                else if (b[i].Frames != a[i].Frames) shorter.Add($"{i}: {a[i].Frames}/{b[i].Frames}");
            }
            output.WriteLine($"{label}: {equal} of {compared} waits with the original's work; frames differ in {string.Join(", ", shorter)}");
            Assert.True(more.Count == 0, $"{label}: the port counts more than the original in {string.Join(", ", more.Take(20))}");
            Assert.True(equal >= PlantingEqualShare * compared, $"{label}: only {equal} of {compared} waits with the original's work");
            Assert.True(shorter.Count <= PlantingShortWaits, $"{label}: frames differ in {string.Join(", ", shorter)}");
        }
    }

    /// <summary>Share of the planting's waits whose work the port counts exactly (rest: A063, see the test).</summary>
    private const double PlantingEqualShare = 0.99;

    /// <summary>Waits of a week's planting that may take the port a frame less (the field's set-up, A063).</summary>
    private const int PlantingShortWaits = 1;

    /// <summary>Instructions the port's lineup may count less in a wait (not yet located, at most one wait per week).</summary>
    private const int LineupSlack = 8;

    /// <summary>
    /// Frames the port's shop may take fewer than the original's in a week (interrupt phase, A066): the phase of the port's timer
    /// interrupts follows the port's own time, which the lineup's count changes before the shop of the next week (#429 A063:
    /// week 2 then 549 instead of 550 frames, one step at the frame boundary).
    /// </summary>
    private const int ShopShort = 1;

    /// <summary>Frames the port's shop may take more than the original's in a week (interrupt phase, A065).</summary>
    private const int ShopSlack = 2;

    /// <summary>Index of the set-up wait of the robot shop (after the picture load and eight fade-out stages of five waits).</summary>
    private const int SetUpWait = 40;
}

/// <summary>
/// Measuring probe for the time axis of other week calls (only with RETRACE_PROBE_OUT set, not a check): RefEmu and port as
/// in <see cref="ComputingTimeDifferentialTests"/>, the waits that differ per week, and with PROBE_WORK_OUT one CSV row per
/// wait (label, index, frames original/port, work original/port, load, own work of the original, interrupt work of the port,
/// label of the original, the original's wait end after the retrace start and its interrupts in the poll loop).
/// RETRACE_PROBE_SCENARIO (default roboterkauf), RETRACE_PROBE_CALL (default 18), RETRACE_PROBE_WEEKS (default 4);
/// TR_REF_PHASE=n moves the original's next timer interrupt to n PIT clocks after every lineup start 0535:000A (A066).
/// </summary>
public class ComputingTimeProbe(ITestOutputHelper output)
{
    [RetraceProbeFact]
    public void Record() => new ComputingTimeDifferentialTests(output).Probe(
        Environment.GetEnvironmentVariable("RETRACE_PROBE_SCENARIO") ?? "roboterkauf",
        int.Parse(Environment.GetEnvironmentVariable("RETRACE_PROBE_CALL") ?? "18"),
        int.Parse(Environment.GetEnvironmentVariable("RETRACE_PROBE_WEEKS") ?? "4"));
}
