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
public partial class ComputingTimeDifferentialTests(ITestOutputHelper output)
{
    private sealed record Wait(string Label, long Frames, bool Load, long Work = 0, long OwnWork = 0, long Interrupts = 0,
        long ExitOffset = 0, long PollInterrupts = 0, bool BidPlan = false, long BidPlanWork = 0, double At = 0, long Hidden = 0,
        long Video = -1, long EndFrame = -1);

    /// <summary>
    /// The runs of one scenario, shared by all tests of this class (review P2-1, PR #434): the RefEmu run with its waits (and,
    /// for <see cref="SpanScenario"/>, the starts of shop and lineup to repeat), the port run driven by it, and the port's key
    /// clicks in the stations phase and the second field round (#262). Both runs are deterministic (same files, same clock value, the same gates), so every test gets the same waits it
    /// got from its own runs before; the lists are read-only.
    /// </summary>
    private sealed record Runs(IReadOnlyList<Wait> Original, IReadOnlyList<PhaseStart> Starts, IReadOnlyList<Wait> Port,
        int Clicks, int ClicksWithoutPoint, IReadOnlyList<(double T, string What)> Events, IReadOnlyList<Change> OriginalChanges,
        IReadOnlyList<Change> PortChanges, IReadOnlyList<(long Entry, long Exit, long WaitEnd)> Reveals,
        IReadOnlyList<(string Label, long Frame, long WaitEnd, bool Load, long NextWaitEnd, bool PageShownAfter)> PageCopies,
        IReadOnlyList<(string Label, long WaitEnd)> PaletteSteps,
        IReadOnlyList<(long Frame, Traders.RefEmu.Machine.MachineSnapshot Snapshot)> BattleWindows,
        IReadOnlyList<(string Label, int Wait, long Work, int Offset)> OriginalLineWrites,
        IReadOnlyList<(string Label, int Wait, long Work, int Offset)> PortShownWrites,
        IReadOnlyDictionary<long, Content> OriginalContents, IReadOnlyDictionary<long, Content> PortContents,
        IReadOnlyDictionary<long, Traders.RefEmu.Machine.MachineSnapshot> PictureStarts);

    /// <summary>A picture change of a run (<see cref="DosboxProbe.Output.Changes"/>): display frame and hash of the picture shown.</summary>
    private sealed record Change(long Frame, string Label, string Hash);

    /// <summary>What a picture shows: hash of its pixels (palette indices) and the 256 colour registers (three components of six bits).</summary>
    /// <param name="Packed">The pixels themselves, deflated – only where <see cref="DrawsOnShownPage"/> (#489).</param>
    private sealed record Content(string Pixels, byte[] Dac, byte[]? Packed = null)
    {
        public ReadOnlySpan<byte> Register(int index) => Dac.AsSpan(3 * index, 3);
    }

    /// <summary>Keeps the content of every picture change of <paramref name="o"/> by its frame (#483).</summary>
    private static void KeepContents(DosboxProbe.Output o, Dictionary<long, Content>? contents)
    {
        if (contents is null) return;
        // the last picture before a call that draws on the page shown is the first one's predecessor: its pixels are kept too
        (long Frame, byte[] Pixels)? before = null;
        o.PictureChanged = (frame, pixels, dac) =>
        {
            bool lines = DrawsOnShownPage(o.Label);
            if (lines && before is { } b && contents[b.Frame] is { Packed: null } c) contents[b.Frame] = c with { Packed = Pack(b.Pixels) };
            contents[frame] = ContentOf(pixels, dac, lines);
            before = (frame, [.. pixels]);
        };
    }

    private static List<Change> Changes(DosboxProbe.Output o) => [.. o.Changes.Select(c => new Change(c.Frame, c.Label, c.Hash))];

    /// <summary>The scenario of <see cref="Robot_phase_takes_frames_within_the_span_of_the_original_over_the_timer_phase"/>, the only one whose shared run keeps machine snapshots.</summary>
    private const string SpanScenario = "roboterwochen";

    /// <summary>The scenario of <see cref="End_screens_count_the_work_of_the_original"/>, whose shared run keeps a machine snapshot at
    /// the start of the end screens 20B3:008E (<see cref="PhaseStart.End"/>).</summary>
    private const string EndScenario = "h2-h6-partie";

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<Runs>> Shared = new();

    /// <summary>The shared runs of <paramref name="scenario"/>: RefEmu and port run once per test process.</summary>
    private static Runs Run(string scenario) => Shared.GetOrAdd(scenario, s => new Lazy<Runs>(() =>
    {
        var starts = s is SpanScenario or EndScenario ? new List<PhaseStart>() : null;
        var reveals = new List<(long, long, long)>();
        var copies = new List<(string, long, long, bool, long, bool)>();
        var steps = new List<(string, long)>();
        var windows = s is SpanScenario ? new List<(long, Traders.RefEmu.Machine.MachineSnapshot)>() : null;
        var lines = s is EndScenario ? new List<(string, int, long, int)>() : null;
        var contents = s is SpanScenario ? new Dictionary<long, Content>() : null;
        var portContents = s is SpanScenario ? new Dictionary<long, Content>() : null;
        var pictureStarts = new Dictionary<long, Traders.RefEmu.Machine.MachineSnapshot>();
        var (original, run) = Original(s, starts, reveals, copies, steps, windows, lines, contents, pictureStarts);
        var shown = s is EndScenario ? new List<(string, int, long, int)>() : null;
        var port = Port(s, run, out var portRun, shown, portContents);
        return new Runs(original.AsReadOnly(), (starts ?? []).AsReadOnly(), port.AsReadOnly(), Clicks, ClicksWithoutPoint,
            run.Events.AsReadOnly(), Changes(run).AsReadOnly(), Changes(portRun).AsReadOnly(), reveals.AsReadOnly(),
            copies.AsReadOnly(), steps.AsReadOnly(), (windows ?? []).AsReadOnly(), (lines ?? []).AsReadOnly(), (shown ?? []).AsReadOnly(),
            contents ?? [], portContents ?? [], pictureStarts);
    })).Value;

    /// <summary>The RefEmu of the last <see cref="Original"/> run (diagnostics).</summary>
    private static Traders.RefEmu.Machine.PcMachine? Machine;

    /// <summary>Histogram of the interrupt lengths of the last <see cref="Original"/> run (buckets of 50 instructions).</summary>
    private static readonly Dictionary<long, int> Lengths = [];

    /// <summary>Random numbers of the port's battle fields in the last <see cref="Port"/> run (diagnostics).</summary>
    private static readonly List<long> FieldDraws = [];

    private static long LastDraws = -1;

    /// <summary>
    /// Key clicks of the last <see cref="Port"/> run in the stations phase and the second field round, and those at which the
    /// effects issued and the points in the work waiting for them were not as many (#262).
    /// </summary>
    private static int Clicks, ClicksWithoutPoint;

    /// <summary>
    /// A point of the original run to repeat with other timer phases (#432 A066): the shop (start of call 18, site in 1777)
    /// or the lineup (0535:000A) of a week, the machine before that instruction, the index of the next wait of the call and
    /// the frame of the last wait end.
    /// </summary>
    private sealed record PhaseStart(bool Lineup, int Week, int Index, long ExitFrame, Traders.RefEmu.Machine.MachineSnapshot Snapshot,
        bool End = false);

