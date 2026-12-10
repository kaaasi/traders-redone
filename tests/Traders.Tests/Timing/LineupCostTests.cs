using Traders.Core.Ai;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Ai;
using L = Traders.Core.Ai.RobotLineupLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the lineup AI, segment 12C8 (#429, finding docs/routines/0D73_00D3_rechenzeit.md): for the random data
/// segments of <see cref="RobotLineupAiDifferentialTests"/> the instructions the port charges (<see cref="LogicCost"/>) equal those
/// the original executes from the entry to the return (RefEmu, hardware interrupts masked, <see cref="LogicCostTests.Count"/>).
/// </summary>
public class LineupCostTests
{
    private static void Same(string label, long original, long port) =>
        Assert.True(original == port, $"{label}: original {original} instructions, port {port}");

    private static void Run(ushort offset, int seed, int cases, Action<Dgroup, LogicCost> port, Action<Random, OriginalProgram>? tweak = null)
    {
        var (p, initial) = RobotLineupAiDifferentialTests.Load();
        p.Machine.Out8(0x21, 0xFF);
        var r = new Random(seed);
        for (int n = 0; n < cases; n++)
        {
            RobotLineupAiDifferentialTests.Arrange(p, initial, r);
            tweak?.Invoke(r, p);
            var ds = new Dgroup(p.DataSegment());
            var cost = new LogicCost();
            port(ds, cost);
            Same($"12C8:{offset:X4} case {n} (player {ds.S8(DgroupLayout.ActivePlayer)})", LogicCostTests.Count(p, 0x12C8, offset, []),
                cost.Instructions);
        }
    }

    // [DIFFERENTIAL] 12C8:003B – instruction count (and 005A, 00B5, 015C, 024E, 02BB, 030B, 02EA, 06D6)
    [GameDataFact]
    public void Plan_costs_the_instructions_of_the_original() => Run(0x003B, 0x103B, 600, RobotLineupAi.Plan);

    // [DIFFERENTIAL] 12C8:030B – instruction count
    [GameDataFact]
    public void PlanRings_budget_edges_cost_the_instructions_of_the_original() => Run(0x030B, 0x230B, 600, RobotLineupAi.PlanRings, (r, p) =>
    {
        int pl = (sbyte)p.ReadByte(DgroupLayout.ActivePlayer);
        if (pl is < 0 or > 3) return;
        if (r.Next(2) == 0)
            for (int i = 0; i < 8; i++) p.WriteByte((ushort)(L.Marks + i), 0xFF);
        ushort lim = (ushort)r.Next(0, 12);
        p.WriteWord((ushort)(DgroupLayout.Robot2EF8 + 2 * pl), (ushort)(lim * 20 + r.Next(-1, 2)));
        p.WriteWord((ushort)(DgroupLayout.Robot3016 + 2 * pl), (ushort)(lim + r.Next(-1, 2)));
        p.WriteWord((ushort)(DgroupLayout.Robot40EC + 2 * pl), (ushort)(r.Next(0, 12) * 16 + r.Next(-1, 2)));
        p.WriteWord((ushort)(DgroupLayout.Robot33DC + 2 * pl), (ushort)(r.Next(0, 8) * 9 + r.Next(-1, 2)));
    });

    // [DIFFERENTIAL] 12C8:0539 – instruction count (and 0621, 06D6, 08EA)
    [GameDataFact]
    public void Steer_costs_the_instructions_of_the_original() => Run(0x0539, 0x1539, 800, RobotLineupAi.Steer);

    // [DIFFERENTIAL] 12C8:06D6 – instruction count
    [GameDataFact]
    public void ChooseTarget_costs_the_instructions_of_the_original() => Run(0x06D6, 0x26D6, 800, RobotLineupAi.ChooseTarget);
}

/// <summary>
/// Computing time of the lineup 0535 (#429): for the generated states of <see cref="Traders.Tests.Robots.Lineup.LineupDifferentialTests"/>
/// the instructions the port charges equal the original's from the entry to the return (RefEmu, interrupts masked), its drawing,
/// sound and output routines replaced by a far return as in <see cref="Traders.Tests.Robots.Lineup.LineupHarness"/> (one
/// instruction each, subtracted: their bodies are the output layers' count).
/// </summary>
public class LineupLogicCostTests
{
    private const ushort Seg = Traders.Tests.Robots.Lineup.LineupHarness.Seg;

    private static void Same(Traders.Tests.Robots.Lineup.LineupHarness h, string label, ushort off, Func<Dgroup, Traders.Tests.Robots.Lineup.LineupRecorder, long> port,
        params ushort[] args)
    {
        var d = new Dgroup(h.Program.DataSegment());
        var cost = new LogicCost();
        var rec = new Traders.Tests.Robots.Lineup.LineupRecorder { Cost = cost };
        long expected = port(d, rec) + cost.Instructions;
        h.Reset();
        long original = Raw(h.Program, Seg, off, args) - h.StubCalls;
        h.Reset();
        original -= Raw(h.Program, 0x0A96, 0x001B, []) - 1; // the test's call, calibrated on a stub (one far return)
        Assert.True(original == expected, $"0535:{off:X4} {label}: original {original} instructions, port {expected}");
    }

    private static long Raw(OriginalProgram p, ushort segment, ushort offset, ushort[] args)
    {
        var m = p.Machine;
        long i = m.Cpu.InstructionCount, q = m.InterruptInstructions;
        p.Call(segment, offset, args);
        return m.Cpu.InstructionCount - i - (m.InterruptInstructions - q);
    }

    private static void Cases(ushort seed, int count, Action<Traders.Tests.Robots.Lineup.LineupHarness, Random, int> body)
    {
        var h = new Traders.Tests.Robots.Lineup.LineupHarness();
        h.Program.Machine.Out8(0x21, 0xFF);
        var r = new Random(seed);
        for (int n = 0; n < count; n++)
        {
            Traders.Tests.Robots.Lineup.LineupDifferentialTests.Arrange(h, r);
            body(h, r, n);
        }
    }

    // [DIFFERENTIAL] 0535:0CB3 – instruction count (and 0D04, 05E8, 0360)
    [GameDataFact]
    public void Pointer_routines_cost_the_instructions_of_the_original() => Cases(0x1CB3, 300, (h, r, n) =>
    {
        Same(h, $"case {n}", 0x0CB3, (d, _) => Traders.Core.Robots.Lineup.Lineup.PlacePointerCost);
        Same(h, $"case {n}", 0x0D04, (d, _) =>
        {
            var c = new LogicCost();
            Traders.Core.Robots.Lineup.Lineup.Animate(d, c);
            return c.Instructions;
        });
        byte v = (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(14));
        Same(h, $"case {n} v {v}", 0x05E8, (d, _) => Traders.Core.Robots.Lineup.Lineup.RefundCost(v), v);
        short dx = (short)(r.Next(5) == 0 ? r.Next(-30, 30) : r.Next(-1, 2)), dy = (short)(r.Next(5) == 0 ? r.Next(-30, 30) : r.Next(-1, 2));
        // the caller's 7 instructions (pushes, call, pops) are in the port's count, not in the original's from the entry
        Same(h, $"case {n} ({dx}, {dy})", 0x0360, (d, _) =>
        {
            var c = new LogicCost();
            Traders.Core.Robots.Lineup.Lineup.MovePointer(d, dx, dy, c);
            return c.Instructions - 7;
        }, (ushort)dx, (ushort)dy);
    });

    // [DIFFERENTIAL] 0535:027A – instruction count (and 031E, 0995, 0A07, 095C)
    [GameDataFact]
    public void Menu_routines_cost_the_instructions_of_the_original() => Cases(0x127A, 300, (h, r, n) =>
    {
        short step = (short)(r.Next(4) == 0 ? r.Next(-130, 130) : r.Next(2) == 0 ? -1 : 1);
        Same(h, $"case {n} step {step}", 0x027A, (d, o) =>
        {
            Traders.Core.Robots.Lineup.Lineup.StepOption(d, o, step);
            return 0;
        }, (ushort)step);
        byte option = (byte)(r.Next(4) == 0 ? r.Next(256) : r.Next(4));
        Same(h, $"case {n} option {option}", 0x031E, (d, o) =>
        {
            Traders.Core.Robots.Lineup.Lineup.ShowOption(d, o, option);
            return 0;
        }, option);
        Same(h, $"case {n} option {option}", 0x0A07, (d, _) => Traders.Core.Robots.Lineup.Lineup.ValuesCost(option), option);
        Same(h, $"case {n}", 0x095C, (d, _) => Traders.Core.Robots.Lineup.Lineup.ClearPanelCost);
    });

    // [DIFFERENTIAL] 0535:02C1 – instruction count (and 0AE1, 0B3F, 21AF:045E)
    [GameDataFact]
    public void Taking_an_option_and_the_blink_cost_the_instructions_of_the_original() => Cases(0x12C1, 300, (h, r, n) =>
    {
        if (r.Next(2) == 0)
            h.Program.WriteByte((ushort)(Traders.Core.Robots.Lineup.LineupLayout.Option + h.Program.ReadByte(DgroupLayout.ActivePlayer)),
                Traders.Core.Robots.Lineup.LineupLayout.OptionDone);
        Same(h, $"case {n}", 0x02C1, (d, o) =>
        {
            Traders.Core.Robots.Lineup.Lineup.TakeOption(d, o);
            return 0;
        });
        short period = (short)(r.Next(4) == 0 ? r.Next(-40, 65536) : 0x1A);
        if (r.Next(3) == 0)
            h.Program.WriteWord((ushort)(Traders.Core.Robots.Lineup.LineupLayout.Blink + 2 * h.Program.ReadByte(DgroupLayout.ActivePlayer)),
                (ushort)(period / 2 + 1));
        Same(h, $"case {n} period {period}", 0x0AE1, (d, o) =>
        {
            Traders.Core.Robots.Lineup.Lineup.BlinkStep(d, o, period);
            return 0;
        }, (ushort)period);
        byte lit = (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(2));
        Same(h, $"case {n} lit {lit}", 0x0B3F, (d, _) => Traders.Core.Robots.Lineup.Lineup.OptionFrameCost(lit), lit);
    });

    // [DIFFERENTIAL] 0535:041F – instruction count (and 1E7E:083F, 0870, 088D, 0DB3)
    [GameDataFact]
    public void Pressing_on_a_cell_costs_the_instructions_of_the_original() => Cases(0x141F, 1500, (h, r, n) =>
    {
        int p = h.Program.ReadByte(DgroupLayout.ActivePlayer);
        int x = h.Program.ReadByte((ushort)(L.PointerX + 2 * p)), y = h.Program.ReadByte((ushort)(L.PointerY + 2 * p));
        int v = r.Next(4) == 0 ? r.Next(32) : new[] { 0, 1, 2, 3, 4, 5, 6, 7, 9, 11, 12, 13 }[r.Next(12)];
        h.Program.WriteByte((ushort)(Traders.Core.Robots.Field.BattleFieldLayout.Grid + 26 * x + y), (byte)(v * 8 + r.Next(8)));
        if (r.Next(3) != 0) h.Program.WriteByte((ushort)(Traders.Core.Robots.Lineup.LineupLayout.Option + p), (byte)r.Next(3));
        Same(h, $"case {n} v {v}", 0x041F, (d, o) =>
        {
            Traders.Core.Robots.Lineup.Lineup.Press(d, o);
            return 0;
        });
    });
}
