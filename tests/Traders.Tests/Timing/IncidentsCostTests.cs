using Traders.Core.Events;
using Traders.Core.State;
using Traders.Tests.Events;
using Traders.Vga.Layers;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the week incidents 17CB:0005 (#429 A063, spur rechenzeit-phasen part 4): for every scenario of
/// <see cref="IncidentsDifferentialTests"/> the original (RefEmu, interrupts masked, <c>IncidentsHarness(cost: true)</c>) executes
/// per frame as many instructions as the port's core charges. Replaced in the original, as in the differential test, are the
/// output, the sound, the delays, fades and page flips (their counts are the output's); 0609:1ED9, 1256, 1879, 21FD:026C and
/// 05DB run. On the port's side the sound bodies are taken off and the number text 2295:0001 (charged by the scene) is added.
/// </summary>
public sealed class IncidentsCostTests
{
    private static readonly Lazy<(IncidentsHarness H, long Overhead)> Shared = new(() =>
    {
        var h = new IncidentsHarness(cost: true);
        return (h, h.CallOverhead());
    });

    public static TheoryData<string> Scenarios => IncidentsDifferentialTests.Scenarios;

    // [DIFFERENTIAL] 17CB:0005 – instruction count per frame
    // [DIFFERENTIAL] 17CB:001E – instruction count per frame (with 0042/0118, LXMUL, LDIV)
    // [DIFFERENTIAL] 17CB:02BD – instruction count per frame (with 047E)
    // [DIFFERENTIAL] 17CB:039D – instruction count per frame
    // [DIFFERENTIAL] 17CB:047E – instruction count
    // [DIFFERENTIAL] 17CB:04D7 – instruction count per frame (with 0609:10D2)
    // [DIFFERENTIAL] 17CB:0736 – instruction count per frame (with 22A3:0750, 0609:10D2)
    // [DIFFERENTIAL] 17CB:0986 – instruction count (with 0609:1ED9, 1256, 21FD:026C, 05DB)
    // [DIFFERENTIAL] 17CB:09E0 – instruction count per frame (with the typewriter 0A69:0288)
    [GameDataTheory]
    [MemberData(nameof(Scenarios))]
    public void Every_frame_costs_the_instructions_of_the_original(string name)
    {
        var s = IncidentsDifferentialTests.Get(name);
        var (h, overhead) = Shared.Value;
        var input = IncidentsDifferentialTests.Input(h, s);
        IncidentsHarness.Outcome o;
        lock (h) o = h.RunOriginal(input, s.Keys.At);
        var port = IncidentsHarness.RunPort(input, s.Keys.At, o.Clock, cost: true);
        Assert.Equal(o.Frames, port.Frames);

        long sound = Traders.Core.Sound.SoundCost.Effect(port.State);
        var portWork = port.Work!.ToArray();
        foreach (var e in port.Incidents.Events)
        {
            if (e.Kind == IncidentEventKind.Sound || (e.Kind == IncidentEventKind.WaitLoop && e.Inner!.Kind == Traders.Core.Week.WeekEventKind.Sound))
                portWork[e.Frame] -= sound;
            if (e.Kind == IncidentEventKind.Number)
                portWork[e.Frame] += GraphicsLayers.FormatNumberCost(unchecked((uint)e.A), (short)e.B);
        }
        var original = o.Work!.ToArray();
        original[^1] -= overhead;
        var wrong = new List<string>();
        for (int f = 0; f < original.Length; f++)
        {
            long orig = original[f]; // a replaced routine returns from its hook without an instruction
            if (orig != portWork[f]) wrong.Add($"frame {f}: original {orig}, port {portWork[f]}");
        }
        Assert.True(wrong.Count == 0, $"{name}: {wrong.Count} frames differ: {string.Join("; ", wrong.Take(10))}");
    }

    /// <summary>17CB:047E for the class limits and around them, both signs.</summary>
    [GameDataFact]
    public void Amount_class_costs_the_instructions_of_the_original()
    {
        var (h, overhead) = Shared.Value;
        var wrong = new List<string>();
        foreach (int a in (int[])[0, 1, 199, 200, 201, 499, 500, 999, 1000, 1999, 2000, 2001, 65_535, 65_536, 70_000, int.MaxValue, -1,
                     -70_000, int.MinValue])
        {
            long original;
            lock (h) original = h.Count(0x17CB, 0x047E, (ushort)a, (ushort)(a >> 16)) - overhead;
            long port = WeekIncidents.AmountClassCost(a);
            if (original != port) wrong.Add($"{a}: original {original}, port {port}");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }
}
