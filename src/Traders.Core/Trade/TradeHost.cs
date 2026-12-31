using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.State;

namespace Traders.Core.Trade;

/// <summary>
/// The trade's host in the game: the control reader 0E9E:037A and the pause key 21FD:0245 (<see cref="Planting.Pause"/>);
/// drawing and sound go to <paramref name="output"/>.
/// </summary>
/// <param name="output">Receiver of the trade's drawing and sound requests (the scene).</param>
/// <param name="cost">The game's computing time of the trade (#429), or null.</param>
public sealed class TradeHost(Action<TradeEvent> output, LogicCost? cost = null) : ITradeHost
{
    public LogicCost? Cost => cost;

    public void Emit(TradeEvent e) => output(e);

    // 0E9E:037A – ControlReader.ReadActions
    public void ReadControls(Dgroup d) => ControlReader.ReadActions(d, cost);

    // 21FD:0245 – Planting.Pause; without a pause its instructions (Planting.PauseCheckCost)
    public IEnumerable<FieldWait> PauseCheck(Dgroup d)
    {
        cost?.Charge(Planting.PauseCheckCost);
        return Planting.Pause(d);
    }
}
