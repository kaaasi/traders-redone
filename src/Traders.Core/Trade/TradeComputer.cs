using Traders.Core.Ai;
using Traders.Core.State;

namespace Traders.Core.Trade;

/// <summary>
/// The trading computer of the game: the seven entries of 141D the trade calls (<see cref="ITradeAi"/>) on the port of lane
/// handelski, <see cref="TradeAi"/> (finding docs/routines/141D_0008_handelski.md, "Vertrag"). Only 141D:0397 and 141D:09F3
/// draw random numbers; they get the caller's generator.
/// </summary>
/// <param name="cost">The game's computing time (#429): the computer's own instructions of 141D:0397, 09F3, 0E67, 0CCA and 021A
/// are charged to it; 141D:0008 and 0464 (once per trade or ware) are not counted yet.</param>
public sealed class TradeComputer(Phases.LogicCost? cost = null) : ITradeAi
{
    public static TradeComputer Instance { get; } = new();

    // [APPROX] 141D:0008 and 0464 charge no computing time (#429, once per trade and per ware before the bidding: 15 000–17 300
    // instructions in one wait, the same frames in roboterkauf weeks 0–3); 0397, 09F3, 0E67, 0CCA and 021A are counted
    // 0B9F:000A call 141D:0008
    public void Prepare(Dgroup d, OriginalRandom random) => TradeAi.Budgets(d);

    // 0C29:00D0 call 141D:021A
    public void EnterTrade(Dgroup d, OriginalRandom random) => TradeAi.Demand(d, cost);

    // 0B9F:011B call 141D:0397
    public short ChooseRole(Dgroup d, OriginalRandom random, short stackWord) => TradeAi.ChooseSide(d, random, stackWord, cost);

    // 0C29:0075 call 141D:0464
    public void StartBidding(Dgroup d, OriginalRandom random) => TradeAi.PlanBids(d);

    // 0C29:0284 call 141D:09F3
    public void Bid(Dgroup d, OriginalRandom random) => TradeAi.Act(d, random, cost);

    // 0C29:0445 call 141D:0E67
    public void AfterSale(Dgroup d, OriginalRandom random) => TradeAi.Sold(d, cost);

    // 0C29:04AA call 141D:0CCA(price)
    public void AfterPurchase(Dgroup d, OriginalRandom random, short price) => TradeAi.Bought(d, price, cost);
}
