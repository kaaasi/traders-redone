using Traders.Core;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.Core.Week;
using Traders.RefEmu;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the wait loop 21FD:0004 beyond the planting (#429 A080, PR #432): the indicator 1F63:113E of mode 4 (with
/// 1F63:104B and random(200)) and the report's mark 0825:0686 of mode 2 (with the own instructions of 21FD:060D) charge the
/// instructions the original executes from entry to return (RefEmu, interrupts masked, the test's call subtracted as in
/// <see cref="LogicCostTests.Count"/>); the list routines of 0A96 and the page flip 21FD:051F, which the output counts, are
/// stubbed with a far return and subtracted per call.
/// </summary>
public class WaitLoopCostTests
{
    private sealed class Clock : IClockInput
    {
        public int TimeSeconds() => 0;
    }

    /// <summary>Replaces the routines at <paramref name="sites"/> with a far return and counts their calls.</summary>
    private static Func<long> Stub(OriginalProgram p, params (ushort Segment, ushort Offset)[] sites)
    {
        long calls = 0;
        foreach (var (seg, off) in sites)
        {
            p.Machine.AddCodeHook(p.Segment(seg), off, _ => calls++);
            p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
        }
        return () => calls;
    }

    // [DIFFERENTIAL] 1F63:113E – instruction count (with 1F63:104B and 21FD:01BA)
    [GameDataFact]
    public void Indicator_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var stubs = Stub(p, (0x0A96, 0x0030));
        var r = new Random(0x113E);
        int on = 0, off = 0;
        for (int i = 0; i < 3000; i++)
        {
            sbyte n = (sbyte)((i % 4) switch { 0 => 1, 1 => r.Next(2, 9), 2 => 0, _ => r.Next(-128, 128) });
            uint seed = (uint)r.Next() * 2654435761u + (uint)r.Next(2);
            p.WriteByte(WaitLoopLayout.IndicatorCountdown, unchecked((byte)n));
            p.WriteDword(OriginalProgram.RandomStateOffset, seed);
            var d = new Dgroup(p.DataSegment());
            var random = new OriginalRandom(new Clock(), seed);
            var cost = new LogicCost();
            new WaitLoop(d, random, KeyboardOnlyDevices.Instance, 4) { Cost = cost }.Indicator();
            long before = stubs();
            long original = LogicCostTests.Count(p, 0x1F63, 0x113E, []);
            long drawn = stubs() - before;
            original -= drawn;
            if (drawn > 0 && n <= 0) on++;
            if (drawn > 0 && n > 0) off++;
            Assert.True(original == cost.Instructions, $"1F63:113E countdown {n} seed {seed:X8}: original {original}, port {cost.Instructions}");
            Assert.True(p.ReadByte(WaitLoopLayout.IndicatorCountdown) == d.U8(WaitLoopLayout.IndicatorCountdown) && p.RandomState == random.Seed,
                $"1F63:113E countdown {n} seed {seed:X8}: state differs");
        }
        Assert.True(on > 0 && off > 0, $"switched on {on}, off {off} times");
    }

    // [DIFFERENTIAL] 0825:0686 – instruction count (with the own instructions of 21FD:060D)
    [GameDataFact]
    public void Report_mark_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var stubs = Stub(p, (0x0A96, 0x001B), (0x0A96, 0x0267), (0x0A96, 0x06A8), (0x21FD, 0x051F));
        for (ushort player = 0; player < 4; player++)
        {
            long before = stubs();
            long original = LogicCostTests.Count(p, 0x0825, 0x0686, [player]);
            Assert.Equal(5, stubs() - before);
            original -= 5;
            Assert.True(original == WaitLoop.ReportMarkCostBeforeFlip + WaitLoop.ReportMarkCostAfterFlip,
                $"0825:0686({player}): original {original}, port {WaitLoop.ReportMarkCostBeforeFlip + WaitLoop.ReportMarkCostAfterFlip}");
        }
    }
}
