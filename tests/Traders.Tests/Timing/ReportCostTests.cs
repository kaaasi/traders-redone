using Traders.Core.State;
using Traders.Core.Week;
using Traders.RefEmu;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the week report 0825:000A (#429 A063, rechenzeit-folge part 1): for random data segments the own
/// instructions of the report's routines (<see cref="ReportCost"/>) equal those the original executes from entry to return
/// (RefEmu, interrupts masked, the test's call subtracted as in <see cref="LogicCostTests.Count"/>). The routines the output
/// layers charge themselves – list routines 0A96, helpers 0A69, the driver's 23CD:05B6, the page, palette and object routines
/// of 21FD/21AF – and the sub-routines a test leaves to its own count are stubbed with a far return, one instruction per call
/// subtracted.
/// </summary>
public class ReportCostTests(ITestOutputHelper output)
{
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

    /// <summary>The output routines the report's drawing routines call (charged by the output layers).</summary>
    private static readonly (ushort, ushort)[] Outputs =
    [
        (0x0A96, 0x001B), (0x0A96, 0x0030), (0x0A96, 0x0267), (0x0A96, 0x0433), (0x0A96, 0x0481), (0x0A96, 0x04D7),
        (0x0A96, 0x0525), (0x0A96, 0x057A), (0x0A96, 0x05FB), (0x0A96, 0x06A8), (0x0A96, 0x000A),
        (0x0A69, 0x000B), (0x0A69, 0x002C), (0x0A69, 0x00D3), (0x0A69, 0x0164), (0x23CD, 0x05B6),
    ];

    private static long Run(OriginalProgram p, Func<long> stubs, ushort seg, ushort off, params ushort[] args)
    {
        long before = stubs();
        long n = LogicCostTests.Count(p, seg, off, args);
        return n - (stubs() - before);
    }

    /// <summary>A random data segment for the report: ranks, wealth, week, history, scale, target, wealth sources.</summary>
    private static void Arrange(OriginalProgram p, Random r, int n)
    {
        void B(int o, int v) => p.WriteByte((ushort)o, unchecked((byte)v));
        void W(int o, int v) => p.WriteWord((ushort)o, unchecked((ushort)v));
        void D(int o, int v) => p.WriteDword((ushort)o, unchecked((uint)v));
        int Big() => r.Next(4) switch
        {
            0 => r.Next(int.MinValue, int.MaxValue),
            1 => r.Next(-300, 300),
            _ => r.Next(-20_000, 2_000_000),
        };
        for (int i = 0; i < 4; i++)
        {
            B(L.Rank + i, r.Next(4));
            B(L.RankUnique + i, r.Next(4));
            D(L.CurrentWealth + 4 * i, Big());
            D(L.Cash + 4 * i, Big());
            B(L.FieldCount + i, r.Next(0, 20));
            B(L.Gems + i, r.Next(-2, 11));
            W(L.GemCredit + 2 * i, r.Next(-100, 2001));
            W(L.Rockets + 2 * i, r.Next(0, 12));
            W(L.Oil + 2 * i, r.Next(0, 41));
            for (int k = 0; k < 4; k++)
            {
                W(L.Stock + 8 * i + 2 * k, r.Next(-50, 3000));
                B(L.FieldsByKind + 4 * i + k, r.Next(0, 6));
            }
            for (int w = 0; w < L.WealthHistoryLength; w++) D(L.WealthHistory + 0xA0 * i + 4 * w, Big());
        }
        // at least one player on rank 0 (0825:06CB always leaves one; 02D7 divides an uninitialised local otherwise)
        B(L.Rank + r.Next(4), 0);
        W(L.Week, n % 7 == 0 ? r.Next(-1, 3) : r.Next(0, 300));
        int scale = r.Next(5) switch { 0 => r.Next(-500, 0), 1 => r.Next(1, 11), 2 => r.Next(11, 101), _ => r.Next(101, 32000) };
        W(ReportLayout.GraphScale, scale);
        D(L.Target, r.Next(3) == 0 ? r.Next() : r.Next(1, 6) * 10000);
        B(L.GemTrading, r.Next(2));
        B(L.OilConsumption, r.Next(3));
        W(L.LandPrice, r.Next(100, 551));
        W(L.RocketPrice, r.Next(0, 3000));
        W(L.OilPrice, r.Next(1, 300));
        D(L.BaseUnit, r.Next(3) == 0 ? r.Next(int.MaxValue) : r.Next(100, 200000));
        D(L.GemPriceFactor, r.Next(40, 161));
        for (int k = 0; k < 4; k++) W(L.WarePrice + 2 * k, r.Next(1, 300));
    }

    // [DIFFERENTIAL] 0825:0072 – own instruction count (with 0609:1ED9, 1256, 1F04, 1879 and 21FD:05DB)
    // [DIFFERENTIAL] 0825:0178 – own instruction count (with 0825:086F, 088D, 08EB, 096D, 0813)
    // [DIFFERENTIAL] 0825:02D7 – instruction count (with LDIV 0000:4F89)
    // [DIFFERENTIAL] 0825:0364 – own instruction count (with LXMUL 0000:4F4E and LUDIV 0000:4F90)
    // [DIFFERENTIAL] 0825:047D – own instruction count (with LMOD 0000:4F98 and LXMUL)
    // [DIFFERENTIAL] 0825:0560 – own instruction count (with LDIV)
    [GameDataFact]
    public void Drawing_routines_cost_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        // debts and a scale beyond 16 bits (#541): the corrected values, the original's instructions; only the credit's division has none
        bool wideCredit = false;
        int tables = 0;
        p.CorrectMoney(h => wideCredit |= h == (0x0825, 0x095F));
        var initial = p.DataSegment();
        var stubs = Stub(p, Outputs);
        var r = new Random(0x0825);
        var wrong = new List<string>();
        for (int n = 0; n < 600; n++)
        {
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
            Arrange(p, r, n);
            var d = new Dgroup(p.DataSegment());
            void Check(string name, long port, long original)
            {
                if (port != original) wrong.Add($"{name} case {n}: original {original}, port {port}");
            }
            Check("0072", ReportCost.Frame(d), Run(p, stubs, 0x0825, 0x0072));
            wideCredit = false;
            var table = (Port: ReportCost.Table(new Dgroup(p.DataSegment())), Original: Run(p, stubs, 0x0825, 0x0178));
            if (!wideCredit)
            {
                Check("0178", table.Port, table.Original);
                tables++;
            }
            d = new Dgroup(p.DataSegment());
            Check("02D7", ReportCost.Scale(d), Run(p, stubs, 0x0825, 0x02D7));
            // 0364, 047D and 0560 with the scale of the case (02D7 just set its own; the random one again unless 0)
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), d.Bytes.ToArray());
            d = new Dgroup(p.DataSegment());
            Check("0364", ReportCost.Scale0364(d), Run(p, stubs, 0x0825, 0x0364));
            Check("047D", ReportCost.Weeks(d), Run(p, stubs, 0x0825, 0x047D));
            Check("0560", ReportCost.Graph(d), Run(p, stubs, 0x0825, 0x0560));
        }
        foreach (var w in wrong.Take(30)) output.WriteLine(w);
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
        Assert.True(tables > 450, $"{tables} counts of 0178 compared");
    }

    // [DIFFERENTIAL] 0825:09C9 – own instruction count (VGA and other cards)
    // [DIFFERENTIAL] 0825:000A – own instruction count (arg 1 and 0)
    [GameDataFact]
    public void Report_and_wipe_cost_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var stubs = Stub(p, [.. Outputs, (0x21FD, 0x0590), (0x21FD, 0x03EB), (0x21FD, 0x04DA), (0x21FD, 0x051F), (0x21AF, 0x04CD),
            (0x0825, 0x06CB), (0x186C, 0x0002), (0x0825, 0x09C9), (0x0825, 0x0072), (0x0825, 0x0178), (0x0825, 0x02D7),
            (0x0825, 0x0364), (0x0825, 0x047D), (0x0825, 0x0560), (0x0A96, 0x0C3F), (0x21FD, 0x026C), (0x21FD, 0x0329),
            (0x21FD, 0x0004)]);
        for (ushort arg = 0; arg <= 1; arg++)
        {
            long port = ReportCost.Entry(arg) + ReportCost.Body + ReportCost.BeforeWaitLoop(arg) + (arg == 1 ? ReportCost.AfterWaitLoop : 0);
            long original = Run(p, stubs, 0x0825, 0x000A, arg);
            output.WriteLine($"000A({arg}): original {original}, port {port}");
            Assert.True(original == port, $"0825:000A({arg}): original {original}, port {port}");
        }
        // 09C9 itself in a program of its own (stubbed above)
        p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        stubs = Stub(p, [.. Outputs, (0x21FD, 0x0590), (0x21FD, 0x03EB), (0x21FD, 0x04DA), (0x21FD, 0x051F), (0x21AF, 0x04CD)]);
        foreach (short card in new short[] { 1, 0, 2 })
        {
            p.WriteWord(0x090E, unchecked((ushort)card));
            long port = ReportCost.WipeEntry + ReportCost.WipeLoopEntry + ReportCost.WipeEnd + ReportCost.WipeExit;
            for (int si = 0; si <= 0x13F; si++) port += ReportCost.WipeBeforeStep(si) + ReportCost.WipeAfterStep(si, card == 1);
            long original = Run(p, stubs, 0x0825, 0x09C9);
            output.WriteLine($"09C9 card {card}: original {original}, port {port}");
            Assert.True(original == port, $"0825:09C9 card {card}: original {original}, port {port}");
        }
    }
}
