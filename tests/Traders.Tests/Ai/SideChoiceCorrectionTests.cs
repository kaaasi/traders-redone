using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Input;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;
using T = Traders.Core.Ai.TradeAiLayout;

namespace Traders.Tests.Ai;

/// <summary>
/// The fault of the original's role choice 141D:0397 and its correction in the port (#537, user 31.12.2026): in the branch
/// "countdown &gt; 4, both random(3) not 0" the unchanged original stores the word it finds under its unset local as the
/// computer's action, the port does nothing (−1). The other trade tests run against the original corrected in that one place
/// (<see cref="CorrectedOriginal"/>).
/// </summary>
public class SideChoiceCorrectionTests
{
    /// <summary>A computer choosing its side on a step of the countdown above 4, with the given random state.</summary>
    private static Dgroup Input(Dgroup d, uint seed, int player)
    {
        d.Set(L.ActivePlayer, (sbyte)player);
        d.Set(L.IsComputer + player, (byte)1);
        d.Set(T.Countdown, (short)12);
        d.Set(T.CountdownA, (short)1);
        d.Set(T.CountdownB, (short)1);
        d.Set(ControlReader.Action + player, (byte)0x55);
        d.Set(L.RandomSeed, seed);
        return d;
    }

    /// <summary>A random state from which both draws of random(3) are not 0.</summary>
    private static uint SeedWithoutZero(uint from)
    {
        for (uint seed = from; ; seed += 7919)
        {
            var r = new OriginalRandom(new RecordedClock([]), seed);
            if (r.Next(3) != 0 && r.Next(3) != 0) return seed;
        }
    }

    // [DIFFERENTIAL] 141D:0397 (unchanged original: the fault; corrected original: the port's result)
    [GameDataTheory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(1)]
    [InlineData(-1)]
    [InlineData(0x0103)]
    public void The_original_turns_a_leftover_stack_word_into_the_action_and_the_port_does_nothing(int word)
    {
        short stale = unchecked((short)word);
        var unchanged = new TradeAiHarness(corrected: false);
        var corrected = new TradeAiHarness();
        for (int player = 0; player < 4; player++)
        {
            var input = Input(unchanged.Initial(), SeedWithoutZero((uint)(1000 + 1_000_003 * player)), player);
            string label = $"stack word {stale:X4}, player {player}";

            var original = unchanged.RunOriginal(TradeAiEntry.ChooseSide, input, 0, stale);
            var port = TradeAiHarness.Run(TradeAiEntry.ChooseSide, input, 0, out long draws);

            // the fault: the low byte of the leftover word is the action of the original, 2 = seller, 3 = buyer
            Assert.True(original.U8(ControlReader.Action + player) == (byte)stale, $"{label}: original {original.U8(ControlReader.Action + player):X2}");
            // the correction: nothing; two draws as in the original, and no other byte differs
            Assert.Equal(-1, port.S8(ControlReader.Action + player));
            Assert.Equal(2, draws);
            original.Set(ControlReader.Action + player, (sbyte)-1);
            Assert.Equal(original.Bytes, port.Bytes);

            // the comparison program of the other tests: the original with only this correction
            corrected.AssertSame(TradeAiEntry.ChooseSide, input, label, stale: stale);
        }
    }
}
