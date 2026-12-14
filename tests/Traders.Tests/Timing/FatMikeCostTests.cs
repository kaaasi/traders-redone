using Traders.Core;
using Traders.Core.FatMike;
using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;
using F = Traders.Core.FatMike.FatMikePhase;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of Fat Mike's logic routines (#429 A063, spur rechenzeit-kampf part 5; finding
/// docs/routines/1F63_000F_fatmike.md): for random data segments the instructions of 1F63:0390 (prices, with random
/// 21FD:01BA), 1F63:064A (a computer's choice), 1F63:0711 (verdicts, with 0A8A) and 1F63:0C82 (largest stock) in the RefEmu from
/// entry to return (interrupts masked, the test's call subtracted as in <see cref="LogicCostTests.Count"/>) equal what
/// <see cref="FatMikePhase.Prices"/>, <see cref="FatMikePhase.Decide"/>, <see cref="FatMikePhase.Verdicts"/> and
/// <see cref="FatMikePhase.MaxStock"/> charge; the data segment and the random state agree as well.
/// </summary>
public class FatMikeCostTests(ITestOutputHelper output)
{
    private static void Arrange(OriginalProgram p, Random r)
    {
        void B(int o, int v) => p.WriteByte((ushort)o, unchecked((byte)v));
        void W(int o, int v) => p.WriteWord((ushort)o, unchecked((ushort)v));
        short Stock() => (short)(r.Next(6) switch
        {
            0 => r.Next(short.MinValue, short.MaxValue + 1),
            1 => 0,
            2 => r.Next(-5, 5),
            3 => r.Next(2000, 9000),
            _ => r.Next(0, 400),
        });
        B(L.ActivePlayer, r.Next(4));
        W(L.Week, r.Next(5) switch { 0 => r.Next(0, 4), 1 => r.Next(-20, 0), 2 => r.Next(short.MinValue, short.MaxValue), _ => r.Next(0, 40) });
        W(F.Unit, r.Next(4) switch { 0 => 1, 1 => r.Next(1, 3), 2 => r.Next(-5, -1), _ => r.Next(1, 300) });
        W(F.Price, r.Next(4) switch { 0 => 999, 1 => r.Next(-10, 10), 2 => r.Next(short.MinValue, short.MaxValue), _ => r.Next(10, 300) });
        W(F.Base, r.Next(3) == 0 ? r.Next(short.MinValue, short.MaxValue) : r.Next(0, 31));
        W(F.Lot, r.Next(6) switch { 0 => r.Next(-3, 0), 1 => r.Next(3, 6), _ => r.Next(0, 3) });
        W(F.Cheapest, r.Next(4));
        B(F.NobodyPaid, r.Next(4) switch { 0 => 1, 1 => r.Next(256), _ => 0 });
        B(F.Contest, r.Next(3) switch { 0 => 1, 1 => r.Next(256), _ => 0 });
        B(FieldGrid.FreeFields, r.Next(3) switch { 0 => r.Next(-128, 0), 1 => r.Next(0, 4), _ => r.Next(4, 60) });
        p.WriteDword((ushort)L.RandomSeed, unchecked((uint)r.Next(int.MinValue, int.MaxValue)));
        for (int i = 0; i < 4; i++)
        {
            W(L.Stock + 6 + 8 * i, Stock());
            B(L.FatMikeFlag + i, r.Next(4) switch { 0 => 1, 1 => r.Next(256), _ => 0 });
            W(F.Paid + 2 * i, r.Next(4) switch { 0 => 1, 1 => r.Next(-2, 3), _ => 0 });
            B(F.Verdict + i, r.Next(3));
            B(L.FieldCount + i, r.Next(4) == 0 ? r.Next(256) : r.Next(0, 30));
            for (int k = 0; k < 4; k++) B(FieldGrid.OwnedKinds + 4 * i + k, r.Next(4) == 0 ? r.Next(256) : r.Next(0, 10));
            B(L.IsComputer + i, r.Next(2));
        }
        // sometimes equal largest stocks
        if (r.Next(3) == 0) W(L.Stock + 6 + 8 * r.Next(4), p.ReadWord((ushort)(L.Stock + 6 + 8 * r.Next(4))));
    }

    // [DIFFERENTIAL] 1F63:0390 – instruction count (with random 21FD:01BA)
    // [DIFFERENTIAL] 1F63:064A – instruction count (with random 21FD:01BA)
    // [DIFFERENTIAL] 1F63:0711 – instruction count (with 0A8A)
    // [DIFFERENTIAL] 1F63:0C82 – instruction count
    [GameDataFact]
    public void Logic_routines_cost_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var initial = p.DataSegment();
        var r = new Random(0x1F63);
        var wrong = new List<string>();
        var paths = new HashSet<(int, long)>();
        for (int n = 0; n < 8000; n++)
        {
            int kind = n % 4;
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
            Arrange(p, r);
            var d = new Dgroup(p.DataSegment());
            var random = new OriginalRandom(new RecordedClock([]), d.U32(L.RandomSeed));
            var cost = new LogicCost();
            switch (kind)
            {
                case 0: F.Prices(d, random, cost); break;
                case 1: F.Decide(d, random, cost); break;
                case 2: F.Verdicts(d, cost); break;
                default: F.MaxStock(d, cost); break;
            }
            ushort entry = kind switch { 0 => 0x0390, 1 => 0x064A, 2 => 0x0711, _ => 0x0C82 };
            if (kind == 0 && d.S16(F.Unit) == 0) continue;
            long original = LogicCostTests.Count(p, 0x1F63, entry, []);
            string name = $"{entry:X4}";
            var after = p.DataSegment();
            for (int i = 0; i < L.Size; i++)
                if (after[i] != d.Bytes[i] && i != L.RandomSeed && i != L.RandomSeed + 1 && i != L.RandomSeed + 2 && i != L.RandomSeed + 3)
                {
                    wrong.Add($"{name} case {n}: DS:{i:X4} differs");
                    break;
                }
            if (original != cost.Instructions) wrong.Add($"{name} case {n}: original {original}, port {cost.Instructions}");
            if (p.RandomState != random.Seed) wrong.Add($"{name} case {n}: random state differs");
            paths.Add((kind, original));
        }
        foreach (var w in wrong.Take(30)) output.WriteLine(w);
        for (int k = 0; k < 4; k++) output.WriteLine($"kind {k}: {paths.Count(x => x.Item1 == k)} different counts");
        Assert.True(wrong.Count == 0, $"{wrong.Count} cases differ: {string.Join("; ", wrong.Take(10))}");
        Assert.All(Enumerable.Range(0, 4), k => Assert.True(paths.Count(x => x.Item1 == k) >= 8, $"kind {k}: too few paths"));
    }
}