    private static readonly System.Reflection.FieldInfo NextTimerIrq = typeof(Traders.RefEmu.Machine.PcMachine).GetField("_nextTimerIrq",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    private static (List<Wait> Waits, DosboxProbe.Output Run) Original(string scenario, List<PhaseStart>? starts = null,
        List<(long Entry, long Exit, long WaitEnd)>? reveals = null, List<(string Label, long Frame, long WaitEnd, bool Load, long NextWaitEnd, bool PageShownAfter)>? copies = null,
        List<(string Label, long WaitEnd)>? paletteSteps = null,
        List<(long Frame, Traders.RefEmu.Machine.MachineSnapshot Snapshot)>? battleWindows = null,
        List<(string Label, int Wait, long Work, int Offset)>? lineWrites = null, Dictionary<long, Content>? contents = null,
        Dictionary<long, Traders.RefEmu.Machine.MachineSnapshot>? pictureStarts = null)
    {
        var waits = new List<Wait>();
        var run = DosboxProbe.RefEmu(TestGameData.DosDir, Path.GetTempPath(), scenario, (p, o) =>
        {
            KeepContents(o, contents);
            p.CorrectSideChoice(); // the comparison program: the original with the one correction of #537
            var m = p.Machine;
            long exitFrame = -1;
            bool load = false, plan = false;
            long planEntry = 0, planWork = 0;
            // the trading computer's bid plan 141D:0464 (counted since PR #439, A088 removed) in the work before the wait: its own
            // instructions from the entry to the return to 0C29:007A (after the call at 0C29:0075), interrupts not counted
            m.AddCodeHook(p.Segment(0x141D), 0x0464, mm =>
            {
                plan = true;
                planEntry = mm.Cpu.InstructionCount - mm.InterruptInstructions;
            });
            m.AddCodeHook(p.Segment(0x0C29), 0x007A, mm => planWork += mm.Cpu.InstructionCount - mm.InterruptInstructions - planEntry);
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
            if (lineWrites is not null)
            {
                // the pixels the line routines 23CD:378B write on the page shown in the week reports' calls (#468): the wait
                // they come before (index in the call), their own instructions after the last wait's end and their offset
                long ownExit = 0;
                m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm => ownExit = mm.Cpu.InstructionCount - mm.InterruptInstructions);
                foreach (ushort write in new ushort[] { 0x3827, 0x384E, 0x38AA, 0x38E6 })
                    m.AddCodeHook(p.Segment(0x23CD), write, mm =>
                    {
                        if (!o.Label.EndsWith("c3")) return;
                        int offset = ((mm.Cpu.Ds - 0xA000) * 16 + mm.Cpu.Di - mm.Vga.StartAddress) & 0xFFFF;
                        if (offset >= 16000) return;
                        lineWrites.Add((o.Label, waits.Count(x => x.Label == o.Label),
                            mm.Cpu.InstructionCount - mm.InterruptInstructions - ownExit, offset));
                    });
            }
            if (battleWindows is not null)
            {
                // the machine at the first wait end in each window of BattleWindowFrames, to repeat with other timer phases (#468)
                m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
                {
                    if (battleWindows.Count < BattleWindowFrames.Length && mm.FrameNumber >= BattleWindowFrames[battleWindows.Count])
                        battleWindows.Add((mm.FrameNumber, Traders.RefEmu.Machine.MachineSnapshot.Capture(mm)));
                });
            }
            if (pictureStarts is not null && scenario == SpanScenario)
            {
                // the machine at the first wait end from each of PictureStartFrames on, to repeat with other timer phases (#489)
                var frames = PictureStartFrames;
                int next = 0;
                m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
                {
                    if (next >= frames.Count || mm.FrameNumber < frames[next]) return;
                    var snapshot = Traders.RefEmu.Machine.MachineSnapshot.Capture(mm);
                    for (; next < frames.Count && mm.FrameNumber >= frames[next]; next++) pictureStarts[frames[next]] = snapshot;
                });
            }
            if (Environment.GetEnvironmentVariable("TR_REF_PHASE") is { Length: > 0 } refPhase)
            {
                // probe (#429 A066): the timer phase of the original moved at every lineup start 0535:000A
                var field = typeof(Traders.RefEmu.Machine.PcMachine).GetField("_nextTimerIrq",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                m.AddCodeHook(p.Segment(0x0535), 0x000A, mm => field.SetValue(mm, mm.Now + long.Parse(refPhase)));
            }
            if (reveals is not null && scenario == EndScenario)
            {
                // the reveals of the evening 20B3:069A (entry to its retf 07B9): the display frames they run in (#445)
                long entry = -1, waitEnd = -1;
                m.AddCodeHook(p.Segment(0x20B3), 0x069A, mm =>
                {
                    entry = mm.FrameNumber;
                    waitEnd = exitFrame;
                });
                m.AddCodeHook(p.Segment(0x20B3), 0x07B9, mm => reveals.Add((entry, mm.FrameNumber, waitEnd)));
            }
            if (copies is not null && scenario == EndScenario)
            {
                // the page copies 0B67:0299 (from 0A96:0C3F): the display frame of the copy, of the last retrace wait's end,
                // whether the work loaded a picture or file before, the frame of the next wait's end and whether the work shows
                // another page after the copy (CRTC start at that wait's end; #454 P3-1)
                int pending = -1, start = 0;
                m.AddCodeHook(p.Segment(0x0B67), 0x0299, mm =>
                {
                    copies.Add((o.Label, mm.FrameNumber, exitFrame, load, -1, false));
                    pending = copies.Count - 1;
                    start = mm.Vga.StartAddress;
                });
                m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
                {
                    if (pending < 0) return;
                    copies[pending] = copies[pending] with { Item5 = mm.FrameNumber, Item6 = mm.Vga.StartAddress != start };
                    pending = -1;
                });
            }
            if (paletteSteps is not null && scenario == EndScenario)
            {
                // the palette steps 2295:00C5 (#461): the frame its retrace wait ends in, the DAC written after it
                bool inStep = false;
                m.AddCodeHook(p.Segment(0x2295), 0x00C5, _ => inStep = true);
                m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
                {
                    if (inStep) paletteSteps.Add((o.Label, mm.FrameNumber));
                    inStep = false;
                });
            }
            if (starts is not null && scenario == EndScenario)
            {
                // the end screens from 20B3:008E (the label "ende" of DosboxProbe), to repeat with other timer phases (A073)
                m.AddCodeHook(p.Segment(0x20B3), 0x008E, mm => starts.Add(new PhaseStart(false, -1, 0, exitFrame,
                    Traders.RefEmu.Machine.MachineSnapshot.Capture(mm), End: true)));
            }
            else if (starts is not null)
            {
                // capture before the instruction runs; a resumed machine starts at the same instruction (no hooks attached there)
                var shop = Traders.Core.Phases.WeekLoop.Step(18);
                m.AddCodeHook(p.Segment(0x1777), (ushort)shop.Site, mm => starts.Add(new PhaseStart(false,
                    mm.Mem.Read16(p.Dgroup, Traders.Core.State.DgroupLayout.Week), 0, exitFrame, Traders.RefEmu.Machine.MachineSnapshot.Capture(mm))));
                m.AddCodeHook(p.Segment(0x0535), 0x000A, mm => starts.Add(new PhaseStart(true,
                    mm.Mem.Read16(p.Dgroup, Traders.Core.State.DgroupLayout.Week), waits.Count(x => x.Label == o.Label), exitFrame,
                    Traders.RefEmu.Machine.MachineSnapshot.Capture(mm))));
            }
            Lengths.Clear();
            m.InterruptEnded = n => Lengths[n / 50 * 50] = Lengths.GetValueOrDefault(n / 50 * 50) + 1;
            m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
            {
                long frame = mm.FrameNumber;
                long period = mm.Vga.FramePeriod, offset = mm.Now % period - (period - period * 45 / 449);
                long poll = mm.InterruptInstructions - (entryInstr - entryOwn);
                if (exitFrame >= 0) waits.Add(new Wait(o.Label, frame - exitFrame, load, entryInstr - exitInstr, entryOwn - exitOwn,
                    ExitOffset: offset * 3_000_000 / Traders.RefEmu.Hardware.Pit.ClockHz, PollInterrupts: poll, BidPlan: plan,
                    BidPlanWork: planWork, At: mm.Seconds, EndFrame: frame));
                exitFrame = frame;
                exitInstr = mm.Cpu.InstructionCount;
                exitOwn = mm.Cpu.InstructionCount - mm.InterruptInstructions;
                load = false;
                plan = false;
                planWork = 0;
            });
        });
        return (waits, run);
    }

    private static List<Wait> Port(string scenario, DosboxProbe.Output original) => Port(scenario, original, out _);

    private static List<Wait> Port(string scenario, DosboxProbe.Output original, out DosboxProbe.Output run,
        List<(string Label, int Wait, long Work, int Offset)>? shownWrites = null, Dictionary<long, Content>? contents = null)
    {
        var waits = new List<Wait>();
        Clicks = ClicksWithoutPoint = 0;
        var gates = original.PassesAtKey.Where(k => DosboxProbe.Scenario(scenario)[k.Key] is DosboxProbe.Key).ToDictionary();
        run = DosboxProbe.Port(TestGameData.DosDir, Path.GetTempPath(), scenario, original.Clock, gates, (host, o) =>
        {
            KeepContents(o, contents);
            var time = host.Time ?? throw new InvalidOperationException("computing time off");
            // every effect takes the oldest point waiting (GameSound.Execute): a key click gets its own if there is one per effect
            var sound = (Traders.App.Sound.HostSound)host.SoundHost;
            host.Played = e =>
            {
                if (e is not (Traders.Core.Stations.StationEvent { Call: Traders.Core.Stations.StationCall.Sound, Args: [1, 0x16] }
                    or Traders.Core.Field.FieldEvent { Kind: Traders.Core.Field.FieldEventKind.Sound, Args: [1, 0x16] })) return;
                Clicks++;
                int effects = host.Sound.Commands.Skip(host.Sound.Executed).Count(c => c.Kind == Traders.Core.Sound.SoundCommandKind.Effect);
                if (effects == 0 || sound.EffectPoints.Count != effects) ClicksWithoutPoint++;
            };
            long hidden = 0;
            time.Waited = frames =>
            {
                waits.Add(new Wait(host.Machine.WeekMachine is { } wm ? $"w{wm.Week}c{wm.NextStep}" : $"p{host.Machine.NextStep}",
                    frames, false, time.LastWork, Interrupts: time.LastInterruptWork, Hidden: time.HiddenRetraces - hidden,
                    Video: time.VideoFrame));
                hidden = time.HiddenRetraces;
                if (host.Robots?.Field is { } f && f.Draws != LastDraws) FieldDraws.Add(LastDraws = f.Draws);
            };
            if (shownWrites is not null)
                time.ShownWritten = (work, offset) =>
                {
                    var last = waits[^1];
                    if (last.Label.EndsWith("c3")) shownWrites.Add((last.Label, waits.Count(x => x.Label == last.Label) - 1, work, offset));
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
            // the RefEmu labels the end screens from 20B3:008E "ende"; the port keeps call 19's label
            var a = original.Where(x => x.Label.TrimEnd('k') == label || (call == 19 && x.Label == "ende" && port.Any(y => y.Label == label))).ToList();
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

    private void Compare(string scenario, int call, int weeks) => Compare(scenario, [call], weeks);

    private void Compare(string scenario, int[] calls, int weeks)
    {
        var r = Run(scenario);
        foreach (int call in calls) Compare(r.Original, r.Port, call, weeks);
    }

    /// <summary>The waits of <paramref name="call"/> per week, from the wait <paramref name="from"/> of the week's label on.</summary>
    private void Compare(IReadOnlyList<Wait> original, IReadOnlyList<Wait> port, int call, int weeks, Func<string, int>? from = null)
    {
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
            for (int i = from?.Invoke(label) ?? 0; i < a.Count; i++)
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
    /// The week report (call 3) in weeks 0 to 2 of the scenario wochen, every wait from the load pause on: the opening wipe
    /// 0825:09C9 (its palette steps 21FD:03EB in the frame of their retrace, the own instructions of the column loop), the
    /// screen (0825:0072, 0178 with the wealth routines, 02D7, 0364, 047D, 0560, 21FD:026C), the fade-in and the wait loop
    /// 21FD:0004 in mode 2 (with the marks 0825:0686): every wait takes the original's frames and has its work (up to
    /// <see cref="PollShift"/> instructions between neighbouring waits, red with 12) (#429 A063/A080, PR #432, rechenzeit-folge part 1);
    /// only the load pause (wait 0) may be shorter. The indicator 1F63:113E (mode 4) runs in the offers of Fat Mike
    /// (<see cref="Fat_Mike_takes_the_frames_of_the_original_retrace_by_retrace"/>). Counter-checks (local): without the wait
    /// loop's count (cost null in ReportStep) the frames stay equal – hence the work check –, and the work check fails; with
    /// the palette step's work in the frame after its retrace (the scene before part 1) waits 2, 3, 10 and 11 differ.
    /// </summary>
    // [DIFFERENTIAL] 21FD:0004 – instruction count per frame in the whole game (mode 2)
    // [DIFFERENTIAL] 0825:000A – instruction count per frame of the whole report (weeks 0 to 2)
    // [DIFFERENTIAL] 0825:09C9 – instruction count per frame of the opening wipe
    [GameDataFact]
    public void Report_wait_loop_takes_the_frames_of_the_original_retrace_by_retrace()
    {
        var (original, port) = (Run("wochen").Original, Run("wochen").Port);
        Compare(original, port, 3, 3);
        // the frames alone do not show all of the work (a mark costs 37 instructions): the counted work of every wait as well,
        // up to a few instructions that move between neighbouring waits (the poll of 0D73:00D3 at the wait's end, sum kept)
        for (int w = 0; w < 3; w++)
        {
            string label = $"w{w}c3";
            var a = original.Where(x => x.Label == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            var wrong = new List<string>();
            long sum = 0;
            for (int i = 1; i < a.Count; i++)
            {
                long diff = a[i].OwnWork - b[i].Work;
                sum += diff;
                if (Math.Abs(diff) > PollShift || Math.Abs(sum) > PollShift) wrong.Add($"{i}: {a[i].OwnWork}/{b[i].Work}");
            }
            output.WriteLine($"{label} waits with other work (original/port): {string.Join(", ", wrong.Take(20))}");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} waits of the report differ in their work: {string.Join(", ", wrong.Take(20))}");
        }
    }

    /// <summary>
    /// Instructions that may move between neighbouring waits of the report's wait loop: measured in the RefEmu 4, 7, 10 or 13
    /// (steps of the poll loop 0D73:00E8, A090), so 13 at most.
    /// </summary>
    private const long PollShift = 13;

    /// <summary>
    /// The robot purchase (call 18) of the scenario roboterkauf in weeks 0 to 3 (FXDRIVER, the window host's computing time):
    /// for every wait of the shop (up to its last flip) and of the fade-out before the battle field (with 21AF:0472, 1C68:03C8,
    /// 006B and the own instructions of 1C68:000B, #429 A063) the counted work of the port equals the original's work without
    /// hardware interrupts, the set-up between fade-out and fade-in included (the purchase plan 16D6:000E, 1C68:0B75, 17FE and the
    /// palette, counted routine by routine since spur rechenzeit-phasen part 5); the battle field 1E7E:0004 (its work is checked
    /// in <see cref="Lineup_counts_the_work_of_the_original"/>) takes the original's frames; one more or less only behind a retrace
    /// the timer phase hides, on the side it hides it (<see cref="HiddenByPhase"/>).
    /// The shop's frames per week lie within the original's span over the timer phase ±2
    /// (<see cref="Robot_phase_takes_frames_within_the_span_of_the_original_over_the_timer_phase"/>, A066): the timer interrupts
    /// run the effect machine's ticks with their exact instruction counts and the effects from their point in the work on, but
    /// the interrupts' phase is the port's own, so single steps at the frame boundary may take a frame more or less than in this
    /// run of the original.
    /// Counter-check (local, #429 A065): interrupts of a fixed pattern instead of the effect machine's counts → week 0 445
    /// frames (30 fewer); effects at the end of the work instead of their point → week 0 510 frames.
    /// </summary>
    // [DIFFERENTIAL] 1C68:00FC – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 27C6:03E4 – timer interrupts with the effect machine's ticks in the shop's frames
    // [DIFFERENTIAL] 1E7E:0004 – frames of the battle field
    [GameDataFact]
    public void Robot_purchase_counts_the_work_of_the_original_in_four_weeks()
    {
        var (original, port) = (Run("roboterkauf").Original, Run("roboterkauf").Port);
        int battles = 0;
        for (int w = 0; w < 4; w++)
        {
            string label = $"w{w}c18";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            Assert.True(a.Count == b.Count && a.Count > 400, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            int field = a.FindIndex(1, x => x.Frames > 20);
            // with a battle: the fade-out 21FD:037D(47h) of 1C68:000B (eight stages of five waits) comes between shop and field;
            // its first stage holds 21AF:0472, the take-over 1C68:03C8, the decision 006B with 0EDE:0322/1826 and 1C68:000B's
            // own instructions (counted since spur rechenzeit-kampf part 5, A063)
            int shopEnd = field < 0 ? a.Count : field;
            var wrong = new List<string>();
            for (int i = 1; i < shopEnd; i++)
                if (a[i].OwnWork != b[i].Work) wrong.Add($"{i}: {a[i].OwnWork}/{b[i].Work}");
            long fa = a.Take(shopEnd).Skip(1).Sum(x => x.Frames), fb = b.Take(shopEnd).Skip(1).Sum(x => x.Frames);
            output.WriteLine($"{label}: shop waits 1–{shopEnd - 1}: original {fa} frames, port {fb}; set-up {a[SetUpWait].Frames}/{b[SetUpWait].Frames}" +
                             (field < 0 ? "" : $"; battle field {a[field].Frames}/{b[field].Frames}"));
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} shop waits differ in the counted work: {string.Join(", ", wrong.Take(20))}");
            if (field >= 0)
            {
                battles++;
                // the field's work is exact (Lineup_counts_…): a frame more or less only behind a retrace hidden by the timer phase, on its side
                Assert.True(a[field].Frames == b[field].Frames || HiddenByPhase(a[field], b[field]),
                    $"{label}: battle field {a[field].Frames}/{b[field].Frames} frames, hidden {b[field].Hidden}, poll interrupts {a[field].PollInterrupts}");
            }
        }
        Assert.True(battles >= 2, $"only {battles} battle fields");
        // #262: every key click of the core has its own point in the work, as every other 21A7:0054
        var (clicks, without) = (Run("roboterkauf").Clicks, Run("roboterkauf").ClicksWithoutPoint);
        output.WriteLine($"key clicks {clicks}, without a point of their own {without}");
        Assert.True(clicks > 0 && without == 0, $"{without} of {clicks} key clicks have no point of their own in the work");
    }

    /// <summary>
    /// The battle field and the lineup after it in call 18 of the scenario roboterkauf, weeks 1 to 3 (#429, A063/A070, spur
    /// rechenzeit-phasen part 5): for every wait from the field's on to the last one before the battle (the original's waits in
    /// 0EDE are labelled with k) the counted work of the port equals the original's without hardware interrupts – the field
    /// 1E7E:0004, the preparation 150F:012E, 12C8:000B, the strength panels 0535:078A and the values 08ED, the lineup's set-up
    /// (0BFD with 21AF:022B/00CA, 00B4 with the computers' plans 12C8:003B, 0C88 with 21AF:0412, 21FD:026C, 0B8D), the lineup AI
    /// 12C8 and the loop 0535:012B with its routines. Counter-check (local): 1E7E:07AA and 0535:08ED per player 1 instruction
    /// more → red (week 1: field 1 391 853/1 391 991, the values' wait 102 751/102 755).
    /// </summary>
    // [DIFFERENTIAL] 1E7E:0004 – instruction count per frame in the whole game (weeks 1 to 3, with 150F:012E, 12C8:000B)
    // [DIFFERENTIAL] 0535:078A – instruction count per frame in the whole game (with 07CA)
    // [DIFFERENTIAL] 0535:08ED – instruction count per frame in the whole game (with 0EDE:1EA8, 1F3F)
    // [DIFFERENTIAL] 0535:0BFD – instruction count per frame in the whole game (with 21AF:022B, 00CA)
    // [DIFFERENTIAL] 0535:0C88 – instruction count per frame in the whole game (with 21AF:0412)
    // [DIFFERENTIAL] 0535:012B – instruction count per frame in the whole game (weeks 1 to 3)
    // [DIFFERENTIAL] 12C8:0539 – instruction count per frame in the whole game
    // [DIFFERENTIAL] 0535:00B4 – instruction count per frame in the whole game (with 12C8:003B)
    [GameDataFact]
    public void Lineup_counts_the_work_of_the_original()
    {
        var (original, port) = (Run("roboterkauf").Original, Run("roboterkauf").Port);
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
            for (int i = field; i < end; i++)
                if (a[i].OwnWork != b[i].Work) wrong.Add($"{i - field}: {a[i].OwnWork}/{b[i].Work}");
            long fa = a.Skip(field).Take(end - field).Sum(x => x.Frames), fb = b.Skip(field).Take(end - field).Sum(x => x.Frames);
            output.WriteLine($"{label}: field and lineup waits {field}–{end - 1}: original {fa} frames, port {fb}");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} lineup waits differ in the counted work (index after the field: original/port): {string.Join(", ", wrong.Take(20))}");
            weeks++;
        }
        Assert.True(weeks >= 2, $"only {weeks} lineups");
    }

    /// <summary>
    /// The head of the robot battle 0EDE:0009 in weeks 1 to 3 of the scenario roboterkauf (#429 A063, PR #432): from the first
    /// wait after the entry through the fade-out, the start 0388 with its four panels (20AC, 150F:004C, 051C with its routines),
    /// the palette 1CBB and the fade-in to the first pass, every wait has the original's work (interrupts not counted) and the
    /// same number of frames, the wait after the last panel with the computers' target choice 150F:18A0 included (counted routine
    /// by routine since PR #439, A084 removed; no tolerance). Counter-check (local): without the charges of the head the four
    /// panel waits took 1 frame instead of 2 (21 400–21 800 and 1 133 instructions short).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0388 – instruction count per frame in the whole game (weeks 1 to 3, with 20AC, 150F:004C and 1CBB)
    [GameDataFact]
    public void Battle_head_counts_the_work_of_the_original()
    {
        var (original, port) = (Run("roboterkauf").Original, Run("roboterkauf").Port);
        int weeks = 0;
        for (int w = 1; w < 4; w++)
        {
            string label = $"w{w}c18";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            int start = a.FindIndex(x => x.Label.EndsWith('k'));
            if (start < 0) continue;
            Assert.True(a.Count == b.Count, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            var wrong = new List<string>();
            for (int i = start + 1; i <= start + HeadWaits; i++)
            {
                long diff = a[i].OwnWork - b[i].Work;
                if (diff != 0 || a[i].Frames != b[i].Frames)
                    wrong.Add($"{i - start}: work {a[i].OwnWork}/{b[i].Work}, frames {a[i].Frames}/{b[i].Frames}");
            }
            output.WriteLine($"{label}: battle head waits {start + 1}–{start + HeadWaits}, differing: {string.Join(", ", wrong)}");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} waits of the battle head differ: {string.Join(", ", wrong)}");
            weeks++;
        }
        Assert.True(weeks >= 2, $"only {weeks} battles");
    }

    /// <summary>Waits of the battle head after its entry wait: fade-out 23, the panels 8, the palette 1, fade-in 15, the first pass 1.</summary>
    private const int HeadWaits = 48;

    /// <summary>
    /// The whole robot battle 0EDE:0009 in weeks 1 to 3 of the scenario roboterkauf (#429 A063, PR #439): every pass of the loop
    /// (flip, pause, flags 0362 with the preparation 150F:012E and the flash, the AI's moves 150F:06E4 with the dispatcher 07C2,
    /// the controls, moves and hits 00F1, the move sound 23BA, the field animation 1E7E:0BCA, the objects) and the end (21FD:0665,
    /// 2333, 23AA and 1C2D per player, 0535:06CE) – every wait after the head has the original's work (interrupts not counted)
    /// and the same number of frames. Counter-check (local): without the charges of 00F1 the passes are 600–2 000 instructions
    /// short per wait.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009 – instruction count per frame of the battle loop and its end in the whole game (weeks 1 to 3)
    [GameDataFact]
    public void Battle_passes_count_the_work_of_the_original()
    {
        var (original, port) = (Run("roboterkauf").Original, Run("roboterkauf").Port);
        int weeks = 0, waits = 0;
        for (int w = 1; w < 4; w++)
        {
            string label = $"w{w}c18";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            int start = a.FindIndex(x => x.Label.EndsWith('k'));
            if (start < 0) continue;
            Assert.True(a.Count == b.Count, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            var wrong = new List<string>();
            for (int i = start + HeadWaits + 1; i < a.Count; i++)
            {
                long diff = a[i].OwnWork - b[i].Work;
                if (diff != 0 || a[i].Frames != b[i].Frames)
                    wrong.Add($"{i - start}: work {a[i].OwnWork}/{b[i].Work}, frames {a[i].Frames}/{b[i].Frames}");
                waits++;
            }
            output.WriteLine($"{label}: battle passes waits {start + HeadWaits + 1}–{a.Count - 1} ({a.Count - start - HeadWaits - 1}), " +
                             $"frames original {a.Skip(start + HeadWaits + 1).Sum(x => x.Frames)}, port {b.Skip(start + HeadWaits + 1).Sum(x => x.Frames)}; " +
                             $"differing {wrong.Count}: {string.Join(", ", wrong.Take(30))}");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} waits of the battle passes differ: {string.Join(", ", wrong.Take(30))}");
            weeks++;
        }
        Assert.True(weeks >= 2 && waits > 100, $"only {weeks} battles, {waits} waits");
    }

    /// <summary>
    /// The planting phase 0609:0004 (call 8) of the scenario roboterkauf in weeks 0 to 3 (#429 A063, PR #432): the set-up
    /// 0609:00D6 (palette copy 21FD:026C, 11E7, ranking 0825:06CB, 0160, the board 1BE5 with 1256, 13C5 and 1C83, status 0204,
    /// panels 1EA3, 032A), the wait loop 21FD:0004 (mode 1) and the field loop 0609:03E0 with 0E9E:037A, 21FD:0245, 0609:047B
    /// (with its routines, the computer's choice 135D:000E and 21FD:01BA), 064D with its handlers and their drawing routines,
    /// and 1FE0 count the original's work: every wait that loads nothing has exactly the original's work (interrupts not
    /// counted) and the same number of frames.
    /// </summary>
    // [DIFFERENTIAL] 0609:03E0 – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 21FD:0004 – instruction count per frame in the whole game (mode 1)
    // [DIFFERENTIAL] 135D:000E – instruction count per frame in the whole game (computer turns of the planting)
    // [DIFFERENTIAL] 0609:064D – instruction count per frame in the whole game (with its handlers)
    // [DIFFERENTIAL] 0609:00D6 – instruction count per frame in the whole game (the set-up)
    [GameDataFact]
    public void Planting_counts_the_work_of_the_original() => AssertWork("roboterkauf", 8, 4, 500);

    /// <summary>
    /// The harvest 22A3:02D3 (call 16) of the scenario roboterkauf in weeks 0 to 3 (#429 A063, rechenzeit-folge part 2): the
    /// set-up (board 0609:1BE5, palette, 11E7), the weather notice 22A3:08C1 typed by 0A69:0288/0243/01AD, the panels 0340
    /// (with 0609:1854, 1AC0, 1FCC, 18E5, 1912 and 0874), the collection loop 0426 with 0E9E:037A, 21FD:0245, 04B1, 04DA,
    /// 04F7 (0806, 0609:21BA) and 062E (07C2, 082F, 0874) and the sound calls count the original's work: every wait that loads
    /// nothing has exactly the original's work (interrupts not counted) and the same number of frames.
    /// Counter-check (local): before part 2 (nothing counted) the set-up wait was 26 603 instructions short and 8 to 9 frames
    /// per week fewer.
    /// </summary>
    // [DIFFERENTIAL] 22A3:02D3 – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 22A3:0426 – instruction count per frame in the whole game
    // [DIFFERENTIAL] 22A3:0340 – instruction count per frame in the whole game
    // [DIFFERENTIAL] 22A3:08C1 – instruction count per frame in the whole game (with 0A69:0288)
    [GameDataFact]
    public void Harvest_counts_the_work_of_the_original() => AssertWork("roboterkauf", 16, 4, 300);

    /// <summary>
    /// The catastrophes 111D:0009 (call 4) of the scenario roboterwochen, weeks 0 to 12 (two catastrophes, weeks 6 and 8; #429
    /// A063, rechenzeit-folge part 3): the draw 001E, the ranking, the title screen, the star show 0112 (with its random draws
    /// and pixel reads 23CD:06DE), the kind (0264, 03B7 or 0519 with the column sweeps 07E2, the colours 2295:006D, the flashes
    /// and the field loops with 0609:10D2), the message window 0757 typed by 0A69:0288 and the wait loop 21FD:0004(3), with
    /// the scene's 21FD:037D, 0185 and 0590, count the original's work: every wait that loads nothing has exactly the
    /// original's work (interrupts not counted) and the same number of frames.
    /// Counter-check (local): before part 3 the star show was 106 231 instructions short (3 frames instead of 1) and each
    /// column sweep of 0519 25 322 (6 frames instead of 5).
    /// </summary>
    // [DIFFERENTIAL] 111D:0009 – instruction count per frame in the whole game (two catastrophes)
    // [DIFFERENTIAL] 111D:0112 – instruction count per frame in the whole game
    // [DIFFERENTIAL] 111D:0519 – instruction count per frame in the whole game (with 07E2)
    // [DIFFERENTIAL] 111D:0757 – instruction count per frame in the whole game (with 0A69:0288)
    [GameDataFact]
    public void Catastrophes_count_the_work_of_the_original() => AssertWork("roboterwochen", 4, 13, 500, 2);

    /// <summary>
    /// The second field round 0609:0080 of the contest (call 30) in the scenario roboterkauf (week 2; #429 A083,
    /// rechenzeit-folge part 4): from the round's picture load on, the set-up 0609:00D6, the typed notice of 0609:0204 in the
    /// second round (0A69:0288 with TypewriterCost, fonts 21FD:05DB, 0609:1F04), the panels and the field loop count the
    /// original's work through the contest's field host: every wait that loads nothing has exactly the original's work and
    /// frames. The contest's own logic before the round (1F63:0B03) is not counted yet (A063).
    /// Counter-check (local): before, the round's set-up wait was 30 941 instructions short (8 frames instead of 9) and every
    /// typed character 50 and 53.
    /// </summary>
    // [DIFFERENTIAL] 0609:0204 – instruction count per frame in the whole game (second round, typed notice)
    // [DIFFERENTIAL] 0609:0080 – instruction count per frame in the whole game (the contest's second field round)
    [GameDataFact]
    public void Second_field_round_counts_the_work_of_the_original()
    {
        var (original, port) = (Run("roboterkauf").Original, Run("roboterkauf").Port);
        var a = original.Where(x => x.Label == "w2c30").ToList();
        var b = port.Where(x => x.Label == "w2c30").ToList();
        Assert.True(a.Count == b.Count && a.Count > 1000, $"w2c30: {a.Count} waits in the original, {b.Count} in the port");
        int round = a.FindLastIndex(x => x.Load);
        Assert.True(round > 0, "no picture load of the second field round");
        var differ = new List<string>();
        for (int i = round + 1; i < a.Count; i++)
            if (!a[i].Load && (a[i].OwnWork != b[i].Work || a[i].Frames != b[i].Frames))
                differ.Add($"{i}: work {a[i].OwnWork}/{b[i].Work}, frames {a[i].Frames}/{b[i].Frames}");
        output.WriteLine($"w2c30: second field round from wait {round}, {a.Count - round - 1 - differ.Count} waits equal");
        Assert.True(differ.Count == 0, $"w2c30: the port differs in {string.Join("; ", differ.Take(20))}");
    }

    /// <summary>
    /// The end screens 20B3:0053–0088 (call 19 where the game ends; #429 A063, rechenzeit-folge part 4) in the scenario
    /// h2-h6-partie: the closing picture, the evening with its reveals, the ranking and its wipe, 0825:07C4 and the report
    /// 0825:000A(0) count the original's work (segment 20B3, 21FD:0620/0634/060D, the field routines, the object routines
    /// 21AF:022B/00CA, the pixel reads, random()): every wait that loads nothing has exactly the original's work (interrupts not
    /// counted). Frames (A073, spur rechenzeit-kampf part 1): the end tune's ticks (6 000–22 000 instructions, counted per tick by
    /// <c>FxMusicDriver.TickInstructions</c>) hide a retrace from the poll loop 0D73:00E8 when they run over it, and where that
    /// happens depends on the timer phase, which the port cannot follow (A066). So every stretch between two load pauses takes
    /// the port within the span of the original over <see cref="Phases"/> timer phases (the original repeated from 20B3:008E)
    /// ±<see cref="PhaseSpanTolerance"/> frames (user's measure, 11.–13.12.2026). The cost of every stretch between two calls is
    /// checked by <see cref="EndScreensCostTests"/>, the music ticks by <c>Audio.MusicDriverCostTests</c>.
    /// Counter-check (local): before part 4 every reveal 069A was 2.8 million instructions short (8 instead of 73 to 133
    /// frames) and the march and moves 481–485 per step; without the hidden retrace (ComputingTime.AdvanceTimer) the evening and
    /// ranking (waits 2502–7120) take the port 4 668 frames against 4 678–4 686 → red.
    /// </summary>
    // [DIFFERENTIAL] 20B3:0005 – instruction count per frame in the whole game (the end screens)
    // [DIFFERENTIAL] 20B3:069A – instruction count per frame in the whole game (the reveals of the evening)
    // [DIFFERENTIAL] 20B3:0863 – instruction count per frame in the whole game (the ranking and the wipe 0C05)
    // [DIFFERENTIAL] 0D73:00E8 – frames of the waits with the end tune against the span of the original over the timer phase
    [GameDataFact]
    public void End_screens_count_the_work_of_the_original()
    {
        var (original, starts, port) = (Run(EndScenario).Original, Run(EndScenario).Starts, Run(EndScenario).Port);
        // the RefEmu labels the waits from 20B3:008E on "ende"; the port labels those after inc [4B9A] (20B3:0071: 0825:07C4, the
        // report, the key wait) with the next week
        var a = original.Where(x => x.Label == "ende").ToList();
        var b = port.Where(x => x.Label == "w1c19").Concat(port.Where(x => x.Label == "w2c19")).Take(a.Count).ToList();
        Assert.True(a.Count > 7000 && b.Count == a.Count, $"end screens: {a.Count} waits in the original, {b.Count} in the port");
        var differ = new List<string>();
        int compared = 0;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Load) continue;
            compared++;
            if (a[i].OwnWork != b[i].Work) differ.Add($"{i}: work {a[i].OwnWork}/{b[i].Work}");
        }
        output.WriteLine($"end screens: {compared - differ.Count} of {compared} waits with the original's work");
        Assert.True(differ.Count == 0, $"end screens: the port differs in {string.Join("; ", differ.Take(20))}");

        var start = starts.Single(x => x.End);
        // the keys after 20B3:008E (F10 let go at the end picture, Enter in the last key wait) after the wait before them
        var keys = Run(EndScenario).Events.Where(e => e.T >= a[0].At && e.What.StartsWith("key ")).Select(e =>
        {
            var w = e.What.Split(' ');
            byte code = Convert.ToByte(w[1], 16);
            return (a.FindLastIndex(x => x.At <= e.T), (byte)(w[2] == "up" ? code | 0x80 : code));
        }).ToList();
        Assert.True(keys.Count >= 2, $"{keys.Count} keys in the end screens");
        var replays = Enumerable.Range(0, Phases).Select(k => Replay(start, 0x4000L * k / Phases, a.Count, keys)).ToList();
        Assert.All(replays, r => Assert.True(r.Count >= a.Count, $"a repetition ended at wait {r.Count} before {a.Count}"));
        var outside = new List<string>();
        int stretches = 0;
        for (int from = 0; from < a.Count;)
        {
            int to = a.FindIndex(from + 1, x => x.Load);
            if (to < 0) to = a.Count;
            if (!a[from].Load || to - from > 1)
            {
                int first = a[from].Load ? from + 1 : from;
                var spans = new List<long> { a.Skip(first).Take(to - first).Sum(x => x.Frames) };
                spans.AddRange(replays.Select(r => r.Skip(first).Take(to - first).Sum()));
                long fb = b.Skip(first).Take(to - first).Sum(x => x.Frames), min = spans.Min(), max = spans.Max();
                output.WriteLine($"end screens waits {first}–{to - 1}: original {spans[0]} (span {min}–{max} over {Phases} phases), port {fb}");
                if (fb < min - PhaseSpanTolerance || fb > max + PhaseSpanTolerance)
                    outside.Add($"waits {first}–{to - 1}: port {fb}, original {min}–{max}");
                stretches++;
            }
            from = to;
        }
        Assert.True(stretches >= 3, $"{stretches} stretches between load pauses");
        Assert.True(outside.Count == 0, $"outside the original's span ±{PhaseSpanTolerance}: " + string.Join("; ", outside));
    }

    /// <summary>
    /// The reveals of the evening 20B3:069A (#445): the original draws each cell of a rank row directly on the page shown and
    /// waits for no retrace in between, so the row appears cell by cell over the frames its work takes (about one second).
    /// In the game of the scenario h2-h6-partie the port shows the reveals frame by frame as the RefEmu: the pictures of each
    /// reveal (picture hashes) are paired by content; every picture both show comes on the same display frame relative to the
    /// others (at most <see cref="RevealDrift"/> frames apart), the last one (the whole row) included; the number of pictures is
    /// the same ±<see cref="RevealDrift"/>, at least <see cref="RevealSharedPictures"/> of them are the RefEmu's, and in at least
    /// <see cref="RevealEqualFrames"/> of the frames of a reveal the port shows exactly the RefEmu's picture. Where it does not,
    /// a cell lies on the other side of a frame's start: the timer interrupts of the port have their own phase (A066), and an
    /// interrupt of the end tune is up to 22 000 instructions long (A073), the work of three cells.
    /// Absolute (#454 P3-2): counted from the end of the retrace wait before the entry 069A (the RefEmu) and from the retrace
    /// whose work holds the reveal (the port), the frame most pictures share is the same and every shared picture lies within
    /// <see cref="RevealDrift"/> frames of it (measured: the same in all five reveals, at most 1 apart).
    /// Counter-checks (local): before the fix (#445) the port showed each row in one picture change (no intermediate picture);
    /// with the window of PR #448 ((j + 1) frames and one retrace, the cells one frame early) most pictures lay 1 frame before the
    /// RefEmu's in all five reveals – red (the relative comparison alone stayed green, review P3-2). Without ShowDrawnSoFar in
    /// the frame of the retrace the reveals do not change: that frame shows the work up to the end of its first retrace (4 296
    /// instructions), the first cell comes after 9 785; that mutation is red in
    /// ComputingTimeTests.Writes_to_the_page_shown_appear_in_the_frames_the_work_takes (the colour registers of the report's
    /// wipe, written from the wait's end on, show there).
    /// </summary>
    // [DIFFERENTIAL] 20B3:069A – the pictures shown frame by frame during the reveals (drawn on the page shown, no retrace wait)
    [GameDataFact]
    public void End_screens_reveal_the_rank_rows_picture_by_picture_as_the_original()
    {
        var r = Run(EndScenario);
        var port = r.PortChanges;
        int from = port.ToList().FindIndex(c => c.Label.EndsWith("c19", StringComparison.Ordinal));
        Assert.True(from >= 0, "no picture change of call 19 in the port");
        var original = r.OriginalChanges;
        // the picture shown in a frame: the last change up to it
        static string Shown(IReadOnlyList<Change> changes, long frame)
        {
            int lo = 0, hi = changes.Count - 1, best = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (changes[mid].Frame <= frame) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return best < 0 ? "" : changes[best].Hash;
        }
        var problems = new List<string>();
        int revealsWithChanges = 0;
        foreach (var (entry, exit, waitEnd) in r.Reveals)
        {
            // the pictures of the frames from the reveal's first to the one after its end (the last cell shows then)
            var a = original.Where(c => c.Frame > entry && c.Frame <= exit + 1).ToList();
            if (a.Count == 0) continue;
            revealsWithChanges++;
            // the port's changes up to its first showing of the whole row
            int fin = Enumerable.Range(from, port.Count - from).FirstOrDefault(i => port[i].Hash == a[^1].Hash, -1);
            if (fin < 0)
            {
                problems.Add($"reveal at frame {entry}: the whole row is not shown in the port");
                continue;
            }
            var frameOf = new Dictionary<string, long>();
            for (int i = fin; i >= from && port[fin].Frame - port[i].Frame <= 2 * (exit - entry + 2); i--) frameOf.TryAdd(port[i].Hash, port[i].Frame);
            var offsets = a.Where(c => frameOf.ContainsKey(c.Hash)).Select(c => frameOf[c.Hash] - c.Frame).ToList();
            long anchor = offsets.GroupBy(o => o).OrderByDescending(g => g.Count()).First().Key;
            long drift = offsets.Max(o => Math.Abs(o - anchor));
            int frames = 0, equal = 0;
            for (long f = entry + 1; f <= exit + 1; f++, frames++)
                if (Shown(original, f) == Shown(port, f + anchor)) equal++;
            int portChanges = port.Count(c => c.Frame > entry + anchor && c.Frame <= exit + 1 + anchor);
            // absolute (#454 P3-2): the port's retrace whose work holds the reveal (the last one up to its first shared picture)
            // against the end of the RefEmu's retrace wait before the entry 069A; the RefEmu's first picture after that wait's
            // end is the port's frame of the retrace
            long firstShared = a.Where(c => frameOf.ContainsKey(c.Hash)).Min(c => frameOf[c.Hash]);
            long retrace = r.Port.Where(w => w.Video >= 0 && w.Video <= firstShared).Max(w => w.Video);
            long absolute = retrace - (waitEnd + 1);
            long apart = offsets.Max(o => Math.Abs(o - absolute));
            output.WriteLine($"reveal frames {entry}–{exit}: original {a.Count} pictures, port {portChanges}; {offsets.Count} shared, " +
                             $"drift {drift}; {equal} of {frames} frames with the same picture; most at {anchor - absolute} " +
                             $"frames from the wait's end before the entry, all within {apart}");
            if (anchor != absolute || apart > RevealDrift)
                problems.Add($"reveal at frame {entry}: most pictures {anchor - absolute} frames off the wait's end, up to {apart}");
            if (drift > RevealDrift || Math.Abs(frameOf[a[^1].Hash] - a[^1].Frame - anchor) > RevealDrift)
                problems.Add($"reveal at frame {entry}: drift {drift}");
            if (equal < RevealEqualFrames * frames)
                problems.Add($"reveal at frame {entry}: {equal} of {frames} frames with the RefEmu's picture");
            if (offsets.Count < RevealSharedPictures * a.Count || Math.Abs(portChanges - a.Count) > RevealDrift)
                problems.Add($"reveal at frame {entry}: {portChanges} pictures in the port, {a.Count} in the original, {offsets.Count} shared");
            from = fin;
        }
        Assert.True(revealsWithChanges >= 4, $"{revealsWithChanges} reveals with picture changes of {r.Reveals.Count}");
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    /// <summary>
    /// The page copies 0A96:0C3F → 0B67:0299 onto the page shown (#454 P3-1): in the game of the scenario h2-h6-partie every copy
    /// in a retrace's work that takes the original more than one frame (here the menu, the stations, the harvest in weeks 0 and
    /// 1, the purchase) appears in the port on the same display frame after the work's start as in the RefEmu: the RefEmu takes
    /// its picture at the end of a vertical retrace (PcMachine.FrameNumber), so the copy shows from the first picture after it;
    /// the port's j-th frame after a retrace shows what is drawn up to j frames and one retrace after that retrace's start
    /// (ComputingTime.ShowDrawnSoFar), the work's last frame included; what the work draws after that frame's retrace, the
    /// port shows with the next retrace, as the RefEmu shows it in its first picture after the wait's end (#461). So every
    /// copy is compared, also those the RefEmu shows only after the frame of the wait's end (the trade's three, the stations
    /// of week 1) or in it before another page (Fat Mike, the end screens), which PR #456 left out (the last frame showed the
    /// work's whole picture there, [APPROX], removed).
    /// Counter-checks (local): with the window of PR #448 (one frame more, (j + 1) frames and one retrace) every compared copy
    /// came one frame early (harvest week 0: 10 frames after the picture before instead of 11, then 2 instead of 1) – red;
    /// with the last frame showing the whole picture (PR #456) the trade's copies came one frame early – red; with the start
    /// address of a flip only from the next retrace on (ComputingTime.ShowPage left out) the purchase's copy of week 0, whose
    /// work ends with its flip inside a retrace, came one frame late – red.
    /// </summary>
    // [DIFFERENTIAL] 0A96:0C3F – the frame the page copy onto the page shown appears on (drawn during a retrace's work)
    // [DIFFERENTIAL] 23CD:30E9 – a flip in the course of the retrace that ends the work shows in that retrace's picture
    [GameDataFact]
    public void Page_copies_appear_on_the_frame_of_the_original()
    {
        var r = Run(EndScenario);
        var port = r.PortChanges;
        var original = r.OriginalChanges;
        var problems = new List<string>();
        int from = 0, compared = 0, last = 0;
        foreach (var (label, frame, waitEnd, load, nextWaitEnd, _) in r.PageCopies)
        {
            // only copies in a work longer than a frame without a load before them (load pauses are shorter in the port, A064);
            // the RefEmu shows the copy in the first picture taken after it
            if (waitEnd < 0 || frame == waitEnd || load || original.FirstOrDefault(c => c.Frame == frame + 1) is not { } shown) continue;
            int i = Enumerable.Range(from, port.Count - from).FirstOrDefault(k => port[k].Hash == shown.Hash, -1);
            if (frame + 1 > nextWaitEnd) last++;
            if (i < 0)
            {
                problems.Add($"{label} copy at frame {frame}: picture {shown.Hash} not shown in the port");
                continue;
            }
            from = i;
            // the port's retrace whose work holds the copy: the last one starting before the picture
            long v = r.Port.Where(w => w.Video >= 0 && w.Video < port[i].Frame).Max(w => w.Video);
            long expected = frame - waitEnd, actual = port[i].Frame - v;
            output.WriteLine($"{label} copy: original frame {frame + 1} ({expected} after the wait's end {waitEnd} + 1), port {port[i].Frame} ({actual} after its retrace {v})");
            if (actual != expected) problems.Add($"{label} copy at frame {frame}: port {actual} frames after the work's start, original {expected}");
            compared++;
        }
        output.WriteLine($"{compared} copies compared, {last} of them shown by the RefEmu after the frame of the wait's end");
        Assert.True(compared >= 10 && last >= 3, $"{compared} page copies compared, {last} after the frame of the wait's end");
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    /// <summary>
    /// The opening wipe of the week report 0825:09C9 (#461 P3-2): after the last retrace wait of 21FD:0590 (0B67:028F) the
    /// original draws its 320 column pairs on the page shown, each executed at once (0A96:06A8), the first about a hundred
    /// instructions after the wait's end (RefEmu, h2-h6-partie week 0: 98), so the picture taken at the end of that retrace
    /// already shows the first nine pairs. In the game of the scenario h2-h6-partie every picture of the wipe's first
    /// <see cref="WipeFrames"/> frames the port shows too comes on the same frame after the wipe's first picture as in the
    /// RefEmu, the first picture itself included (weeks 0 and 1; at least two shared pictures, one of them at least ten frames
    /// in). Before the fix the core charged the own instructions of all passes up to the first palette step 21FD:03EB (192
    /// passes, 7 802 instructions) before the scene drew the first pair: the port's first picture came a frame late with 93
    /// rows instead of 18, and the wipe's first picture was missing (week 0: picture 446A… 12 frames after the first in the
    /// RefEmu, 11 in the port) – red.
    /// </summary>
    // [DIFFERENTIAL] 0825:09C9 – the frames of the opening wipe's pictures from its first column pair on
    [GameDataFact]
    public void Report_wipe_shows_its_pictures_on_the_frames_of_the_original()
    {
        var r = Run(EndScenario);
        var problems = new List<string>();
        int weeks = 0;
        foreach (string label in new[] { "w0c3", "w1c3" })
        {
            var a = r.OriginalChanges.Where(c => c.Label == label).ToList();
            var b = r.PortChanges.Where(c => c.Label == label).ToList();
            if (a.Count == 0 || b.Count == 0)
            {
                problems.Add($"{label}: {a.Count} pictures in the RefEmu, {b.Count} in the port");
                continue;
            }
            weeks++;
            var shared = new List<string>();
            long furthest = -1;
            foreach (var c in a.Where(c => c.Frame - a[0].Frame < WipeFrames))
            {
                if (b.FirstOrDefault(d => d.Hash == c.Hash) is not { } d) continue;
                long da = c.Frame - a[0].Frame, db = d.Frame - b[0].Frame;
                shared.Add($"{c.Hash[..4]} {da}/{db}");
                if (da != db) problems.Add($"{label}: picture {c.Hash} {da} frames after the wipe's first in the RefEmu, {db} in the port");
                furthest = Math.Max(furthest, da);
            }
            output.WriteLine($"{label}: RefEmu first {a[0].Frame} ({a[0].Hash}), port first {b[0].Frame} ({b[0].Hash}); shared (RefEmu/port frames after the first): {string.Join(", ", shared)}");
            if (shared.Count < 2 || furthest < 10) problems.Add($"{label}: {shared.Count} shared pictures, the furthest {furthest} frames in");
        }
        Assert.True(weeks == 2, $"{weeks} week reports with a wipe");
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    /// <summary>
    /// The pixels of the opening wipe 0825:09C9 on the page shown (#468, hint of the review of PR #462): in every work of the
    /// wipe (weeks 0 and 1 of h2-h6-partie, RefEmu: 37 056 pixels of the line routine 23CD:378B in the 499 039 own
    /// instructions up to the first palette step, 6 344–6 400 between the steps), the port writes the same pixels in the same
    /// order, each at the original's own instruction of the work (interrupts not counted) within <see cref="LineWriteLag"/>. So the column pairs, their colour and
    /// page are the original's; the pictures between the first and the 446A… twelve frames later differ from the RefEmu's only in
    /// the pixels of the line in progress at the frame's end (5 to 24 of one diagonal, week 0): where the work stands then
    /// depends on the timer interrupts before it – their phase (A066) and their length: the port's wipe starts about two
    /// seconds earlier (no load pause for the report's picture, A064) while effect 1, started with the key, is still playing, so each tick
    /// of the effect machine takes 189 instead of 168 instructions. The original's own pictures differ in the same way with
    /// another timer phase (two or three variants per frame over 64 phases, local probe in PR #469).
    /// </summary>
    // [DIFFERENTIAL] 23CD:378B – the instruction of every pixel of the report's wipe on the page shown
    [GameDataFact]
    public void Report_wipe_draws_every_pixel_at_the_instruction_of_the_original()
    {
        var r = Run(EndScenario);
        int weeks = 0;
        foreach (string label in new[] { "w0c3", "w1c3" })
        {
            var a = r.OriginalLineWrites.Where(x => x.Label == label).ToList();
            var b = r.PortShownWrites.Where(x => x.Label == label).ToList();
            // every work of the wipe: the one up to its first palette step and those between the steps
            var waitsOfWipe = a.Select(x => x.Wait).Distinct().ToList();
            Assert.True(a.Count > 80_000 && waitsOfWipe.Count >= 8, $"{label}: {a.Count} pixels of the wipe in {waitsOfWipe.Count} works of the original");
            var wrong = new List<string>();
            long min = long.MaxValue, max = long.MinValue;
            foreach (int wait in waitsOfWipe)
            {
                var wa = a.Where(x => x.Wait == wait).ToList();
                var wb = b.Where(x => x.Wait == wait).ToList();
                Assert.True(wa.Count == wb.Count, $"{label}: {wa.Count} pixels on the page shown in the original's work before wait {wait}, {wb.Count} in the port's");
                for (int i = 0; i < wa.Count; i++)
                {
                    long lag = wb[i].Work - wa[i].Work;
                    min = Math.Min(min, lag);
                    max = Math.Max(max, lag);
                    if (wa[i].Offset != wb[i].Offset || lag < 0 || lag > LineWriteLag)
                        wrong.Add($"wait {wait} pixel {i}: offset {wa[i].Offset:X4}/{wb[i].Offset:X4} at {wa[i].Work}/{wb[i].Work}");
                }
            }
            output.WriteLine($"{label}: {a.Count} pixels in the works before waits {string.Join(" ", waitsOfWipe)}, the port's instruction {min}–{max} after the original's");
            Assert.True(wrong.Count == 0, $"{label}: {wrong.Count} pixels differ (original/port): {string.Join(", ", wrong.Take(10))}");
            weeks++;
        }
        Assert.True(weeks == 2, $"{weeks} wipes");
    }

    /// <summary>
    /// Instructions a pixel of a line may come later in the port than in the original: the port charges a pixel's loop
    /// (11 or 13 instructions of 23CD:3821) before its write, the original writes at the fourth; the line's 67 instructions
    /// outside the loop come before the first pixel, the original runs the last 10 of them after the loop.
    /// </summary>
    // Write times within a line: the order and the sum per line are the original's, the time of a pixel lags it by up to 26
    // instructions (RefEmu, the report's wipe).
    private const int LineWriteLag = 30;

    /// <summary>
    /// The palette steps 2295:00C5 (#461 P3-1): after its retrace wait the routine writes the 256 colour registers for 6 671
    /// instructions, longer than the retrace (4 296), so the RefEmu's picture taken at the end of that retrace shows the
    /// palette half written and the next picture the whole. In the game of the scenario h2-h6-partie (fades and blends of the
    /// planting, stations, harvest, trade, Fat Mike and the purchase, the report's wipe) at least
    /// <see cref="HalfStepsShown"/> of the RefEmu's half-written pictures (a change in the picture right after the wait's end
    /// and another in the next) the port shows too, each followed by its next change one frame later, and every one of them on
    /// the same frame after the RefEmu picture before it that the port shows too (±0).
    /// Before the fix the port showed none of them: in a work of one frame the frame of the retrace showed the work's whole
    /// picture, the steps came one frame early and without the half-written palette – red (0 shown).
    /// </summary>
    // [DIFFERENTIAL] 2295:00C5 – the half-written palette in the picture after the retrace wait, the whole one in the next
    [GameDataFact]
    public void Palette_steps_show_half_written_as_the_original()
    {
        var r = Run(EndScenario);
        var a = r.OriginalChanges;
        var b = r.PortChanges;
        var frameOfA = new Dictionary<long, int>();
        for (int i = 0; i < a.Count; i++) frameOfA[a[i].Frame] = i;
        int candidates = 0, shown = 0, from = 0;
        var problems = new List<string>();
        var missing = new List<string>();
        foreach (var (label, waitEnd) in r.PaletteSteps)
        {
            // a half-written picture: a change right after the wait's end, followed by another change one frame later
            if (!frameOfA.TryGetValue(waitEnd + 1, out int h) || !frameOfA.TryGetValue(waitEnd + 2, out int f) || h == 0) continue;
            candidates++;
            int j = Enumerable.Range(from, b.Count - from).FirstOrDefault(k => b[k].Hash == a[h].Hash && k + 1 < b.Count, -1);
            if (j < 0)
            {
                missing.Add($"{label}@{waitEnd}");
                continue;
            }
            from = j;
            shown++;
            if (b[j + 1].Frame - b[j].Frame != a[f].Frame - a[h].Frame)
                problems.Add($"{label} step at {waitEnd}: next picture {b[j + 1].Frame - b[j].Frame} frames after the half");
            // the RefEmu picture before it that the port shows too, the last one before the half picture
            for (int k = h - 1; k >= 0 && a[h].Frame - a[k].Frame <= 60; k--)
            {
                int m = Enumerable.Range(0, j).LastOrDefault(x => b[x].Hash == a[k].Hash, -1);
                if (m < 0) continue;
                if (a[h].Frame - a[k].Frame != b[j].Frame - b[m].Frame)
                    problems.Add($"{label} step at {waitEnd}: {a[h].Frame - a[k].Frame} frames after the picture before in the RefEmu, {b[j].Frame - b[m].Frame} in the port");
                break;
            }
        }
        output.WriteLine($"{r.PaletteSteps.Count} palette steps, {candidates} half-written pictures in the RefEmu, {shown} shown by the port; not shown: {string.Join(" ", missing)}; {string.Join("; ", problems)}");
        Assert.True(candidates >= 20, $"{candidates} half-written pictures");
        Assert.True(shown >= HalfStepsShown * candidates, $"{shown} of {candidates} half-written pictures shown by the port");
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    /// <summary>Share of the RefEmu's half-written palette pictures the port shows too (A066: a step on another side of a retrace).</summary>
    private const double HalfStepsShown = 0.9;

    /// <summary>Frames of the opening wipe compared from its first picture on (its column pairs up to the first palette step: 12).</summary>
    private const long WipeFrames = 16;

    /// <summary>Frames a picture of a reveal may lie apart from the original's (A066: own timer phase; user ±2 frames).</summary>
    private const long RevealDrift = 2;

    /// <summary>
    /// Share of the frames of a reveal in which the port shows exactly the RefEmu's picture (measured 79–97 % in the five reveals).
    /// </summary>
    private const double RevealEqualFrames = 0.75;

    /// <summary>Share of the RefEmu's pictures of a reveal the port shows too (measured 72–94 %).</summary>
    private const double RevealSharedPictures = 0.7;

    /// <summary>
    /// The stations phase 1B03:0009 (call 11) of the scenario roboterkauf in weeks 0 to 3 (#429 A063, spur rechenzeit-phasen
    /// part 1): the station values 0079, the objects 148B, the fade-out, the star field 1178 (400 random draws and 200 pixel
    /// reads in one wait), the palette and fade-in, the choice 00D4 (new stations with 0E31:023D, marks, pirates, cursors, the
    /// loop 02C0 with the computers' choice 05E7/0632, 0E9E:000E, 0413, 04D4, 0548, 12D7), the flight 0705 (messages 10EA typed
    /// by 0A69:0243, rocket lines, the schedule 0849, the flight loop 08ED with 0CCF, 0B7A, 0BE7, the pirates 0A62, the flash
    /// 0C89), the flash-out 0CAC, the lost fields 0E11 with 0609:10D2 and the bonuses 0EA9 count the original's work: every wait
    /// that loads nothing has exactly the original's work (interrupts not counted) and the same number of frames (at most
    /// <see cref="HiddenRetraceWaits"/> per week one frame off behind a hidden retrace).
    /// Counter-check (local): before part 1 none of 1B03 was counted – the star field took 2 frames instead of 7 (241 622
    /// instructions short), 700–1 100 waits per week were short; with the loop increment of the bonuses charged before a pass's
    /// message (one wait early) the first typed character of the gem bonus in week 3 had 3 instructions too many.
    /// </summary>
    // [DIFFERENTIAL] 1B03:0009 – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 1B03:1178 – instruction count per frame in the whole game (the star field)
    // [DIFFERENTIAL] 1B03:08ED – instruction count per frame in the whole game (the flight loop with 0BE7)
    // [DIFFERENTIAL] 1B03:02C0 – instruction count per frame in the whole game (the choice)
    // [DIFFERENTIAL] 1B03:0EA9 – instruction count per frame in the whole game (with 10EA and 0A69:0243)
    [GameDataFact]
    public void Stations_count_the_work_of_the_original() => AssertWork("roboterkauf", 11, 4, 700);

    /// <summary>
    /// The purchase 08CF:0004 (call 29) of the scenario roboterkauf in weeks 0 to 3 (#429 A063, spur rechenzeit-phasen part 2):
    /// the layout 0082, the countdown 21FD:04E5, the street 1348 (0609:1ED9, 1256, the border 13C5 with its random draws, the
    /// decoration 15F5, the shops 15C6, 1981, the clock 18B5, the draw 161F, the price line 1543 with LXMUL and LDIV), the ranks,
    /// the players 00CD (0609:1879, 1AC0, 1FCC, 21FD:060D) and the shop loop 01BD with 0E9E:037A, the street 029A (0609:1FE0,
    /// the computer's choice 03E5 with 0DEF, 05F1, 0AF0, 0914), the shops 04BA, 069F, 09F1, the lotto 0CD5 with 0E53, the draw
    /// 0F4D, the blinking 115C, the countdown tick 21FD:04F9 with 21FD:0245 and the clock 1935, then 0609:21BA and 21AF:000D count
    /// the original's work: every wait that loads nothing has exactly the original's work (interrupts not counted) and the same
    /// number of frames (at most <see cref="HiddenRetraceWaits"/> per week one frame off behind a hidden retrace).
    /// Weeks 0 to 2: the original's run ends after 900 s in the purchase of week 3 (its first 1 339 waits are equal as well; the
    /// port, with its shorter load pauses, gets further).
    /// Counter-check (local): before part 2 the street's set-up wait was 21 661–23 128 instructions short (7 frames instead of
    /// 8) and every pass of the shop loop 10 to 3 000; with 0609:1256 charged without 0609:1F04 the set-up wait is 18 short.
    /// </summary>
    // [DIFFERENTIAL] 08CF:0004 – instruction count per frame in the whole game (weeks 0 to 2)
    // [DIFFERENTIAL] 08CF:01BD – instruction count per frame in the whole game (the shop loop)
    // [DIFFERENTIAL] 08CF:1348 – instruction count per frame in the whole game (the street's set-up)
    // [DIFFERENTIAL] 08CF:0F4D – instruction count per frame in the whole game (the draw)
    [GameDataFact]
    public void Purchase_counts_the_work_of_the_original() => AssertWork("roboterkauf", 29, 3, 1000);

    /// <summary>
    /// The extra phase 1DEF:000C (call 24) of the scenario roboterkauf (week 3; #429 A063, spur rechenzeit-phasen part 3): the
    /// decision 00DB, the notice 0105 (0609:1ED9, 1256, the typewriter 0A69:0288), the board 0173, 01AF, 020E, 0227 (the border
    /// 0609:13C5, the cells 0308, 0609:1912), the players 03CD (0609:1FCC), the walk 04A9 with 0E9E:037A, 21FD:0245, 0609:1FE0,
    /// the pick-ups 0651 with 06F8, the computers' direction 07AD and 0609:215E, the wait loop 21FD:0004(0), 0609:21BA and the
    /// credit 0751 count the original's work: every wait that loads nothing has exactly the original's work (interrupts not
    /// counted) and the same number of frames (at most <see cref="HiddenRetraceWaits"/> per week one frame off behind a hidden
    /// retrace; week 3 has one each way).
    /// Counter-check (local): before part 3 the board's set-up wait was 5 634 instructions short and every typed character 50 or
    /// 53, every pass of the walk 10 to 900.
    /// </summary>
    // [DIFFERENTIAL] 1DEF:000C – instruction count per frame in the whole game (week 3)
    // [DIFFERENTIAL] 1DEF:04A9 – instruction count per frame in the whole game (the walk)
    // [DIFFERENTIAL] 1DEF:0227 – instruction count per frame in the whole game (the board)
    [GameDataFact]
    public void Extra_phase_counts_the_work_of_the_original() => AssertWork("roboterkauf", 24, 4, 1000, 1);

    /// <summary>
    /// The week incidents 17CB:0005 (call 9) of the scenario roboterkauf (week 2; #429 A063, spur rechenzeit-phasen part 4): the
    /// ranking 0825:06CB, the takeover 04D7, the money incident 001E with 02BD/039D and 047E, the harvest loss 0736 with
    /// 22A3:0750, the window 0986 (0609:1ED9, 1256, 21FD:026C, 05DB), the text 09E0 with the typewriter 0A69:0288, the emblems
    /// 0609:1879, the sounds and the wait loop 21FD:0004(0); the scene charges the fades, delays, flips and the number text
    /// 2295:0001: every wait that loads nothing has exactly the original's work and frames, the first wait included: it holds the
    /// tail of call 8 after its last frame (the returns of 0609:03E0, 00D6 and 0004, the settlement 0609:0FA9, the week loop's
    /// call; counted since spur rechenzeit-phasen part 5, before 52 instructions short).
    /// Counter-check (local): before part 4 the window's wait was short and every typed character, sound and emblem too.
    /// </summary>
    // [DIFFERENTIAL] 17CB:0005 – instruction count per frame in the whole game (week 2)
    // [DIFFERENTIAL] 0609:0FA9 – instruction count per frame in the whole game (week 2, the first wait of call 9)
    [GameDataFact]
    public void Incidents_count_the_work_of_the_original() => AssertWork("roboterkauf", 9, 4, 900, 1, first: 0);

    /// <summary>
    /// The trade 0B9F:0002 (call 23) of the scenario roboterkauf in weeks 0 to 3 (#429 A063, rechenzeit-folge part 5): the core
    /// (0B9F, 0C29 with its drawing routines), the trading computer's per-frame entries and 141D:021A, the scene's output (the
    /// stock heaps 0C29:1163/127E, the bars 146B, the transition with 21FD:0590, markers, numbers, lists, flips, fades) count the
    /// original's work: every wait that loads nothing has exactly the original's own work (interrupts not counted), the wait per
    /// ware in which the original plans the computers' bids 141D:0464 included (counted routine by routine since PR #439, A088
    /// removed; its own instructions measured from 141D:0464 to the return 0C29:007A are reported). One exception (review P3-2,
    /// PR #434): at most <see cref="TradePhaseWaits"/> waits per week with exactly the original's own work that end one frame
    /// earlier or later at a frame boundary (the interrupts of the original run in another phase, A066; week 3 has two).
    /// A week's frames lie within ±2 of the original's (user's measure for movements, PR #434).
    /// Counter-check (local): before part 5's rest the game's trade counted none of the core's own instructions (the step's
    /// load recorder dropped the cost counter): the role choice was 332–353 instructions short per frame, the bidding 1 157–1 178;
    /// the call instruction before 141D:0464 not charged (Trade.cs C(host, 0) before StartBidding) → red in every bid plan wait;
    /// without the charges of 0464 (PR #439) the bid plan waits are 15 000–17 300 instructions short.
    /// </summary>
    // [DIFFERENTIAL] 0B9F:0002 – instruction count per frame in the whole game (weeks 0 to 3)
    // [DIFFERENTIAL] 0C29:0086 – instruction count per frame in the whole game (with 141D:021A and the heaps 0C29:1163)
    // [DIFFERENTIAL] 0B9F:080C – instruction count per frame in the whole game (with 21FD:0590)
    // [DIFFERENTIAL] 0C29:015C – instruction count per frame in the whole game (the role choice)
    // [DIFFERENTIAL] 0C29:01B7 – instruction count per frame in the whole game (the bidding)
    [GameDataFact]
    public void Trade_counts_the_work_of_the_original()
    {
        var (original, port) = (Run("roboterkauf").Original, Run("roboterkauf").Port);
        int plans = 0;
        long planMin = long.MaxValue, planMax = 0;
        for (int w = 0; w < 4; w++)
        {
            string label = $"w{w}c23";
            var a = original.Where(x => x.Label == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            Assert.True(a.Count == b.Count && a.Count > 1000, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            var differ = new List<string>();
            int compared = 0, phase = 0;
            for (int i = 1; i < a.Count; i++)
            {
                if (a[i].Load) continue;
                compared++;
                if (a[i].BidPlan)
                {
                    plans++;
                    planMin = Math.Min(planMin, a[i].BidPlanWork);
                    planMax = Math.Max(planMax, a[i].BidPlanWork);
                }
                bool work = a[i].OwnWork == b[i].Work;
                bool frames = a[i].Frames == b[i].Frames;
                if (work && !frames && Math.Abs(a[i].Frames - b[i].Frames) == 1) { phase++; frames = true; }
                if (!work || !frames)
                    differ.Add($"{i}: work {a[i].OwnWork}/{b[i].Work}, frames {a[i].Frames}/{b[i].Frames}");
            }
            long fa = a.Skip(1).Where(x => !x.Load).Sum(x => x.Frames), fb = b.Skip(1).Zip(a.Skip(1)).Where(x => !x.Second.Load).Sum(x => x.First.Frames);
            output.WriteLine($"{label}: {compared - differ.Count} of {compared} waits with the original's work and frames " +
                             $"({phase} one frame off at the boundary); frames {fa}/{fb}");
            Assert.True(differ.Count == 0, $"{label}: the port differs in {string.Join("; ", differ.Take(20))}");
            Assert.True(phase <= TradePhaseWaits, $"{label}: {phase} waits one frame off");
            Assert.True(Math.Abs(fa - fb) <= 2, $"{label}: frames {fb} against {fa}");
        }
        output.WriteLine($"bid plans 141D:0464: {plans}, {planMin}–{planMax} own instructions each (counted in the port)");
        Assert.True(plans >= 4, $"only {plans} bid plans");
    }

    /// <summary>Waits per week of the trade that may end one frame off with the original's own work (interrupt phase).</summary>
    private const int TradePhaseWaits = 2;

    /// <summary>Every wait of <paramref name="call"/> in the first weeks that loads nothing with the original's work and frames.</summary>
    /// <remarks>
    /// With <paramref name="minWeeks"/> set, weeks in which the call returns at once (no wait in either run) are skipped and at
    /// least that many weeks must have waits.
    /// </remarks>
    /// <summary>
    /// Fat Mike 1F63:000F (call 26) of the scenarios roboterkauf (weeks 0 to 3) and wochen (weeks 0 to 2; #429 A063, spur rechenzeit-kampf part 5): the
    /// scene 0D24 with the palette 21FD:026C, the objects 1247/13FE/143E, the scale 01B2 (0C82, 0E5C, 0EC7, 21FD:060D), the
    /// typed notice, the blinking 0305 with 104B, the prices 0390, the slides 147B, the offers 04D8 with the indicator 113E,
    /// 0E9E:037A, 21FD:0245, the computers' choice 064A, the payments (0A69:004D, 0EC7, 0E8F, 21A7:0054) and 1185, the
    /// indicator 0F84 with 0FDF, the verdicts 0711 with 0A8A and the punishment 079A/08DA count the original's work: every wait
    /// that loads nothing has exactly the original's work and frames.
    /// Counter-check (local): before part 5 Fat Mike's own logic was not counted at all – 300 to 540 waits per week were short
    /// (the scene's wait 6 700 instructions, every offer frame 910–1 000, every bar step 206, every slide step 146–176), the
    /// frames happened to be equal.
    /// </summary>
    // [DIFFERENTIAL] 1F63:000F – instruction count per frame in the whole game (two games)
    // [DIFFERENTIAL] 1F63:04D8 – instruction count per frame in the whole game (with 064A, 0EC7, 0E8F, 1185)
    // [DIFFERENTIAL] 1F63:01B2 – instruction count per frame in the whole game (with 0C82, 0E5C, 0EC7)
    // [DIFFERENTIAL] 1F63:147B – instruction count per frame in the whole game (with 143E)
    [GameDataFact]
    public void Fat_Mike_counts_the_work_of_the_original()
    {
        AssertWork("roboterkauf", 26, 4, 800);
        AssertWork("wochen", 26, 3, 800);
    }

    /// <summary>
    /// The contest 1F63:0B03 (call 30) of the scenario roboterkauf in week 2 (#429 A063, spur rechenzeit-kampf part 5): the
    /// scene 0D24, the scale 01B2 in the contest (0F46 for players left out), the heading 0A69:0243 typed by the core's
    /// typewriter counts, the font 21FD:05DB, the flashing 11AD with 2295:006D and the sounds, the prizes (0A96:05FB or 0525,
    /// 21FD:060D, 21FD:0185) and the wait loop count the original's work up to the second field round (which
    /// <see cref="Second_field_round_counts_the_work_of_the_original"/> checks from its picture load on): every wait that loads
    /// nothing has exactly the original's work and frames.
    /// Counter-check (local): before part 5 113 waits of the contest were short (the scene's wait 6 256 instructions, every
    /// typed character 50–53, every flash 99–101); with the loop's increment charged before the winner's delay (one
    /// instruction early) two waits differ by 1 → red.
    /// </summary>
    // [DIFFERENTIAL] 1F63:0B03 – instruction count per frame in the whole game (week 2)
    // [DIFFERENTIAL] 1F63:11AD – instruction count per frame in the whole game
    [GameDataFact]
    public void Contest_counts_the_work_of_the_original() => AssertWork("roboterkauf", 30, 4, 1000, 1);

    private void AssertWork(string scenario, int call, int weeks, int minWaits, int? minWeeks = null, int first = 1)
    {
        var (original, port) = (Run(scenario).Original, Run(scenario).Port);
        int seen = 0;
        for (int w = 0; w < weeks; w++)
        {
            string label = $"w{w}c{call}";
            var a = original.Where(x => x.Label == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            if (minWeeks is not null && a.Count == 0 && b.Count == 0) continue;
            seen++;
            Assert.True(a.Count == b.Count && a.Count > minWaits, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            var differ = new List<string>();
            int compared = 0, phase = 0;
            long fa = 0, fb = 0;
            for (int i = first; i < a.Count; i++)
            {
                if (a[i].Load) continue;
                compared++;
                fa += a[i].Frames;
                fb += b[i].Frames;
                if (HiddenByPhase(a[i], b[i]))
                {
                    phase++;
                    continue;
                }
                if (a[i].OwnWork != b[i].Work || a[i].Frames != b[i].Frames)
                    differ.Add($"{i}: work {a[i].OwnWork}/{b[i].Work}, frames {a[i].Frames}/{b[i].Frames}");
            }
            output.WriteLine($"{label}: {compared - differ.Count - phase} of {compared} waits with the original's work and frames, " +
                             $"{phase} ±1 behind a hidden retrace (frames {fa}/{fb})");
            Assert.True(differ.Count == 0, $"{label}: the port differs in {string.Join("; ", differ.Take(20))}");
            Assert.True(phase <= HiddenRetraceWaits && Math.Abs(fa - fb) <= PhaseSpanTolerance,
                $"{label}: {phase} waits ±1 behind a hidden retrace, frames {fa}/{fb}");
        }
        Assert.True(seen >= (minWeeks ?? weeks), $"only {seen} weeks with call {call}");
    }

    /// <summary>
    /// A wait with exactly the original's work that takes one frame more or less because an interrupt hid a retrace from the poll
    /// loop 0D73:00E8 in one of the two runs (the port: <c>ComputingTime.HiddenRetraces</c>; the original: interrupts in its
    /// poll loop longer than a retrace) – which wait that hits depends on the timer phase, which the port cannot follow (A066,
    /// A073). At most <see cref="HiddenRetraceWaits"/> such waits per week, and the week's frames within
    /// ±<see cref="PhaseSpanTolerance"/>.
    /// </summary>
    // Directed (review P3-2 of PR #440): a retrace hidden in the port makes the port's wait one frame longer, one hidden in the
    // original (interrupts in its poll loop longer than a retrace) the original's.
    private static bool HiddenByPhase(Wait a, Wait b) =>
        a.OwnWork == b.Work
        && ((b.Hidden > 0 && b.Frames == a.Frames + 1) || (a.PollInterrupts > RetraceLength && a.Frames == b.Frames + 1));

    /// <summary>Instructions of a vertical retrace in the RefEmu (45 of 449 lines of 17 045 PIT clocks).</summary>
    private const long RetraceLength = 17045 * 45 / 449 * 3_000_000L / 1_193_182;

    /// <summary>Waits per week that may differ by one frame behind a hidden retrace (<see cref="HiddenByPhase"/>).</summary>
    private const int HiddenRetraceWaits = 2;

    /// <summary>
    /// Repeats the original from <paramref name="start"/> with the next timer interrupt <paramref name="shift"/> PIT clocks
    /// after it (the program sets the PIT only at 27C6:03A7, so the phase of its interrupts is the time since the start) and
    /// returns the frames of every wait from <see cref="PhaseStart.Index"/> on, as <see cref="Original"/> counts them, up to
    /// the wait <paramref name="stop"/> (exclusive) or, for a lineup, up to the battle 0EDE:0009.
    /// </summary>
    private static List<long> Replay(PhaseStart start, long shift, int stop, IReadOnlyList<(int Wait, byte Scancode)>? keys = null)
    {
        var p = Traders.RefEmu.OriginalProgram.Resume(TestGameData.DosDir, start.Snapshot).CorrectSideChoice();
        var m = p.Machine;
        NextTimerIrq.SetValue(m, m.Now + shift);
        var frames = new List<long>();
        long exitFrame = start.ExitFrame;
        bool done = false;
        m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
        {
            long frame = mm.FrameNumber;
            frames.Add(frame - exitFrame);
            exitFrame = frame;
            // the keys of the original run after the same wait (DosboxProbe's script by time, here by the wait)
            foreach (var k in keys ?? []) if (k.Wait == start.Index + frames.Count - 1) mm.ScheduleScancode(mm.Seconds, k.Scancode);
            if (start.Index + frames.Count >= stop) done = true;
        });
        if (start.Lineup) m.AddCodeHook(p.Segment(0x0EDE), 0x0009, _ => done = true);
        m.RunFor(start.End ? 400 : 120, mm => done || mm.Exited);
        Assert.True(done, $"replay of week {start.Week} ({(start.Lineup ? "lineup" : "shop")}, shift {shift}) did not reach its end");
        return frames;
    }

    /// <summary>
    /// Timer phases per repeated sequence: the shifts 0, P/N, …, (N−1)·P/N of the timer period P (16 384 PIT clocks,
    /// divisor 4000h of 27C6:03A7). N = 16 puts the samples 1 024 PIT clocks (about 2 600 instructions, one sixteenth of the
    /// interrupt period) apart. More phases can only widen the span, so fewer are the stricter check; locally N = 32 widened
    /// it only in the shop of week 0 (475–478 instead of 475–477; finding docs/routines/0D73_00D3_rechenzeit.md). TR_REF_PHASES
    /// sets N for such a local check.
    /// </summary>
    private static readonly int Phases = int.TryParse(Environment.GetEnvironmentVariable("TR_REF_PHASES"), out int n) ? n : 16;

    /// <summary>
    /// The frames of the robot phase (call 18) of the scenario roboterwochen against the span of the original over the timer
    /// phase (#432 A066, decision of the user 11.12.2026, way (a)): the original's interrupts run in the phase of the time since
    /// its start, which the port cannot follow (shorter load pauses, A064), and the original itself takes a different number of
    /// frames with another phase. The original is repeated from the start of every shop (weeks 0 to 3) and every lineup 0535:000A
    /// (weeks 1 to 9) with <see cref="Phases"/> phases of its next timer interrupt; the port's frames of the shop (waits 1 up to the
    /// fade-out before the battle field, the set-up and its fade-in included) and of the lineup (from the wait in which 0535:000A starts up to
    /// the battle 0EDE) lie in each week within the span of the original (its own run and the repetitions)
    /// ±<see cref="PhaseSpanTolerance"/> frames (±2 by the user's decision of 12.12.2026, PR #434).
    /// The counted work of every wait is checked by <see cref="Robot_purchase_counts_the_work_of_the_original_in_four_weeks"/>
    /// and <see cref="Lineup_counts_the_work_of_the_original"/>.
    /// </summary>
    // [DIFFERENTIAL] 27C6:03E4 – timer interrupts in the frames of shop and lineup, against the original over the phase
    // [DIFFERENTIAL] 0535:012B – frames of the lineup per week (weeks 1 to 9) within the original's span
    [GameDataFact]
    public void Robot_phase_takes_frames_within_the_span_of_the_original_over_the_timer_phase()
    {
        var (original, starts, port) = (Run(SpanScenario).Original, Run(SpanScenario).Starts, Run(SpanScenario).Port);
        int shops = 0, lineups = 0;
        var outside = new List<string>();
        foreach (var start in starts)
        {
            string label = $"w{start.Week}c18";
            var a = original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = port.Where(x => x.Label == label).ToList();
            Assert.True(a.Count == b.Count && a.Count > 400, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            int field = a.FindIndex(1, x => x.Frames > 20);
            int from, to;
            if (start.Lineup)
            {
                if (start.Week > 9) continue;
                Assert.True(field >= 0 && start.Index > field, $"{label}: lineup starts at wait {start.Index}, battle field at {field}");
                from = start.Index;
                to = a.FindIndex(field, x => x.Label.EndsWith('k'));
                if (to < 0) to = a.Count;
                lineups++;
            }
            else
            {
                if (start.Week > 3) continue;
                from = 1;
                to = field < 0 ? a.Count : field - 40;
                shops++;
            }
            var spans = new List<long> { a.Skip(from).Take(to - from).Sum(x => x.Frames) };
            for (int k = 0; k < Phases; k++)
            {
                var frames = Replay(start, 0x4000L * k / Phases, to);
                Assert.True(start.Index + frames.Count >= to, $"{label}: repetition ended at wait {start.Index + frames.Count} before {to}");
                spans.Add(frames.Skip(from - start.Index).Take(to - from).Sum());
            }
            long fb = b.Skip(from).Take(to - from).Sum(x => x.Frames), min = spans.Min(), max = spans.Max();
            string what = start.Lineup ? "lineup" : "shop";
            output.WriteLine($"{label} {what} waits {from}–{to - 1}: original {spans[0]} (span {min}–{max} over {Phases} phases: " +
                             $"{string.Join(" ", spans.Skip(1))}), port {fb}");
            if (fb < min - PhaseSpanTolerance || fb > max + PhaseSpanTolerance)
                outside.Add($"{label} {what}: port {fb}, original {min}–{max}");
        }
        Assert.True(shops == 4 && lineups >= 8, $"{shops} shops (weeks 0–3), {lineups} lineups (weeks 1–9)");
        Assert.True(outside.Count == 0, $"outside the original's span ±{PhaseSpanTolerance}: " + string.Join("; ", outside));
    }

    /// <summary>
    /// Frames the port's shop and lineup may lie outside the original's span over the timer phase (A066): ±2 by the user's
    /// decision of 12.12.2026, way (a) in PR #434 (before: ±1, decision of 11.12.2026 in PR #432). Lineup week 4 takes 543 frames
    /// in the port against 545–549 in the original; the work of every wait is equal, three waits end at the frame boundary.
    /// </summary>
    private const int PhaseSpanTolerance = 2;

    /// <summary>Index of the set-up wait of the robot shop (after the picture load and eight fade-out stages of five waits).</summary>
    private const int SetUpWait = 40;

    /// <summary>
    /// The first RefEmu frames of the windows of the scenario roboterwochen in which a picture of a robot battle comes on
    /// another frame in the port than in the original's own run (#468, review P3-1 of PR #462; <c>DOSBOX-VERGLEICH.md</c> §7.14):
    /// the entry into the battles of weeks 2, 3 and 8 (first battle picture 38671, 53073, 145503 five frames after the last
    /// picture of the lineup, port six) and the battle pass of week 7 that flips its page 4 254 instructions after the wait's
    /// end (picture 123463 two frames after the one before, port one). The scenario runs the same game as <c>roboter</c> of §7.
    /// </summary>
    private static readonly long[] BattleWindowFrames = [38655, 53057, 123445, 145487];

    /// <summary>Frames after the start of a window that its repetitions run (the window's deviations lie within them).</summary>
    private const int BattleWindowFramesLong = 40;

    /// <summary>
    /// The pictures of the robot battles 0EDE:0009 of the scenario roboterwochen (weeks 1 to 9) on the time axis (#468): every
    /// wait of each battle has the original's work (interrupts not counted), the pictures of the battle (and the last picture
    /// of the lineup before it) are those of the original, and the frames between two of them are the original's – except
    /// where the original's own timer phase decides (A066): there the port's distance lies within the span of the original's
    /// repetitions over <see cref="Phases"/> phases of its next timer interrupt (from <see cref="BattleWindowFrames"/>, the
    /// unshifted repetition gives the original's own distance). Review P3-1 of PR #462: the pass of week 7 whose page flip
    /// 21FD:051F → 0B67:0238 comes 4 254 counted instructions after the wait's end shows its picture 1 frame after the
    /// picture before in the port, 2 in the original's own run – a timer interrupt of 195 instructions there pushes the flip
    /// past the end of the retrace (4 294); with 15 of 16 other phases the original also shows it after 1 frame. The work is
    /// equal (4 265 instructions), nothing is counted short.
    /// A picture of the original that the port does not have (eleven) must be a palette step of a fade cut at another register by one
    /// timer interrupt, between the same two pictures (<see cref="OtherPictureError"/>, #483); any other picture is an error.
    /// Counter-checks (local, all red, green before #483): in one of the eleven pictures a pixel changed, a colour register changed,
    /// all registers alike, the cut 400 instructions later; the test itself offers every other picture of the week's call.
    /// A picture only the port shows is an error too (#489, <see cref="PairBattles"/>); the other calls of the weeks:
    /// <see cref="Robot_phase_and_the_other_calls_show_no_picture_only_the_port_has"/>.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009 – instruction count per frame of the battles in weeks 1 to 9 and their pictures against the
    // original over the timer phase
    [GameDataFact]
    public void Robot_battle_pictures_lie_within_the_span_of_the_original_over_the_timer_phase()
    {
        var r = Run(SpanScenario);
        var (battles, pairs, otherPicture, deviations, missing, wrongPicture, wrongWork, extra) = PairBattles(r, r.PortChanges, output.WriteLine);
        Assert.True(battles >= 8 && pairs > 2000, $"only {battles} battles, {pairs} picture distances");
        output.WriteLine($"{otherPicture} palette steps of the original cut at another register in the port");
        Assert.True(missing.Count == 0, $"{missing.Count} pictures of the original without a picture of the port on their frame: {string.Join(", ", missing.Take(20))}");
        Assert.True(wrongPicture.Count == 0, $"{wrongPicture.Count} pictures of the port are not the original's at their place: {string.Join("; ", wrongPicture.Take(20))}");
        Assert.True(extra.Count == 0, $"{extra.Count} pictures only the port shows: {string.Join(", ", extra.Take(20))}");
        Assert.True(otherPicture < 20, $"{otherPicture} palette steps cut at another register in the port");
        Assert.True(wrongWork.Count == 0, $"{wrongWork.Count} battle waits differ in the counted work (original/port): {string.Join(", ", wrongWork.Take(20))}");
        output.WriteLine($"{pairs} picture distances, differing: {string.Join(", ", deviations.Select(d => $"{d.Frame} {d.Original}/{d.Port}"))}");
        var outside = new List<string>();
        foreach (var (frame, snapshot) in r.BattleWindows)
        {
            var inWindow = deviations.Where(d => d.Frame > frame && d.Frame <= frame + BattleWindowFramesLong).ToList();
            if (inWindow.Count == 0) continue;
            var runs = new List<List<(long Frame, string Hash)>> { BattlePictures(snapshot, null, frame + BattleWindowFramesLong) };
            for (int k = 0; k < Phases; k++) runs.Add(BattlePictures(snapshot, 0x4000L * k / Phases, frame + BattleWindowFramesLong));
            foreach (var d in inWindow)
            {
                var spans = runs.Select(p => Distance(p, d.Before, d.Hash, d.Frame - d.Original)).ToList();
                Assert.True(spans[0] == d.Original, $"picture {d.Frame}: the unshifted repetition gives {spans[0]} frames, the run {d.Original}");
                long min = spans.Min(), max = spans.Max();
                output.WriteLine($"picture {d.Frame} ({d.Hash[..5]}): original {d.Original} (span {min}–{max} over {Phases} phases: " +
                                 $"{string.Join(" ", spans.Skip(1))}), port {d.Port}");
                if (d.Port < min || d.Port > max) outside.Add($"{d.Frame}: port {d.Port}, original {min}–{max}");
            }
            deviations.RemoveAll(inWindow.Contains);
        }
        Assert.True(deviations.Count == 0, $"{deviations.Count} picture distances differ outside the windows: " +
            string.Join(", ", deviations.Select(d => $"{d.Frame} ({d.Hash[..5]}) {d.Original}/{d.Port}")));
        Assert.True(outside.Count == 0, "outside the original's span over the timer phase: " + string.Join("; ", outside));
    }

    /// <summary>What <see cref="PairBattles"/> finds: the pairs and everything in which the port's pictures are not the original's.</summary>
    private sealed record BattlePairs(int Battles, int Pairs, int OtherPicture,
        List<(long Frame, string Before, string Hash, long Original, long Port)> Deviations, List<string> Missing,
        List<string> WrongPicture, List<string> WrongWork, List<string> Extra)
    {
        /// <summary>The pictures that are not the original's: missing, wrong at their place, or only in the port.</summary>
        public IEnumerable<string> Errors => [.. Missing, .. WrongPicture, .. Extra.Select(e => "only in the port: " + e)];
    }

    /// <summary>
    /// Pairs the pictures of the original's robot battles (weeks 1 to 9) in order with <paramref name="portChanges"/>, the port's
    /// (its own, or changed ones of a counter-check). Every picture of the port from the last one of the lineup to the end of the
    /// week's call is either paired, or stands for a picture of the original on the same frame (a palette step cut at another
    /// register, <see cref="OtherPictureError"/>), or is reported as shown only by the port (#489; no exception is known here).
    /// </summary>
    private static BattlePairs PairBattles(Runs r, IReadOnlyList<Change> portChanges, Action<string> log)
    {
        var deviations = new List<(long Frame, string Before, string Hash, long Original, long Port)>();
        int battles = 0, pairs = 0, pictures = 0, otherPicture = 0;
        var missing = new List<string>();
        var wrongPicture = new List<string>();
        var extra = new List<string>();
        var wrongWork = new List<string>();
        for (int w = 1; w <= 9; w++)
        {
            string label = $"w{w}c18";
            var a = r.Original.Where(x => x.Label.TrimEnd('k') == label).ToList();
            var b = r.Port.Where(x => x.Label == label).ToList();
            int start = a.FindIndex(x => x.Label.EndsWith('k'));
            if (start < 0) continue;
            Assert.True(a.Count == b.Count, $"{label}: {a.Count} waits in the original, {b.Count} in the port");
            for (int i = start + 1; i < a.Count; i++)
                if (a[i].OwnWork != b[i].Work) wrongWork.Add($"{label} {i - start}: {a[i].OwnWork}/{b[i].Work}");
            // the original's pictures of the battle with the last one of the lineup before it, paired in order with the port's
            var all = r.OriginalChanges.Where(c => c.Label.TrimEnd('k') == label).ToList();
            int first = all.FindIndex(c => c.Label.EndsWith('k'));
            var orig = all.Skip(Math.Max(0, first - 1)).ToList();
            var port = portChanges.Where(c => c.Label == label).ToList();
            int j = port.FindLastIndex(c => c.Hash == orig[0].Hash);
            Assert.True(j >= 0, $"{label}: the port does not show the original's picture {orig[0].Hash} before the battle");
            Change? lastA = null, lastB = null;
            // the port's pictures from j up to the one now taken: stepped over, so only the port shows them (#489)
            void Skip(int to) => extra.AddRange(port.Skip(j).Take(to - j).Select(x => $"{label} port {x.Frame} ({x.Hash[..5]})"));
            for (int i = 0; i < orig.Count; i++)
            {
                var c = orig[i];
                int k = port.FindIndex(j, Math.Min(4, port.Count - j), x => x.Hash == c.Hash);
                if (k < 0)
                {
                    // another picture on the same frame: only a palette step cut at another register (A066); the timing is then
                    // the original's, the next paired picture measures from the last one
                    long expected = lastB is null || lastA is null ? -1 : lastB.Frame + c.Frame - lastA.Frame;
                    int at = expected < 0 ? -1 : port.FindIndex(j, x => x.Frame == expected);
                    if (at < 0)
                    {
                        missing.Add($"{label} {c.Frame} ({c.Hash[..5]})");
                        continue;
                    }
                    string where = $"{label} {c.Frame} ({c.Hash[..5]}), port {expected} ({port[at].Hash[..5]})";
                    if (OtherPictureError(r, orig, i, port, at, out string cuts) is { } error) wrongPicture.Add($"{where}: {error}");
                    else
                    {
                        otherPicture++;
                        log($"{where}: {cuts}");
                        // counter-check: any other picture of the port in this week's call is refused at this place
                        var accepted = port.Where(x => x.Hash != port[at].Hash && x.Hash != c.Hash && r.PortContents.ContainsKey(x.Frame) && StepError(r.OriginalContents[orig[i - 1].Frame],
                            r.OriginalContents[orig[i + 1].Frame], r.OriginalContents[c.Frame], r.PortContents[x.Frame], out _) is null).ToList();
                        if (accepted.Count > 0) wrongPicture.Add($"{where}: the check accepts other pictures too: {string.Join(", ", accepted.Take(5))}");
                    }
                    Skip(at);
                    j = at + 1;
                    continue;
                }
                if (lastA is not null && lastB is not null)
                {
                    long da = c.Frame - lastA.Frame, db = port[k].Frame - lastB.Frame;
                    if (da != db) deviations.Add((c.Frame, lastA.Hash, c.Hash, da, db));
                    pairs++;
                }
                Skip(k);
                lastA = c;
                lastB = port[k];
                j = k + 1;
                pictures++;
            }
            Skip(port.Count);
            log($"{label}: battle from wait {start}, {orig.Count} pictures of the original, {pictures} paired");
            pictures = 0;
            battles++;
        }
        return new BattlePairs(battles, pairs, otherPicture, deviations, missing, wrongPicture, wrongWork, extra);
    }

    /// <summary>
    /// Counter-check to #489 (review of PR #484, P3): an invented picture between two paired pictures of the port in the battles of
    /// weeks 1 and 7, on a frame on which the port shows no new picture, must be reported at each of the eight places. Before the
    /// fix the pairing looked for every picture of the original among the next four of the port and stepped over it.
    /// </summary>
    [GameDataFact]
    public void Robot_battle_pictures_report_a_picture_only_the_port_shows()
    {
        var r = Run(SpanScenario);
        Assert.Empty(PairBattles(r, r.PortChanges, _ => { }).Errors);
        var green = new List<long>();
        foreach (long frame in new long[] { 16911, 18084, 19746, 21050, 105814, 107189, 108997, 111297 })
        {
            var port = WithPicture(r.PortChanges, frame, Invented);
            var found = PairBattles(r, port, _ => { });
            bool red = found.Errors.Any();
            output.WriteLine($"port frame {frame}: {(red ? "red" : "green")} {string.Join("; ", found.Errors)}");
            if (!red) green.Add(frame);
        }
        Assert.True(green.Count == 0, $"{green.Count} invented pictures not reported: port frames {string.Join(", ", green)}");
    }

    /// <summary>Hash of a picture neither run shows.</summary>
    private const string Invented = "INVENTED0000";

    /// <summary>The changes with one more on <paramref name="frame"/>, on which there must be none yet.</summary>
    private static List<Change> WithPicture(IReadOnlyList<Change> changes, long frame, string hash)
    {
        int at = changes.ToList().FindIndex(c => c.Frame >= frame);
        Assert.True(at > 0 && changes[at].Frame > frame, $"a picture change on frame {frame} already");
        return [.. changes.Take(at), new Change(frame, changes[at - 1].Label, hash), .. changes.Skip(at)];
    }

    /// <summary>
    /// Registers by which the cut of a palette step may differ between the port and the original (#483): one timer interrupt.
    /// The step 2295:00C5 writes a colour register every 26 instructions after its retrace wait and is still at it when the
    /// retrace ends (4 296 instructions), where the picture is taken: 164 registers are written then without an interrupt in
    /// between, 157 or 158 behind one (168–173 instructions in the battles, 6–7 registers). Which of the two a step gets depends on
    /// the timer phase (A066); all eleven cases of the scenario are such steps, in both directions. Repeated with 64 timer phases from
    /// six frames before, the original shows these two cuts at each of the eleven places and no other, and the port's is the other one.
    /// </summary>
    private const int InterruptRegisters = 7;

    /// <summary>
    /// Checks the port's picture <paramref name="at"/> shown in place of the original's picture <paramref name="i"/>: null if both
    /// are the same palette step 2295:00C5, half written, between the same two pictures; otherwise what is wrong.
    /// </summary>
    private static string? OtherPictureError(Runs r, List<Change> original, int i, List<Change> port, int at, out string cuts)
    {
        cuts = "";
        if (i == 0 || i + 1 >= original.Count || at == 0 || at + 1 >= port.Count) return "no picture before or after it";
        var (before, after) = (original[i - 1], original[i + 1]);
        if (port[at - 1].Hash != before.Hash) return $"the port's picture before it is {port[at - 1].Hash[..5]}, the original's {before.Hash[..5]}";
        if (port[at + 1].Hash != after.Hash) return $"the port's picture after it is {port[at + 1].Hash[..5]}, the original's {after.Hash[..5]}";
        // the step is whole one frame later
        if (after.Frame != original[i].Frame + 1 || port[at + 1].Frame != port[at].Frame + 1) return "the picture after it is not on the next frame";
        return StepError(r.OriginalContents[before.Frame], r.OriginalContents[after.Frame], r.OriginalContents[original[i].Frame],
            r.PortContents[port[at].Frame], out cuts);
    }

    /// <summary>
    /// Null if <paramref name="original"/> and <paramref name="port"/> both show the step from <paramref name="before"/> to
    /// <paramref name="after"/> in the course of its writes: the same pixels in all four, the registers up to a cut as after the
    /// step and from it on as before it, and the cuts at most <see cref="InterruptRegisters"/> apart.
    /// </summary>
    private static string? StepError(Content before, Content after, Content original, Content port, out string cuts)
    {
        cuts = "";
        if (original.Pixels != before.Pixels || original.Pixels != after.Pixels) return "the original changes pixels, not only the palette";
        if (port.Pixels != original.Pixels) return "other pixels than the original";
        if (Cut(original) is not { } a) return "the original's registers are not a palette step written so far";
        if (Cut(port) is not { } b) return "the port's registers are not the palette step written so far";
        cuts = $"registers written {Text(a)} in the original, {Text(b)} in the port";
        int apart = Math.Max(0, Math.Max(a.Least - b.Most, b.Least - a.Most));
        return apart <= InterruptRegisters ? null : $"{cuts}: {apart} apart";

        // the registers written: at least up to the last one not as before, at most up to the first one not as after (registers
        // the step does not change leave it open)
        (int Least, int Most)? Cut(Content c)
        {
            int least = 0, most = 256;
            for (int i = 0; i < 256; i++)
            {
                if (!c.Register(i).SequenceEqual(before.Register(i))) least = i + 1;
                if (most == 256 && !c.Register(i).SequenceEqual(after.Register(i))) most = i;
            }
            return least <= most ? (least, most) : null;
        }

        static string Text((int Least, int Most) cut) => cut.Least == cut.Most ? $"{cut.Least}" : $"{cut.Least}–{cut.Most}";
    }

    /// <summary>
    /// The picture changes of the original from <paramref name="snapshot"/> up to <paramref name="to"/>, its next timer interrupt
    /// <paramref name="shift"/> PIT clocks after the start (null: unshifted): frame and hash as <see cref="DosboxProbe"/> takes them.
    /// </summary>
    private static List<(long Frame, string Hash)> BattlePictures(Traders.RefEmu.Machine.MachineSnapshot snapshot, long? shift, long to)
    {
        var m = Traders.RefEmu.OriginalProgram.Resume(TestGameData.DosDir, snapshot).Machine;
        if (shift is { } s) NextTimerIrq.SetValue(m, m.Now + s);
        var list = new List<(long, string)>();
        byte[]? prev = null;
        while (m.FrameNumber <= to && !m.Exited)
        {
            long next = m.FrameNumber + 1;
            m.RunFor(1.0, mm => mm.FrameNumber >= next || mm.Exited);
            var (_, _, px) = m.Vga.RenderFrame();
            var dac = m.Vga.Dac;
            var rgb = new byte[px.Length * 3];
            for (int i = 0; i < px.Length; i++)
                for (int c = 0; c < 3; c++) rgb[3 * i + c] = (byte)(dac[3 * px[i] + c] & 0x3F);
            if (prev is not null && !prev.AsSpan().SequenceEqual(rgb))
                list.Add((m.FrameNumber, Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(rgb))[..12]));
            prev = rgb;
        }
        return list;
    }

    /// <summary>Frames from the picture <paramref name="before"/> nearest to <paramref name="near"/> to the next picture <paramref name="hash"/>.</summary>
    private static long Distance(List<(long Frame, string Hash)> pictures, string before, string hash, long near)
    {
        int i = Enumerable.Range(0, pictures.Count).Where(k => pictures[k].Hash == before)
            .OrderBy(k => Math.Abs(pictures[k].Frame - near)).DefaultIfEmpty(-1).First();
        Assert.True(i >= 0, $"repetition without the picture {before}");
        int j = pictures.FindIndex(i + 1, x => x.Hash == hash);
        Assert.True(j >= 0, $"repetition without the picture {hash} after {before}");
        return pictures[j].Frame - pictures[i].Frame;
    }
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
