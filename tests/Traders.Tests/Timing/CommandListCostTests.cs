using Traders.Tests.Vga;
using Traders.Vga.Layers;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the draw command list 0A96 and its helpers (#429, finding docs/routines/0D73_00D3_rechenzeit.md): the
/// random calls of <see cref="CommandListTests"/> (enqueue routines of all types, execution by 0A96:06A8 twice) with the
/// instruction count of every call compared: the original's (interrupts masked, the test's call subtracted) against what the
/// port charges (<see cref="Traders.Vga.ModeXDriver.Instructions"/>).
/// </summary>
public class CommandListCostTests
{
    private const ushort List = 0x0A96;

    // [DIFFERENTIAL] 0A96:06A8 – instruction count (with the handlers of DS:01F4 and the driver routines they call)
    // [DIFFERENTIAL] 0A96:0030 – instruction count of the enqueue routines 0030 … 0686, 001B, 000A
    // [DIFFERENTIAL] 0A96:0C68 – instruction count
    [GameDataTheory]
    [InlineData(1, 400)]
    [InlineData(0, 401)]
    public void List_costs_the_instructions_of_the_original(ushort cardMode, int seed)
    {
        var run = CommandListTests.Start(seed, cardMode, cost: true);
        var h = run.H;
        if (cardMode != 1) h.WriteWordBoth(GraphicsLayers.EgaPalette, h.Next(0, 3));
        for (int round = 0; round < 4; round++)
        {
            ushort adv = h.Next(1, 12), height = h.Next(1, 12);
            run.Both(List, 0x000A, [adv, height], l => l.SetTextShadow(adv, height), "000A");
            int count = h.Rng.Next(8, 30);
            for (int i = 0; i < count; i++)
                CommandListTests.AddRandom(run, i < 20 && round == 0 ? i : h.Rng.Next(20), i);
            CommandListTests.ExecuteTwice(run, $"mode {cardMode} round {round}");
            run.Both(List, 0x001B, [], l => l.ClearList(), "001B");
        }
        Assert.True(run.CostDiffs!.Count == 0, string.Join("\n", run.CostDiffs));
    }

    // [DIFFERENTIAL] 0A69:000B – instruction count of the helpers 000B, 002C, 004D, 0090, 00D3, 011B, 0164
    [GameDataFact]
    public void Helpers_cost_the_instructions_of_the_original()
    {
        var run = CommandListTests.Start(410, cost: true);
        CommandListTests.Helpers(run);
        Assert.True(run.CostDiffs!.Count == 0, string.Join("\n", run.CostDiffs));
    }
}
