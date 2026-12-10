using Traders.Core.Input;
using Traders.Tests.Robots.Purchase;
using Xunit.Abstractions;
using H = Traders.Tests.Robots.Purchase.RobotShopFrameHarness;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the robot shop (#429, finding docs/routines/0D73_00D3_rechenzeit.md): the purchase 1C68:00A5 frame by frame
/// as <see cref="RobotShopFrameDifferentialTests"/> (<see cref="RobotShopFrameHarness"/>), and for every retrace wait the work
/// before it – the original's instructions from the end of the previous wait to the entry of this one without hardware
/// interrupts, the port's as charged by the core (<see cref="Traders.Core.Phases.LogicCost"/>), the scene and the layers – is
/// equal. Exceptions: the first wait (the picture load, a load pause: the port may be shorter) and the set-up between fade-out
/// and fade-in (purchase plan 16D6:000E and 1C68:0B75 itself as an [APPROX] amount: the same number of frames).
/// </summary>
public class RobotShopCostTests(ITestOutputHelper output)
{
    /// <summary>Index of the set-up wait (the first wait of the fade-in, after eight fade-out stages of five waits).</summary>
    private const int SetUpWait = 40;

    private void AssertWork(H.Result r)
    {
        var w = r.Work;
        output.WriteLine($"{w.Count} waits, original {w.Sum(x => x.Original)} instructions, port {w.Sum(x => x.Port)}");
        Assert.True(w.Count > SetUpWait + 100, $"only {w.Count} waits");
        var wrong = new List<string>();
        for (int i = 0; i < w.Count; i++)
        {
            var (a, b) = w[i];
            bool ok = i == 0 ? b <= a
                : i == SetUpWait ? Traders.App.Timing.ComputingTime.Frames(a) == Traders.App.Timing.ComputingTime.Frames(b)
                : a == b;
            if (!ok) wrong.Add($"{i}: {a}/{b}");
        }
        output.WriteLine($"set-up wait: original {w[SetUpWait].Original}, port {w[SetUpWait].Port}");
        Assert.True(wrong.Count == 0, $"{wrong.Count} waits differ (original/port instructions): {string.Join(", ", wrong.Take(20))}");
    }

    // [DIFFERENTIAL] 1C68:00FC – instruction count per frame (and 04A9, 0641, 1824, 14B9, 14D7, 152E, 15BB, 1617, 16F4, 0B51)
    // [DIFFERENTIAL] 16D6:06F6 – instruction count per frame (and 074B, 08D6, 0823)
    // [DIFFERENTIAL] 0E9E:000E – instruction count per frame
    // [DIFFERENTIAL] 21FD:0245 – instruction count per frame
    // [DIFFERENTIAL] 21A7:0054 – instruction count per frame (AdLib, music playing)
    // [DIFFERENTIAL] 1C68:10A3 – instruction count per frame (and 10DC, 0F41, 0FA3, 0FE9, 129F, 0EF6)
    // [DIFFERENTIAL] 21FD:037D – instruction count per frame (and 21FD:0329, 0185, 04DA, 21AF:04CD, 21FD:0665)
    [GameDataTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Computers_alone_cost_the_instructions_of_the_original(int week) =>
        AssertWork(H.Run(new H.Script(H.Cycle1, week, [], [])));

    // [DIFFERENTIAL] 1C68:0681 – instruction count per frame (and 0515, 0812, 099D, 0A28, 0AB0)
    // [DIFFERENTIAL] 1C68:1061 – instruction count per frame (and 0D8C, 0DEA, 0E87, 1372, 1422)
    [GameDataFact]
    public void A_human_shopping_costs_the_instructions_of_the_original() =>
        AssertWork(H.Run(new H.Script(H.Cycle1, 0, [new H.Seat(0, RobotShopFrameDifferentialTests.Shopping)], [])));

    /// <summary>Counter-check: without the core's count the shop loop is short in every frame.</summary>
    [GameDataFact]
    public void Without_the_core_count_the_frames_are_short()
    {
        H.DropLogicCost = true;
        try
        {
            var w = H.Run(new H.Script(H.Cycle1, 0, [], [])).Work;
            Assert.True(w.Skip(SetUpWait + 40).Count(x => x.Original != x.Port) > 100, "the core's count made no difference");
        }
        finally { H.DropLogicCost = false; }
    }
}

public class RobotShopRoutineProbe(ITestOutputHelper output)
{
    [GameDataFact]
    public void Probe_routines()
    {
        var stats = new Dictionary<string, Dictionary<long, int>>();
        (ushort Call, ushort Ret, string Name)[] sites =
        [
            (0x122, 0x127, "21FD:0245"), (0x127, 0x12C, "16D6:06F6"), (0x12C, 0x131, "0E9E:000E"), (0x150, 0x155, "0681"),
            (0x157, 0x15C, "04A9"), (0x15C, 0x161, "0641"), (0x16E, 0x173, "1824"), (0x173, 0x178, "14B9"), (0x178, 0x17D, "0B51"),
            (0x131, 0x16E, "loop-players"),
        ];
        H.Probe = o =>
        {
            var m = o.Machine;
            ushort seg = o.Segment(0x1C68);
            foreach (var (call, ret, name) in sites)
            {
                long from = 0, expected = -1;
                stats[name] = [];
                stats[name + " port-diff"] = [];
                m.AddCodeHook(seg, call, mm =>
                {
                    from = mm.Cpu.InstructionCount - mm.InterruptInstructions;
                    var d = new Traders.Core.State.Dgroup(o.DataSegment()[..Traders.Core.State.DgroupLayout.Size]);
                    var c = new Traders.Core.Phases.LogicCost();
                    expected = -1;
                    switch (name)
                    {
                        case "0E9E:000E": Traders.Core.Input.ControlReader.ReadAll(d, KeyboardOnlyDevices.Instance, c); expected = c.Instructions; break;
                        case "16D6:06F6": Traders.Core.Ai.RobotPurchase.Control(d, c); expected = c.Instructions; break;
                        case "0641": Traders.Core.Robots.Purchase.RobotPurchaseRules.MovePointer(d, c); expected = c.Instructions; break;
                    }
                });
                m.AddCodeHook(seg, ret, mm =>
                {
                    long d = mm.Cpu.InstructionCount - mm.InterruptInstructions - from;
                    stats[name][d] = stats[name].GetValueOrDefault(d) + 1;
                    if (expected >= 0) stats[name + " port-diff"][d - 1 - expected] = stats[name + " port-diff"].GetValueOrDefault(d - 1 - expected) + 1;
                });
            }
        };
        Traders.RefEmu.OriginalProgram? prog = null;
        var inner = H.Probe;
        H.Probe = o => { prog = o; inner!(o); };
        var human = Environment.GetEnvironmentVariable("PROBE_HUMAN") == "1";
        try
        {
            H.Run(new H.Script(H.Cycle1, int.Parse(Environment.GetEnvironmentVariable("PROBE_WEEK") ?? "0"),
                human ? [new H.Seat(0, RobotShopFrameDifferentialTests.Shopping)] : [], []));
        }
        finally { H.Probe = null; }
        output.WriteLine($"interrupts {prog!.Machine.Interrupts}, instructions {prog.Machine.InterruptInstructions}, mean {prog.Machine.InterruptInstructions / (double)prog.Machine.Interrupts:F1}, timer period {prog.Machine.Pit.Channel0Period}");
        foreach (var (name, h) in stats)
            output.WriteLine($"{name}: " + string.Join(" ", h.OrderBy(k => k.Key).Select(k => $"{k.Key}x{k.Value}")));
    }
}

public class RobotShopCallProbe(ITestOutputHelper output)
{
    [GameDataFact]
    public void Probe_calls()
    {
        Traders.RefEmu.Machine.CallTracer? tr = null;
        var waits = new List<long>();
        H.Probe = o =>
        {
            ushort[] segs = [0x0535, 0x0609, 0x0825, 0x08CF, 0x0A69, 0x0A96, 0x0B67, 0x0B9F, 0x0C29, 0x0D73, 0x0DFD, 0x0E31, 0x0E9E, 0x0EDE, 0x111D, 0x11A3, 0x12C8, 0x135D, 0x141D, 0x150F, 0x16D6, 0x17CB, 0x186C, 0x192D, 0x1B03, 0x1C68, 0x1DEF, 0x1E7E, 0x1F63, 0x20B3, 0x218B, 0x21A7, 0x21AF, 0x21FD, 0x2295, 0x22A3, 0x2336, 0x23CD, 0x27C6, 0x0000];
            tr = o.TraceSegments(segs, 4);
            o.Machine.AddCodeHook(o.Segment(0x0D73), 0x00D3, mm => waits.Add(mm.Cpu.InstructionCount));
        };
        var port = new Dictionary<string, Dictionary<long, int>>();
        H.PortEventCost = (e, n) =>
        {
            var k = e.Call.ToString();
            if (!port.TryGetValue(k, out var h)) port[k] = h = [];
            h[n] = h.GetValueOrDefault(n) + 1;
        };
        try { H.Run(new H.Script(H.Cycle1, 0, [], [])); }
        finally { H.Probe = null; H.PortEventCost = null; }
        foreach (var (k, h) in port) output.WriteLine($"port {k}: " + string.Join(" ", h.OrderBy(x => x.Key).Select(x => $"{x.Key}x{x.Value}")));
        var path = Environment.GetEnvironmentVariable("PROBE_CALLS_OUT") ?? "/tmp/calls.txt";
        using var w = File.CreateText(path);
        int wi = 0;
        foreach (var x in tr!.Calls)
        {
            while (wi < waits.Count && waits[wi] < x.Instruction) w.WriteLine($"WAIT {wi++} {waits[wi - 1]}");
            w.WriteLine($"{new string(' ', 2 * x.Depth)}{x.TargetSeg:X4}:{x.TargetOff:X4} {x.ReturnInstruction - x.Instruction} from {x.ReturnSeg:X4}:{x.ReturnOff:X4} [{string.Join(' ', x.Args.Select(a => a.ToString("X4")))}]");
        }
        output.WriteLine($"{tr.Calls.Count} calls");
    }
}
