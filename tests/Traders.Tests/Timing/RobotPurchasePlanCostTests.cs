using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.Tests.Ai;
using L = Traders.Core.Ai.RobotPurchaseLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the purchase plan of the computers 16D6:000E (#429 A063, spur rechenzeit-phasen part 5): for the random data
/// segments of <see cref="RobotPurchaseDifferentialTests"/> the instructions the port charges equal those the original executes
/// from the entry to the return (RefEmu, hardware interrupts masked, the call overhead measured, <see cref="LogicCostTests.Count"/>).
/// Before, the set-up of the shop (plan, 1C68:0B75, 17FE, palette) was a measured amount per computer. Counter-check (local):
/// 16D6:0499 1 instruction more → all routines red.
/// </summary>
public class RobotPurchasePlanCostTests
{
    private static void Same(List<string> wrong, string label, long original, long port)
    {
        if (original != port) wrong.Add($"{label}: original {original}, port {port}");
    }

    private static long Port(Dgroup d, Action<Dgroup, OriginalRandom, LogicCost> port)
    {
        var ds = new Dgroup((byte[])d.Bytes.Clone());
        var random = new OriginalRandom(new RecordedClock([]), ds.U32(DgroupLayout.RandomSeed));
        var cost = new LogicCost();
        port(ds, random, cost);
        return cost.Instructions;
    }

    // [DIFFERENTIAL] 16D6:000E – instruction count (with 0825:06CB, 0067 and 05DB)
    // [DIFFERENTIAL] 16D6:0067 – instruction count (with 1C68:0A28, 150F:1B56, LDIV, random, 037C and 01ED)
    // [DIFFERENTIAL] 16D6:01ED – instruction count (with 0499 and 02F7)
    // [DIFFERENTIAL] 16D6:037C – instruction count (with 0499 and 057C)
    // [DIFFERENTIAL] 16D6:0499 – instruction count
    // [DIFFERENTIAL] 16D6:02F7 – instruction count
    // [DIFFERENTIAL] 16D6:057C – instruction count
    // [DIFFERENTIAL] 16D6:05DB – instruction count (with 0823)
    [GameDataFact]
    public void Plan_routines_cost_the_instructions_of_the_original()
    {
        var h = new RobotPurchaseHarness();
        var p = h.P;
        p.Machine.Out8(0x21, 0xFF);
        var r = new Random(0x0E16);
        var wrong = new List<string>();
        for (int n = 0; n < 1200; n++)
        {
            var d = RobotPurchaseDifferentialTests.Arrange(h, r);
            int money = r.Next(6) switch { 0 => r.Next(0, 60), 1 => r.Next(-2000, 0), 2 => r.Next(20000, 2_000_000), _ => r.Next(0, 8000) };
            ushort lo = (ushort)money, hi = (ushort)(money >> 16);
            switch (n % 8)
            {
                case 0:
                    h.Load(d);
                    Same(wrong, $"000E case {n}", LogicCostTests.Count(p, 0x16D6, 0x000E, []), Port(d, (x, rnd, c) => RobotPurchase.Plan(x, rnd, c)));
                    break;
                case 1:
                    h.Load(d);
                    Same(wrong, $"0067 case {n}", LogicCostTests.Count(p, 0x16D6, 0x0067, []), Port(d, (x, rnd, c) => RobotPurchase.PlanPlayer(x, rnd, c)));
                    break;
                case 2:
                    h.Load(d);
                    Same(wrong, $"01ED case {n}", LogicCostTests.Count(p, 0x16D6, 0x01ED, [lo, hi]), Port(d, (x, _, c) => RobotPurchase.BuyParts(x, money, c)));
                    break;
                case 3:
                    if (r.Next(3) == 0) d.Set(L.RobotItemLimit + 14, (ushort)7);
                    h.Load(d);
                    Same(wrong, $"037C case {n}", LogicCostTests.Count(p, 0x16D6, 0x037C, [lo, hi]), Port(d, (x, _, c) => RobotPurchase.BuyStock(x, money, c)));
                    break;
                case 4:
                {
                    short item = (short)r.Next(1, 8), count = (short)(r.Next(6) == 0 ? r.Next(-5, 2000) : r.Next(0, 30));
                    if (r.Next(4) == 0) d.Set(L.RobotItemLimit + 2 * item, (ushort)r.Next(0x10000));
                    h.Load(d);
                    Same(wrong, $"0499({item},{count}) case {n}", LogicCostTests.Count(p, 0x16D6, 0x0499, [(ushort)item, (ushort)count]),
                        Port(d, (x, _, c) => RobotPurchase.BuyItem(x, item, count, c)));
                    break;
                }
                case 5:
                {
                    short slot = (short)r.Next(0, 3), level = (short)(r.Next(8) == 0 ? r.Next(-2, 9) : r.Next(0, 7));
                    if (r.Next(3) == 0) d.Set(L.PlanMoney, r.Next(-70000, 70000)); // the high words of the long compare
                    h.Load(d);
                    Same(wrong, $"02F7({slot},{level}) case {n}", LogicCostTests.Count(p, 0x16D6, 0x02F7, [(ushort)slot, (ushort)level]),
                        Port(d, (x, _, c) => RobotPurchase.BuyPart(x, slot, level, c)));
                    break;
                }
                case 6:
                {
                    short type = (short)r.Next(0, 4);
                    if (r.Next(3) == 0) d.Set(L.PlanMoney, r.Next(-70000, 70000));
                    h.Load(d);
                    Same(wrong, $"057C({type}) case {n}", LogicCostTests.Count(p, 0x16D6, 0x057C, [(ushort)type]),
                        Port(d, (x, _, c) => RobotPurchase.BuyType(x, type, c)));
                    break;
                }
                default:
                    h.Load(d);
                    Same(wrong, $"05DB case {n}", LogicCostTests.Count(p, 0x16D6, 0x05DB, []), Port(d, (x, _, c) => RobotPurchase.BuildList(x, c)));
                    break;
            }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
    }
}
