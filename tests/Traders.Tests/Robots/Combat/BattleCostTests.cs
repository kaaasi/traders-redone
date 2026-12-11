using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Ai.Combat;
using Traders.Tests.Timing;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat;

/// <summary>
/// Computing time of the battle's head (#429 A063, PR #432): 0EDE:20AC, 150F:004C, 0EDE:0388 with 051C and its routines, and
/// 0EDE:1CBB charge the instructions the original executes (RefEmu, interrupts masked, the test's call subtracted as in
/// <see cref="LogicCostTests.Count"/>). The output routines the output layers count – the list routines of 0A96 and the page
/// flip 21FD:051F – are stubbed with a far return and subtracted per call. The start 0388 is compared piece by piece between
/// its page flips (the waits of the game), without the target choice 150F:18A0 of the computers (an [APPROX] mean, measured here).
/// </summary>
public class BattleCostTests(ITestOutputHelper output)
{
    private static readonly (ushort Segment, ushort Offset)[] OutputRoutines =
        [(0x0A96, 0x001B), (0x0A96, 0x06A8), (0x0A96, 0x04D7), (0x0A96, 0x02D6), (0x0A96, 0x0311), (0x21FD, 0x051F)];

    private sealed class Stubs
    {
        public long Calls;
    }

    private static Stubs Stub(OriginalProgram p)
    {
        var s = new Stubs();
        foreach (var (seg, off) in OutputRoutines)
        {
            p.Machine.AddCodeHook(p.Segment(seg), off, _ => s.Calls++);
            p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
        }
        return s;
    }

    private static void RandomBytes(OriginalProgram o, Random r, int at, int count, Func<Random, int> value)
    {
        for (int i = 0; i < count; i++) o.WriteByte((ushort)(at + i), (byte)value(r));
    }

