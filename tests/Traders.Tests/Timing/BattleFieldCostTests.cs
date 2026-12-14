using Traders.Core;
using Traders.Core.Phases;
using Traders.Core.Robots.Field;
using Traders.Core.State;
using Traders.Tests.Robots.Field;
using Xunit.Abstractions;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the battle field 1E7E:0004 (#429 A063/A070, spur rechenzeit-phasen part 5): for the four real robot weeks
/// of <see cref="RobotFieldStates"/> and varied inputs (<see cref="BattleFieldDifferentialTests.Vary"/>) the instructions the
/// original executes from the entry of 0004 to its return (RefEmu, interrupts not counted, the call overhead measured) equal
/// those the core charges (<see cref="BattleField.Build"/>: the own instructions of 1E7E, random 21FD:01BA, the cell routines)
/// plus those the output layers count for the list routines 0A96 when they play the field's commands
/// (<see cref="Traders.Vga.ModeXDriver.Instructions"/>). Counter-check (local): 1E7E:07AA 1 instruction more → all 28 cases red.
/// </summary>
public sealed class BattleFieldCostTests(ITestOutputHelper output)
{
    private const long Budget = 40_000_000;

    private static (long Original, long Core, long Output) Cost(BattleFieldDifferentialTests.Case c)
    {
        long overhead = Overhead(c);
        c.Begin();
        var cost = new LogicCost();
        BattleField.Build(c.D, c.Random, c.Commands, cost);
        c.D.Set(DgroupLayout.RandomSeed, c.Random.Seed);
        var m = c.P.Machine;
        long i = m.Cpu.InstructionCount, q = m.InterruptInstructions;
        c.P.CallWithBudget(Budget, 0x1E7E, 0x0004);
        long original = m.Cpu.InstructionCount - i - (m.InterruptInstructions - q) - overhead;
        long before = c.Layers.Driver.Instructions;
        c.AssertSame("cost case"); // plays the port's commands into the output layers
        long output = c.Layers.Driver.Instructions - before;
        return (original, cost.Instructions, output);
    }

    /// <summary>Instructions of the test's far call around a routine: a call of the pause test 21FD:0245 (no pause key: 6 of its own).</summary>
    private static long Overhead(BattleFieldDifferentialTests.Case c)
    {
        var p = c.P;
        byte key = p.ReadByte(DgroupLayout.KeyState + 0x19);
        p.WriteByte(DgroupLayout.KeyState + 0x19, 0);
        long i = p.Machine.Cpu.InstructionCount, q = p.Machine.InterruptInstructions;
        p.Call(0x21FD, 0x0245);
        long overhead = p.Machine.Cpu.InstructionCount - i - (p.Machine.InterruptInstructions - q) - 6;
        p.WriteByte(DgroupLayout.KeyState + 0x19, key);
        return overhead;
    }

    private void Check(List<string> wrong, string label, (long Original, long Core, long Output) r)
    {
        output.WriteLine($"{label}: original {r.Original}, core {r.Core} + output {r.Output} = {r.Core + r.Output}, diff {r.Original - r.Core - r.Output}");
        if (r.Original != r.Core + r.Output) wrong.Add($"{label}: {r.Original}/{r.Core + r.Output}");
    }

    // [DIFFERENTIAL] 1E7E:0004 – instruction count (with 0132, 049C, 06A7, 07AA, 07E8, 0812, 08F1, 09C4, 0DB3 and random)
    [GameDataFact]
    public void Field_costs_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        for (int k = 0; k < RobotFieldStates.Weeks; k++) Check(wrong, $"robot week {k}", Cost(BattleFieldDifferentialTests.At(k)));
        for (int n = 0; n < 24; n++)
        {
            var c = BattleFieldDifferentialTests.At(n % RobotFieldStates.Weeks);
            BattleFieldDifferentialTests.Vary(c, new Random(0x1E7E + n), n);
            Check(wrong, $"case {n}", Cost(c));
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
    }
}
