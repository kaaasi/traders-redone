using Traders.Core.Ending;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Ending;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the end check 20B3:0005 up to its decision (#429, review P3-4 of PR #434): where the game goes on, the
/// instructions <see cref="EndCheck.Decide(Dgroup, LogicCost?)"/> charges (the ranking 0825:06CB, the comparison loop, the key
/// test, the return with AL = 0) equal those the original executes from the entry to its return (RefEmu, hardware interrupts
/// masked, <see cref="LogicCostTests.Count"/>). Where the game ends, the original runs into the end screens 20B3:0053, which the
/// test replaces by the routine's epilogue (pop bp, retf: <see cref="Epilogue"/> instructions more than the port charges up to
/// the jump). The states are those of <see cref="EndCheckDifferentialTests"/> and random wealth around random targets.
/// In the whole game this work falls into the first wait of the next week call, which no time-axis test checks alone.
/// </summary>
public class EndCheckCostTests
{
    private const ushort Segment = 0x20B3, Entry = 0x0005, EndScreens = 0x0053;

    /// <summary>The patched epilogue at 20B3:0053 (pop bp, retf) that the original executes and the port does not charge.</summary>
    private const long Epilogue = 2;

    // [DIFFERENTIAL] 20B3:0005 – instruction count up to the decision (with 0825:06CB), the game going on and ending
    [GameDataFact]
    public void Decision_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        p.CorrectMoney(); // wealth and target compared with sign (#541): the same instructions, another branch for debts
        ushort seg = p.Segment(Segment);
        p.Machine.Mem.Write8(seg, EndScreens, 0x5D);                  // pop bp
        p.Machine.Mem.Write8(seg, (ushort)(EndScreens + 1), 0xCB);    // retf
        bool ended = false;
        p.Machine.AddCodeHook(seg, EndScreens, _ => ended = true);
        var cases = EndCheckDifferentialTests.Cases().Select(x => ((uint[])x[0], (uint)x[1], (bool)x[2])).ToList();
        var r = new Random(0x20B3);
        for (int n = 0; n < 200; n++)
        {
            uint target = (n % 4) switch { 0 => (uint)r.Next(1, 200_000), 1 => (uint)r.Next() * 3u, 2 => 0x0001_0000u * (uint)r.Next(1, 8), _ => 50_000 };
            // every second state below the target for all four (the game goes on unless the key is held)
            bool below = n % 2 == 0;
            var wealth = Enumerable.Range(0, 4).Select(_ => below
                ? target - 1 - (uint)r.Next(0, (int)Math.Min(target, 70_000u))
                : r.Next(4) switch
                {
                    0 => target - (uint)r.Next(0, 3),
                    1 => target + (uint)r.Next(0, 3),
                    2 => (uint)r.Next(),
                    _ => target / 2,
                }).ToArray();
            cases.Add((wealth, target, r.Next(5) == 0));
        }
        int goesOn = 0, ends = 0;
        foreach (var (wealth, target, keyHeld) in cases)
        {
            EndCheckDifferentialTests.SetWealth(p, wealth);
            p.WriteDword((ushort)DgroupLayout.Target, target);
            p.WriteByte((ushort)(DgroupLayout.KeyState + EndCheck.EndKey), keyHeld ? (byte)1 : (byte)0);
            var d = new Dgroup(p.DataSegment().AsSpan(0, DgroupLayout.Size).ToArray());
            var cost = new LogicCost();
            bool portEnds = EndCheck.Decide(d, cost);
            ended = false;
            long original = LogicCostTests.Count(p, Segment, Entry, []);
            string label = $"wealth {string.Join(" ", wealth.Select(x => x.ToString("X8")))}, target {target:X8}, key {keyHeld}";
            Assert.True(ended == portEnds, $"{label}: original ends {ended}, port {portEnds}");
            long port = cost.Instructions + (ended ? Epilogue : 0);
            Assert.True(original == port, $"{label}: original {original} instructions, port {port}");
            if (ended) ends++;
            else goesOn++;
        }
        Assert.True(goesOn > 50 && ends > 50, $"{goesOn} states going on, {ends} ending");
    }
}