    // [DIFFERENTIAL] 0EDE:20AC – instruction count (with 21AF:022B and 21AF:00CA)
    [GameDataFact]
    public void Objects_cost_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        h.Original.Machine.Out8(0x21, 0xFF);
        for (int n = 0; n < 6; n++)
        {
            var r = new Random(0x20AC + n);
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.ActivePlayer, (byte)rr.Next(-3, 8));
                RandomBytes(o, rr, L.IsComputer, 4, x => x.Next(2));
            });
            long original = LogicCostTests.Count(h.Original, 0x0EDE, 0x20AC, []);
            Assert.Equal(Battle.ObjectsCost, original);
        }
    }

    // [DIFFERENTIAL] 0EDE:1CBB – instruction count (with 21FD:026C and 0535:0B8D)
    [GameDataFact]
    public void Palette_costs_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        h.Original.Machine.Out8(0x21, 0xFF);
        for (int weather = 0; weather <= 6; weather++)
        {
            var r = new Random(0x1CBB + weather);
            int w = weather;
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.Weather, (byte)w);
                for (int i = 0; i < 0x300; i++) o.WriteByte((ushort)(Traders.Core.Robots.Lineup.LineupLayout.Palette + i), (byte)rr.Next(0x40));
            });
            long original = LogicCostTests.Count(h.Original, 0x0EDE, 0x1CBB, []);
            var cost = new LogicCost();
            h.Output.Cost = cost;
            Battle.Palette(h.D, h.Output);
            h.Output.Cost = null;
            Assert.True(original == cost.Instructions, $"weather {weather}: original {original}, port {cost.Instructions}");
        }
    }

    /// <summary>
    /// 0EDE:0388 with 051C (1D67/22CF, 0489, 1DB2 with 0535:095C, 1DCF and 1C68:0E87, 1DFF, 150F:1B56, 21FD:060D) and 150F:000B:
    /// the work between the page flips equal, the target choice 18A0 measured apart. Seats human or computer at random, part
    /// bytes, ammunition, ranks and hit flashes at random in half the cases.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0388 – instruction count between the page flips (with 051C and its routines, 150F:000B)
    [GameDataFact]
    public void Start_costs_the_instructions_of_the_original_between_the_flips()
    {
        var h = new BattleHarness();
        var p = h.Original;
        var m = p.Machine;
        m.Out8(0x21, 0xFF);
        var stubs = Stub(p);
        long Own(Traders.RefEmu.Machine.PcMachine mm) => mm.Cpu.InstructionCount - mm.InterruptInstructions;
        var flips = new List<(long Instr, long Stubs)>();
        long entry = 0, targetStart = 0, targets = 0, targetCalls = 0;
        bool inTarget = false;
        m.AddCodeHook(p.Segment(0x0EDE), 0x0388, mm => entry = Own(mm));
        m.AddCodeHook(p.Segment(0x21FD), 0x051F, mm => flips.Add((Own(mm), stubs.Calls)));
        m.AddCodeHook(p.Segment(0x150F), 0x18A0, mm => { inTarget = true; targetStart = Own(mm); });
        m.AddCodeHook(p.Segment(0x0EDE), 0x047C, mm =>
        {
            if (!inTarget) return;
            inTarget = false;
            targets += Own(mm) - targetStart;
            targetCalls++;
        });
        var spread = new List<long>();
        for (int n = 0; n < 60; n++)
        {
            var r = new Random(0x0388 + n);
            h.Begin(r, (o, rr) =>
            {
                RandomBytes(o, rr, L.IsComputer, 4, x => x.Next(2));
                if (n % 2 == 1)
                {
                    RandomBytes(o, rr, L.RobotParts, 24, x => x.Next(4) == 0 ? x.Next(0, 12) : x.Next(256));
                    for (int i = 0; i < 4; i++) o.WriteDword((ushort)(L.Robot376C + 4 * i), (uint)rr.Next(0, 200));
                    o.WriteByte(Traders.Core.Ai.Combat.CombatAiLayout.CommonTarget, (byte)(rr.Next(3) == 0 ? rr.Next(4) : 0xFF));
                    RandomBytes(o, rr, L.Rank, 4, x => x.Next(4));
                    RandomBytes(o, rr, L.HitFlash, 4, x => x.Next(3) == 0 ? x.Next(1, 20) : 0);
                }
            });
            flips.Clear();
            long t0 = targets, c0 = targetCalls, s0 = stubs.Calls;
            long total = LogicCostTests.Count(p, 0x0EDE, 0x0388, []) - (stubs.Calls - s0) - (targets - t0);
            var original = new List<long>();
            long last = entry, lastStubs = s0 + 1; // the first flip's far return runs after its hook
            foreach (var (instr, s) in flips)
            {
                original.Add(instr - last - (s - lastStubs));
                last = instr;
                lastStubs = s;
            }
            original.Add(total - original.Sum());

            var cost = new LogicCost();
            h.Output.Cost = cost;
            var port = new List<long>();
            long mark = 0;
            foreach (var _ in Battle.Start(h.D, h.Random, h.Output))
                if (cost.Instructions != mark)
                {
                    port.Add(cost.Instructions - mark);
                    mark = cost.Instructions;
                }
            h.Output.Cost = null;
            long computers = targetCalls - c0;
            port.Add(cost.Instructions - mark - computers * Battle.TargetCost);
            if (computers > 0) spread.Add((targets - t0) / computers);
            Assert.True(original.SequenceEqual(port),
                $"case {n}: original {string.Join(" ", original)}, port {string.Join(" ", port)}");
        }
        output.WriteLine($"150F:18A0: {targetCalls} calls, mean {(double)targets / Math.Max(1, targetCalls):F1}, per case {string.Join(" ", spread)}");
    }

    // [DIFFERENTIAL] 150F:004C – instruction count (with 0825:06CB, LUDIV, LXMUL and 21FD:01BA)
    [GameDataFact]
    public void Battle_start_of_the_ai_costs_the_instructions_of_the_original()
    {
        var h = new CombatAiHarness();
        h.P.Machine.Out8(0x21, 0xFF);
        int common = 0, early = 0;
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x004C + n);
            var d = CombatAiTargetsDifferentialTests.Arrange(h, r);
            d.Set(L.ComputerIq, (ushort)(r.Next(6) == 0 ? r.Next(0x10000) : r.Next(4)));
            d.Set(MenuLayout.AllComputers, (byte)(r.Next(3) == 0 ? r.Next(1, 256) : 0));
            d.Set(L.Target, r.Next(4) == 0 ? (uint)r.Next() * 3u : (uint)(10000 * r.Next(1, 6)));
            for (int i = 0; i < 4; i++)
                d.Set(L.Cash + 4 * i, r.Next(3) == 0 ? r.Next(-5000, 80000) : r.Next(0, 60000));
            if (n % 5 == 0)
            {
                // wealths near 9·(Target / 10), the edges of the comparison (input only)
                uint threshold = d.U32(L.Target) / 10 * 9 + (uint)(n % 3) - 1;
                byte keep = d.U8(L.ActivePlayer);
                for (int i = 0; i < 4; i++)
                {
                    d.Set(L.ActivePlayer, (byte)i);
                    int gap = unchecked((int)threshold - Traders.Core.Rules.Wealth.Total(d));
                    d.Set(L.Cash + 4 * i, unchecked(d.S32(L.Cash + 4 * i) + gap));
                }
                d.Set(L.ActivePlayer, keep);
            }
            h.Load(d);
            long original = LogicCostTests.Count(h.P, 0x150F, 0x004C, []);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var random = new Traders.Core.OriginalRandom(new Traders.Core.RecordedClock([]), ported.U32(L.RandomSeed));
            var cost = new LogicCost();
            Traders.Core.Ai.Combat.CombatAi.StartBattle(ported, random, cost);
            Assert.True(original == cost.Instructions, $"004C case {n}: original {original}, port {cost.Instructions}");
            if (h.P.ReadByte((ushort)Traders.Core.Ai.Combat.CombatAiLayout.CommonTarget) != 0xFF) common++;
            if (original < 20) early++;
        }
        Assert.True(common > 150 && early > 50, $"branches: common target {common}, early return {early}");
    }
}
