using Traders.Core.State;
using Traders.Core.Trade;
using Traders.Tests.Trade;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;
using Flow = Traders.Core.Trade.Trade;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the trade 0B9F:0002 (#429 A063, rechenzeit-folge part 5; finding docs/routines/0B9F_0002_handel.md): the
/// whole trade in the RefEmu with <see cref="TradeFlowHarness"/> in its cost mode (sound, frames, pages, lists, controls, pause
/// check, the computer 141D and the output's drawing primitives stubbed; the drawing routines of 0C29 whose own instructions
/// the core counts run), the port's <see cref="Flow.Run"/> with a <see cref="Traders.Core.Phases.LogicCost"/>. Between two
/// consecutive recorded calls (the sound calls left out as points) the port charges exactly the instructions the original
/// executes, its stubs' far returns subtracted (the output, the controls, the pause check and the computer count those
/// routines), the port's sound effect charges subtracted and the 6 instructions of 2295:0062 after its point (the output
/// counts it). States: the trade of weeks 0–3 of a real game with scripted actions (as <see cref="TradeFlowDifferentialTests"/>).
/// </summary>
public class TradeCostTests(ITestOutputHelper output)
{
    private static readonly Lazy<TradeFlowHarness> Shared = new(() => new TradeFlowHarness(costs: true));

    /// <summary>Instructions of 2295:0062 (charged by the output's command list).</summary>
    private const long NumberFillBody = 6;

    // [DIFFERENTIAL] 0B9F:0002 – instruction count between the calls of the whole trade (real game, weeks 0–3)
    // [DIFFERENTIAL] 0C29:0086 – instruction count of the opening (with 0635, 065C, 0739, 109F, 09BB, 0B60, 0E01, 0CC1, 04BD)
    // [DIFFERENTIAL] 0C29:01B7 – instruction count of the bidding (with 0B9F:0321, 0586, 04FC, 0549, 0C29:0FB9, 0323, 03B2, 1108)
    // [DIFFERENTIAL] 0B9F:00FE – instruction count of the role choice (with 0C29:0F68, 21FD:04F9)
    [GameDataFact]
    public void Trade_costs_the_instructions_of_the_original()
    {
        var entries = TradeRealGameDifferentialTests.Entries;
        var wrong = new List<string>();
        long stretches = 0;
        for (int week = 0; week < entries.Count; week++)
            foreach (int humans in new[] { 0, 0b0101, 0b1111 })
            {
                var d = new Dgroup((byte[])entries[week].Clone());
                for (int p = 0; p < 4; p++)
                    if ((humans >> p & 1) != 0) d.Set(L.IsComputer + p, (byte)0);
                stretches += Check($"week {week} humans {humans:X}", d, TradeFlowDifferentialTests.Script(week * 3 + humans), wrong);
            }
        foreach (var w in wrong.Take(40)) output.WriteLine(w);
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {stretches} stretches differ: {string.Join("; ", wrong.Take(8))}");
    }

    /// <summary>Full tanks (100 rows, 1,000 to 1,009 units) against the unchanged original (#546, review #553 A1).</summary>
    // [DIFFERENTIAL] 0C29:109F – instruction count with full tanks
    [GameDataFact]
    public void Full_tanks_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        long stretches = 0;
        foreach (int stock in new[] { 1_000, 1_009 })
        {
            var d = new Dgroup((byte[])TradeRealGameDifferentialTests.Entries[2].Clone());
            for (int i = 0; i < 16; i++) d.Set(L.Stock + 2 * i, (short)stock);
            stretches += Check($"stock {stock}", d, TradeFlowDifferentialTests.Script(stock), wrong);
        }
        foreach (var w in wrong.Take(40)) output.WriteLine(w);
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {stretches} stretches differ: {string.Join("; ", wrong.Take(8))}");
    }

    private static long Check(string label, Dgroup input, Func<int, Func<int, byte>, sbyte[]> script, List<string> wrong)
    {
        var h = Shared.Value;
        var original = h.RunOriginal(input, 0x0B9F, 0x0002, [], script);
        Assert.True(original.Fault is null, $"{label}: original faulted: {original.Fault?.Message}");
        var d = new Dgroup((byte[])input.Bytes.Clone());
        var rec = new TradeHarness.Recorder(null, script);
        rec.CountCosts();
        foreach (var _ in Flow.Run(d, rec.Random, rec, rec)) { }
        Assert.Equal(original.Calls.Count, rec.Calls.Count);
        for (int i = 0; i < original.Calls.Count; i++)
            Assert.True(original.Calls[i] == rec.Calls[i], $"{label}: call {i}: original {original.Calls[i]}, port {rec.Calls[i]}");
        long lastOriginal = h.EntryStamp, lastStubs = 0, lastPort = 0, lastSound = 0, stretches = 0;
        string from = "entry 0B9F:0002";
        bool fill = false;
        void Compare(long original, long port, string to)
        {
            stretches++;
            if (fill) original -= NumberFillBody;
            if (original != port) wrong.Add($"{label}: {from} → {to}: original {original}, port {port}");
        }
        for (int i = 0; i < original.Calls.Count; i++)
        {
            string call = original.Calls[i];
            if (call.StartsWith("Sound(", StringComparison.Ordinal)) continue;
            Compare(h.Stamps[i] - lastOriginal - (h.StubsBefore[i] - lastStubs), rec.Stamps[i] - lastPort - (rec.SoundBefore[i] - lastSound),
                $"{i} {call}");
            (lastOriginal, lastStubs, lastPort, lastSound) = (h.Stamps[i], h.StubsBefore[i], rec.Stamps[i], rec.SoundBefore[i]);
            from = $"{i} {call}";
            fill = call.StartsWith("NumberFill(", StringComparison.Ordinal);
        }
        Compare(h.ReturnStamp + 1 - lastOriginal - (h.StubsAtReturn - lastStubs), rec.Cost!.Instructions - lastPort - (rec.Sound - lastSound),
            "return");
        return stretches;
    }
}
