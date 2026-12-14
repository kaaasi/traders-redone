using Traders.Core;
using Traders.Core.Disasters;
using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Pixels;
using Traders.Core.Rules;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.Core.Week;
using Traders.RefEmu;
using Traders.Tests.Disasters;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the catastrophes 111D:0009 (#429 A063, rechenzeit-folge part 3): the column 111D:07E2 and the new land
/// quality 0E31:0361 (RANDOM land, from the first kind 111D:0264) charge the instructions the original executes from entry
/// to return (RefEmu, interrupts masked, the test's call subtracted as in <see cref="LogicCostTests.Count"/>; the list
/// routines, which the output counts, stubbed with a far return and one instruction per call subtracted). The kinds as a whole
/// are checked on the time axis (<see cref="ComputingTimeDifferentialTests"/>).
/// </summary>
public class CatastropheCostTests
{
    private sealed class Clock : IClockInput
    {
        public int TimeSeconds() => 0;
    }

    // [DIFFERENTIAL] 111D:07E2 – instruction count (on and off, every column of the sweeps)
    [GameDataFact]
    public void Column_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        LogicCostTests.Count(p, 0x21FD, 0x0245, []);
        long calls = 0;
        foreach (var (seg, off) in new (ushort, ushort)[] { (0x0A96, 0x001B), (0x0A96, 0x0030), (0x0A96, 0x06A8), (0x0A69, 0x002C) })
        {
            p.Machine.AddCodeHook(p.Segment(seg), off, _ => calls++);
            p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
        }
        for (short x = 0; x <= 0xE5; x++)
            foreach (bool on in new[] { true, false })
            {
                calls = 0;
                long original = LogicCostTests.Count(p, 0x111D, 0x07E2, [(ushort)x, (ushort)(on ? 1 : 0)]) - calls;
                Assert.True(original == Catastrophes.ColumnCost(x, on), $"07E2({x}, {on}): original {original}, port {Catastrophes.ColumnCost(x, on)}");
            }
    }

    /// <summary>
    /// The new land 0E31:0361 for RANDOM (0379) and, since PR #439 (A085 removed), REAL land (0465: seeds and growth with five or
    /// six draws per try) on random field sizes, qualities and seeds. Counter-check (local): 18 → 17 for taking a field in
    /// 0465 turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0E31:0361 – instruction count of RANDOM and REAL land (with 0379, 0465 and 21FD:01BA)
    [GameDataFact]
    public void Random_land_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var initial = p.DataSegment();
        var r = new Random(0x0361);
        for (int n = 0; n < 300; n++)
        {
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
            p.WriteWord(L.FieldColumns, (ushort)r.Next(2, 10));
            p.WriteWord(L.FieldRows, (ushort)r.Next(2, 7));
            p.WriteByte(L.LandType, (byte)(n % 2));
            for (int i = 0; i < 9 * 6; i++) p.WriteByte((ushort)(L.FieldQuality + i), (byte)r.Next(4));
            uint seed = (uint)r.Next() * 2654435761u + (uint)n;
            p.WriteDword(OriginalProgram.RandomStateOffset, seed);
            var d = new Dgroup(p.DataSegment());
            var random = new OriginalRandom(new Clock(), seed);
            var cost = new LogicCost();
            NewGameLand.Create(d, random, cost);
            long original = LogicCostTests.Count(p, 0x0E31, 0x0361, []);
            Assert.True(original == cost.Instructions, $"0E31:0361 case {n}: original {original}, port {cost.Instructions}");
            Assert.True(p.RandomState == random.Seed, $"0E31:0361 case {n}: random state differs");
        }
    }

    private sealed class Host(LogicCost cost) : IDisasterHost
    {
        public void Emit(DisasterEvent e) { }

        public IEnumerable<FieldWait> PauseCheck(Dgroup d) => [];

        public IEnumerable<FieldWait> WaitLoop(Dgroup d, OriginalRandom random, short mode) => [];

        public LogicCost? Cost => cost;
    }

    /// <summary>The kinds' callees replaced by a far return (their own counts are the output's or charged by the port elsewhere).</summary>
    private static readonly (ushort Seg, ushort Off)[] KindStubs =
    [
        (0x186C, 0x0002), (0x21FD, 0x037D), (0x21FD, 0x0329), (0x21FD, 0x026C), (0x2295, 0x006D), (0x0A96, 0x001B),
        (0x0609, 0x1ED9), (0x0609, 0x1256), (0x0A69, 0x0288), (0x21FD, 0x060D), (0x21FD, 0x051F), (0x21FD, 0x0590),
        (0x111D, 0x07E2), (0x21A7, 0x0054), (0x21FD, 0x0185), (0x21FD, 0x0245),
    ];

    // [DIFFERENTIAL] 111D:0264 – own instruction count (with 0757, 0E31:0361, 21FD:01BA)
    // [DIFFERENTIAL] 111D:03B7 – own instruction count (with 0757, 0609:10D2, 21FD:01BA)
    // [DIFFERENTIAL] 111D:0519 – own instruction count (with 0757, 0609:10D2, 21FD:01BA)
    [GameDataTheory]
    [InlineData(0x0264)]
    [InlineData(0x03B7)]
    [InlineData(0x0519)]
    public void Kinds_cost_the_instructions_of_the_original(int kind)
    {
        for (int seed = 0; seed < 24; seed++)
        {
            var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
            p.Machine.Out8(0x21, 0xFF);
            LogicCostTests.Count(p, 0x21FD, 0x0245, []);
            var calls = new Dictionary<(ushort, ushort), long>();
            var columns = new List<(short X, bool On)>();
            foreach (var (seg, off) in KindStubs)
            {
                var key = (seg, off);
                p.Machine.AddCodeHook(p.Segment(seg), off, _ =>
                {
                    calls[key] = calls.GetValueOrDefault(key) + 1;
                    if (key == (0x111D, 0x07E2)) columns.Add(((short)p.StackArgument(0), (byte)p.StackArgument(1) == 1));
                });
                p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
            }
            var c = CatastropheDifferentialTests.CaseFor(seed);
            CatastropheDifferentialTests.SetState(p, c);
            // RANDOM and REAL land (0E31:0465, counted since PR #439)
            p.WriteByte(L.LandType, (byte)(seed % 2));
            p.Call(0x0825, 0x06CB);
            var d = new Dgroup(p.DataSegment().AsSpan(0, L.Size).ToArray());
            var random = new OriginalRandom(new Clock(), d.U32(L.RandomSeed));
            var cost = new LogicCost();
            var host = new Host(cost);
            var texts = DisasterTestTexts.From(p);
            var page = new RulePage();
            var run = kind switch
            {
                0x0264 => Catastrophes.LandRedrawn(d, random, host, page, texts),
                0x03B7 => Catastrophes.FieldsChanged(d, random, host, page, texts),
                _ => Catastrophes.FieldsCleared(d, random, host, page, texts),
            };
            foreach (var _ in run) { }
            var (lines, count) = kind switch
            {
                0x0264 => ((short)Catastrophes.Message0264, (short)2),
                0x03B7 => ((short)Catastrophes.Message03B7, (short)2),
                _ => ((short)Catastrophes.Message0519, (short)6),
            };
            var typed = new LogicCost();
            var d2 = new Dgroup(p.DataSegment().AsSpan(0, L.Size).ToArray());
            foreach (var _ in Catastrophes.TypeLines(d2, new Host(typed), page, texts, 0x28, 0, 0xF0, lines, count, 5, 3)) { }
            calls.Clear();
            columns.Clear();
            long original = LogicCostTests.Count(p, 0x111D, (ushort)kind, []);
            long n(ushort seg, ushort off) => calls.GetValueOrDefault((seg, off));
            original -= calls.Values.Sum();
            // the port charges these callees itself; replaced in the original
            long port = cost.Instructions - typed.Instructions
                - n(0x21FD, 0x026C) * Planting.PaletteCopyCost - n(0x21A7, 0x0054) * SoundCost.Effect(d)
                - n(0x21FD, 0x060D) * (5 + 3) - n(0x0609, 0x1ED9) * ReportCost.Background - n(0x0609, 0x1256) * ReportCost.Border
                - n(0x21FD, 0x0245) * Planting.PauseCheckCost - columns.Sum(k => Catastrophes.ColumnCost(k.X, k.On));
            Assert.True(original == port, $"111D:{kind:X4} {c}: original {original}, port {port}");
        }
    }
}
