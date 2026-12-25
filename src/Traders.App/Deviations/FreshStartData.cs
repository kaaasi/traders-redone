using Traders.Core.Ai;
using Traders.Core.Ai.Combat;
using Traders.Core.Ending;
using Traders.Core.Events;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Purchase;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Combat.Moves;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.Core.Stations;
using Traders.Core.Trade;
using Traders.Core.Week;

namespace Traders.App.Deviations;

/// <summary>
/// The bytes of the data segment that a game leaves behind and the next one reads before it writes them (#505): counters, timers and
/// "last drawn" marks the original expects as T.EXE brings them, because its program ends with the game. <see cref="MenuAfterGameOver"/>
/// sets them back to the values of T.EXE, so that a new game, a loaded one and "continue" find them as after the start of the
/// program. Settings, the fields of the save file, the random state, the sound and input flags and the table of the loaded pictures
/// are not among them. How the list was found and what stays: docs/routines/20B3_008E_ende.md, section "Weitere Partien".
/// </summary>
// Part of the deliberate deviation marked in MenuAfterGameOver (R9 F3 = B): the original has no game after the end of a game.
public static class FreshStartData
{
    /// <summary>Offset, length in bytes and meaning; no offset twice, ascending.</summary>
    public static IReadOnlyList<(int Offset, int Length, string Meaning)> Ranges { get; } =
    [
        (LineupLayout.AnimationFrame, 4, "lineup: picture and timer of the pointer"),
        (FieldCursor.Blink, 4, "field: blink countdown of the cursors"),
        (PurchaseLayout.ShownTime, 4, "purchase: time last shown, blink timer"),
        (TradeLayout.MovedBefore, 1, "trade: someone moved in the frame before"),
        (TradeLayout.ShownStock, 8, "trade: stock last drawn"),
        (CombatMovesLayout.TurnLeftTimer, 16, "battle: frames to the next turn"),
        (CombatMovesLayout.MoveTimer, 8, "battle: frames to the next step"),
        (HitsLayout.LastCellX, 16, "battle: cell last tested by a shot; step, timer and picture of the rocket"),
        (HitsLayout.MineTimer, 12, "battle: timer and slot of the mines"),
        (BattleLayout.FlashCounter, 1, "battle: flash"),
        (BattleLayout.MovedBefore, 1, "battle: someone moved in the pass before"),
        (CombatAiLayout.Alerted, 4, "battle: computer alerted by a threat"),
        (PurchaseLayout.Preset, 4, "purchase: preset lotto numbers"),
        (DgroupLayout.RobotDrawPlayer, 2, "robot shop: player whose panel is drawn next"),
        (DgroupLayout.RobotWalkSound, 1, "robot shop: walking sound"),
        (DgroupLayout.FieldAnimFrames, 2, "battle: frames of the field animation"),
        (DgroupLayout.FieldAnimDelay, 2, "battle: delay of the field animation"),
        (EndScreens.Walk, 11, "ranking: walk, blinking, bows and drink"),
        (IncidentText.NumberFill, 1, "incidents: fill character of the numbers"),
        (PurchaseLayout.ComputerDelay, 2, "purchase: frames to the next decision of the computers"),
        (TradeLayout.SellerCursor, 4, "trade: seller and buyer the search starts from"),
        (TradeLayout.DealParties, 1, "trade: parties of the last deal"),
        (DgroupLayout.Robot2C26, 8, "battle: word per player set by the shots"),
        (WeekPlanningLayout.PlanFields + 6, 2, "week planning: rocket fields; read in front of the shares of player 1 with main kind -1 (11A3:0599)"),
        (TradeAiLayout.BidLevel, 64, "trade: bids of the computers"),
        (CombatAiLayout.ThreatMove, 8, "battle: answer of the computers to a threat"),
        (RobotPurchaseLayout.PlanPrice + 14, 2, "robot purchase: last price; read by the week planning with main kind -1 (11A3:0B3B)"),
        (ControlReader.FireDelay, 16, "controls: fire delay, up to 100000 frames while fire is held"),
        (DgroupLayout.HitFlash, 4, "battle: flash of a hit robot"),
        (ControlReader.MoveDelay, 16, "controls: move delay; the harvest leaves the computers 2000 frames"),
        (ControlReader.Bits, 4, "controls: bits of the players, of the computers too"),
        (DgroupLayout.BattleFlags, 1, "battle: flags of the loop"),
        (DgroupLayout.LaserCooldown, 8, "battle: cooldown of the laser"),
        (DgroupLayout.RobotDirection, 8, "battle: direction of the robots"),
        (DgroupLayout.RobotStep, 4, "robot shop: step of the pointer; read by the planting of the computers beyond their table"),
        (RobotLineupLayout.Blocks, 64, "lineup: block map; read by the planting of the computers beyond their table"),
        (StationsLayout.LightFrame, 1, "stations: picture of the lights"),
        (DgroupLayout.RobotAnimation, 10, "robot shop: animations"),
        (WaitLoopLayout.IndicatorCountdown, 1, "wait loop: indicator"),
    ];

    /// <summary>Copies the bytes from <paramref name="initial"/> (the initialised data of T.EXE) to <paramref name="state"/>.</summary>
    public static void Restore(Dgroup state, Dgroup initial)
    {
        foreach (var (offset, length, _) in Ranges) initial.Bytes.AsSpan(offset, length).CopyTo(state.Bytes.AsSpan(offset));
    }
}
