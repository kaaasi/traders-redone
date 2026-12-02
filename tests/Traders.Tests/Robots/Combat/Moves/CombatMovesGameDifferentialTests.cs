using Traders.Core.Robots.Combat.Moves;
using Traders.RefEmu;
using Traders.Tests.Robots.Combat.Helpers;
using Traders.Tests.Robots.Field;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Moves;

/// <summary>
/// Multi-round probe of the moves (AGENTS.md §5, plan R11: oracle states at the entry of the lane's routines from real games):
/// the four robot weeks of <see cref="RobotFieldStates"/> (default game, four computers) run on from 1E7E:0004 through the
/// lineup into the battle 0EDE:0009; at the entries of 0EDE:016D and 0EDE:0224 the data segment is captured (every
/// <see cref="Every"/>-th entry, at most <see cref="PerBattle"/> per battle, until the battle's end 0535:06CE or the time
/// limit). Each state runs in the original and the port as in <see cref="CombatMovesDifferentialTests"/> – once as captured
/// (computer) and once with <c>IsComputer[p]</c> = 0 (the human branches of 0224 and 1851). States stay in memory (AGENTS.md 2.1).
/// </summary>
public class CombatMovesGameDifferentialTests(ITestOutputHelper output)
{
    private const int Every = 3, PerBattle = 240;

    /// <summary>Emulated seconds from 1E7E:0004 to the battle's end at most.</summary>
    private const double BattleSeconds = 900;

    private sealed record State(int Week, ushort Entry, byte[] Ds);

    private static readonly Lazy<(IReadOnlyList<State> States, string Report)> Captured = new(Capture);

    private static (IReadOnlyList<State>, string) Capture()
    {
        var list = new List<State>();
        var report = new List<string>();
        for (int k = 0; k < RobotFieldStates.Weeks; k++)
        {
            var p = RobotFieldStates.Resume(k);
            int seen = 0, kept = 0;
            byte cycle = p.ReadByte(0x08EC);
            void Hook(ushort entry)
            {
                if (seen++ % Every != 0 || kept >= PerBattle) return;
                kept++;
                list.Add(new State(k, entry, p.DataSegment().AsSpan(0, L.Size).ToArray()));
            }
            p.Machine.AddCodeHook(p.Segment(0x0EDE), 0x016D, _ => Hook(0x016D));
            p.Machine.AddCodeHook(p.Segment(0x0EDE), 0x0224, _ => Hook(0x0224));
            bool ended = p.RunToRoutine(0x0535, 0x06CE, BattleSeconds);
            report.Add($"robot week {k} (week {p.Week}, cycle {cycle}): {seen} move entries, {kept} kept, battle end {(ended ? "reached" : "not reached")}");
        }
        return (list, string.Join("\n", report));
    }

    // [DIFFERENTIAL] 0EDE:016D
    // [DIFFERENTIAL] 0EDE:0224
    [GameDataFact]
    public void Moves_of_real_battles_match_the_original()
    {
        var (states, report) = Captured.Value;
        output.WriteLine(report);
        Assert.True(states.Select(s => s.Week).Distinct().Count() >= 4, $"fewer than four battles with moves:\n{report}");
        var h = new CombatHelpersHarness();
        int field = 0, waiting = 0, draws = 0, commands = 0, n = 0;
        foreach (var s in states)
            foreach (bool human in (bool[])[false, true])
            {
                h.Begin(new Random(n), (p, _) =>
                {
                    p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), s.Ds);
                    if (human) p.WriteByte((ushort)(L.IsComputer + (sbyte)p.ReadByte(L.ActivePlayer)), 0);
                });
                h.Original.WriteDword(OriginalProgram.RandomStateOffset, BitConverter.ToUInt32(s.Ds, L.RandomSeed));
                h.Original.DataSegment().CopyTo(h.Port, 0);
                h.Random.Seed = h.D.U32(L.RandomSeed);
                string label = $"week {s.Week} {s.Entry:X4} state {n / 2}{(human ? " human" : "")} player {h.D.S8(L.ActivePlayer)}";
                if (s.Entry == 0x016D)
                {
                    CombatMoves.FieldMove(h.D, h.Random, h.Commands);
                    field++;
                }
                else
                {
                    CombatMoves.WaitMove(h.D, h.Commands);
                    waiting++;
                }
                h.Original.CallWithBudget(CombatMovesDifferentialTests.Budget, CombatMovesDifferentialTests.Seg, s.Entry);
                draws += h.AssertSame(label);
                commands += h.Commands.Count;
                n++;
            }
        output.WriteLine($"{field} field moves, {waiting} waiting moves, {draws} random draws, {commands} commands");
        Assert.True(field > 0 && waiting > 0, $"016D {field}, 0224 {waiting}:\n{report}");
    }
}
