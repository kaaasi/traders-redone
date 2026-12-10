using System.Globalization;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.RefEmu.Machine;

namespace Traders.Tests.Timing;

/// <summary>Runs only with RETRACE_PROBE_OUT set (and the original files): a measuring probe, not a check.</summary>
public sealed class RetraceProbeFactAttribute : FactAttribute
{
    public RetraceProbeFactAttribute() =>
        Skip = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RETRACE_PROBE_OUT")) ? "RETRACE_PROBE_OUT not set" : TestGameData.SkipReason;
}

/// <summary>
/// Probe of the finding docs/routines/0D73_00D3_rechenzeit.md (#429): every retrace wait 0D73:00D3 of the default game
/// (four computers, RETURN after 0.5 s in the main menu) in the RefEmu with FXDRIVER, RETRACE_PROBE_SECONDS long. One CSV row
/// per wait: week call, return address, instructions of the work since the previous wait (work), of the wait itself, the
/// frame at its end, the frames since the previous one and the time within the frame.
/// </summary>
public class RetraceCostProbe
{
    [RetraceProbeFact]
    public void Record()
    {
        var outPath = Environment.GetEnvironmentVariable("RETRACE_PROBE_OUT")!;
        double seconds = double.Parse(Environment.GetEnvironmentVariable("RETRACE_PROBE_SECONDS") ?? "600", CultureInfo.InvariantCulture);
        var p = OriginalProgram.StartGame(TestGameData.DosDir, runFxDriver: true);
        var m = p.Machine;
        string label = "start";
        foreach (var st in WeekLoop.Steps)
        {
            int n = st.Number;
            m.AddCodeHook(p.Segment(0x1777), (ushort)st.Site, mm => label = $"w{mm.Mem.Read16(p.Dgroup, DgroupLayout.Week)}c{n}");
        }
        m.AddCodeHook(p.Segment(0x0EDE), 0x0009, _ => label += "k");
        m.AddCodeHook(p.Segment(0x20B3), 0x008E, _ => label = "ende");
        // instructions spent in interrupts: count at IRQ entry/iret is hard; record the timer tick count instead
        long entryInstr = 0, exitInstr = 0, exitFrame = 0;
        ushort retSeg = 0, retOff = 0;
        using var w = File.CreateText(outPath);
        w.WriteLine("label,ret,work,wait,frame,frames,phase");
        m.AddCodeHook(p.Segment(0x0D73), 0x00D3, mm =>
        {
            entryInstr = mm.Cpu.InstructionCount;
            retOff = mm.Mem.Read16(mm.Cpu.Ss, mm.Cpu.Sp);
            retSeg = (ushort)(mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 2)) - m.LoadSegment);
        });
        m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
        {
            long now = mm.Cpu.InstructionCount;
            long frame = mm.FrameNumber;
            long phase = mm.Now % mm.Vga.FramePeriod;
            w.WriteLine($"{label},{retSeg:X4}:{retOff:X4},{entryInstr - exitInstr},{now - entryInstr},{frame},{frame - exitFrame},{phase}");
            exitInstr = now;
            exitFrame = frame;
        });
        m.RunFor(seconds);
    }
}

/// <summary>
/// The same for a scenario of <see cref="Traders.Tests.Sound.DosboxProbe"/> (RETRACE_PROBE_SCENARIO, e.g. h2-h6-partie, roboter
/// with DOSBOX_PROBE_KEYS); with CALL_PROBE_LABEL (a week call such as w0c26, 23CD or ALL) also the far calls with their
/// inclusive instruction counts (file .calls) to see where the work goes. Two more columns: instruction count at the wait's
/// entry and end.
/// </summary>
public class RetraceCostScenarioProbe
{
    [RetraceProbeFact]
    public void Record()
    {
        var outPath = Environment.GetEnvironmentVariable("RETRACE_PROBE_OUT")!;
        var name = Environment.GetEnvironmentVariable("RETRACE_PROBE_SCENARIO") ?? "h2-h6-partie";
        var traceLabel = Environment.GetEnvironmentVariable("CALL_PROBE_LABEL");
        using var w = File.CreateText(outPath);
        w.WriteLine("label,ret,work,wait,frame,frames,phase");
        CallTracer? tr = null;
        Traders.Tests.Sound.DosboxProbe.RefEmu(TestGameData.DosDir, Path.GetTempPath(), name, (p, o) =>
        {
            var m = p.Machine;
            long entryInstr = 0, exitInstr = 0, exitFrame = 0;
            ushort retSeg = 0, retOff = 0;
            if (!string.IsNullOrEmpty(traceLabel))
            {
                ushort[] segs = [0x0535, 0x0609, 0x0825, 0x08CF, 0x0A69, 0x0A96, 0x0B67, 0x0B9F, 0x0C29, 0x0D73, 0x0DFD, 0x0E31, 0x0E9E, 0x0EDE, 0x111D, 0x11A3, 0x12C8, 0x135D, 0x141D, 0x150F, 0x16D6, 0x17CB, 0x186C, 0x192D, 0x1B03, 0x1C68, 0x1DEF, 0x1E7E, 0x1F63, 0x20B3, 0x218B, 0x21A7, 0x21AF, 0x21FD, 0x2295, 0x22A3, 0x2336, 0x23CD, 0x27C6];
                if (traceLabel == "23CD") segs = [0x23CD];
                tr = p.TraceSegments(segs, 8);
                if (traceLabel is not "23CD" and not "ALL") tr.Filter = _ => o.Label == traceLabel;
            }
            m.AddCodeHook(p.Segment(0x0D73), 0x00D3, mm =>
            {
                entryInstr = mm.Cpu.InstructionCount;
                retOff = mm.Mem.Read16(mm.Cpu.Ss, mm.Cpu.Sp);
                retSeg = (ushort)(mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 2)) - m.LoadSegment);
            });
            m.AddCodeHook(p.Segment(0x0D73), 0x00F7, mm =>
            {
                long now = mm.Cpu.InstructionCount;
                long frame = mm.FrameNumber;
                w.WriteLine($"{o.Label},{retSeg:X4}:{retOff:X4},{entryInstr - exitInstr},{now - entryInstr},{frame},{frame - exitFrame},{mm.Now % mm.Vga.FramePeriod},{entryInstr},{now}");
                exitInstr = now;
                exitFrame = frame;
            });
        });
        if (tr is not null)
        {
            using var c = File.CreateText(outPath + ".calls");
            foreach (var x in tr.Calls)
                c.WriteLine($"C {x.Instruction} {x.ReturnInstruction} {x.Depth} {x.TargetSeg:X4}:{x.TargetOff:X4} {string.Join(' ', x.Args.Select(a => a.ToString("X4")))}");
        }
    }
}
