using Traders.Core.Events;
using Traders.Core.Menus;
using Traders.Core.State;
using Traders.Tests.Menus;
using Traders.Tests.Presentation;
using Scenario = Traders.Tests.Events.IncidentsDifferentialTests.Scenario;

namespace Traders.Tests.Events;

/// <summary>
/// The money incident with amounts of five digits (#546): the original writes four into the text (10,500 appeared as 1050). The
/// text must show the whole amount in a line of the same length, leave every other line alone and nothing for a later week or
/// game. Compared with the original whose call of 2295:0001 gets five digits (<see cref="CorrectedOriginal.CorrectFields"/>).
/// </summary>
public sealed class LongAmountTests
{
    private static readonly bool[] Computers = [true, true, true, true];

    /// <summary>A gain is 3/4 of the gap to the next richer player; 37,499: gap 49,999, the widest below the highest target.</summary>
    private static Scenario Gain(int amount, uint seed)
    {
        int gap = (amount * 4 + 2) / 3;
        return new([0, gap, 3 * gap, 9 * gap], [1, 1, 1, 1], Computers, seed, new KeyScript());
    }

    /// <summary>The richest player loses 3/4 of his lead, at most half his cash.</summary>
    private static Scenario Loss(int amount, uint seed) => new([0, 0, 0, 2 * amount], [1, 1, 1, 1], Computers, seed, new KeyScript());

    private static (Scenario Scenario, Dgroup Input, IncidentsHarness.PortOutcome Port) Find(Func<uint, Scenario> make, int amount)
    {
        var h = IncidentsDifferentialTests.Harness();
        for (uint seed = 1; seed < 3000; seed++)
        {
            var s = make(seed);
            var input = IncidentsDifferentialTests.Input(h, s);
            try
            {
                var port = IncidentsHarness.RunPort(input, s.Keys.At, []);
                if (port.Calls.Any(c => c.Seg == 0x2295 && c.A == amount)) return (s, input, port);
            }
            catch (InvalidOperationException) { } // random(0) would need a clock value
        }
        throw new InvalidOperationException($"no seed gives the amount {amount}");
    }

    /// <summary>The typed lines of the incident, from the characters drawn.</summary>
    private static string Typed(IncidentsHarness.PortOutcome o) =>
        string.Concat(o.Calls.Where(c => c is { Seg: 0x0A96, Off: 0x0525 }).Select(c => (char)c.A));

    private static byte[] WithLine(int text, string line)
    {
        var memory = IncidentsHarness.MarkedTextMemory();
        for (int i = 0; i < line.Length; i++) memory[(text << 8) + i] = (byte)line[i];
        return memory;
    }

    // [DIFFERENTIAL] 17CB:02BD, 17CB:039D
    [GameDataTheory]
    [InlineData(true, 9_999, "$ 9999")]
    [InlineData(true, 10_000, "$10000")]
    [InlineData(true, 10_500, "$10500")]
    [InlineData(true, 37_499, "$37499")]
    [InlineData(false, 9_999, "$ 9999")]
    [InlineData(false, 10_000, "$10000")]
    [InlineData(false, 24_999, "$24999")]
    public void The_text_shows_the_whole_amount(bool gain, int amount, string shown)
    {
        var (s, input, port) = Find(seed => gain ? Gain(amount, seed) : Loss(amount, seed), amount);
        var original = IncidentsDifferentialTests.RunOriginal(s);
        Assert.Equal(amount >= 10_000, IncidentsDifferentialTests.Harness().Corrections.Count > 0);

        Assert.Contains(shown, Typed(port));
        var number = Assert.Single(port.Calls, c => c.Seg == 0x2295);
        Assert.Equal(WithLine(number.C, shown), port.Texts); // no other byte of any line
        IncidentsHarness.AssertSameDs(original.DataSegment, port.State, shown);
        Assert.Equal(original.Calls, port.Calls);
        Assert.Equal(original.Frames, port.Frames);
        Assert.Equal(original.Texts, port.Texts);
        // booked as shown
        int player = port.State.S8(DgroupLayout.ActivePlayer);
        Assert.Equal(1, Enumerable.Range(0, 4).Count(p =>
            port.State.S32(DgroupLayout.Cash + 4 * p) - input.S32(DgroupLayout.Cash + 4 * p) == (gain ? amount : -amount)));
    }

    /// <summary>The same text memory in a later week or the next game of the session: nothing of the long amount is left.</summary>
    [GameDataFact]
    public void A_long_amount_leaves_nothing_for_the_next_one()
    {
        var (_, _, first) = Find(seed => Gain(10_500, seed), 10_500);
        var (s, input, fresh) = Find(seed => Gain(2_500, seed), 2_500);
        var later = IncidentsHarness.RunPort(input, s.Keys.At, [], textMemory: [.. first.Texts]);
        Assert.Contains("$ 2500", Typed(later));
        Assert.Equal(fresh.Texts, later.Texts);
        Assert.Equal(fresh.Calls, later.Calls);
    }

    /// <summary>The pictures, in the real text buffer, where the next line follows at once.</summary>
    // [DIFFERENTIAL] 17CB:0005
    [GameDataTheory]
    [InlineData(true, 10_500)]
    [InlineData(false, 24_999)]
    public void Long_amount_is_drawn_like_the_corrected_original(bool gain, int amount)
    {
        var (s, _, _) = Find(seed => gain ? Gain(amount, seed) : Loss(amount, seed), amount);
        var events = EventsSceneHarness.AssertSame(new(2, new KeyScript(), d => IncidentsDifferentialTests.Apply(d, s)), $"{amount}");
        Assert.Contains(events, e => e.Kind == IncidentEventKind.Number && e.A == amount && e.B == 5);
    }
}
