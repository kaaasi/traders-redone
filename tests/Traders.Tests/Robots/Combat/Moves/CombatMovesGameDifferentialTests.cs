using Traders.Core.Robots.Combat.Moves;
using Traders.RefEmu;
using Traders.Tests.Robots.Combat.Helpers;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Moves;

/// <summary>
/// Multi-round probe of the moves (AGENTS.md §5, plan R11: oracle states at the entry of the lane's routines from real games):
/// the default game (four computers) with ROBOT BATTLE as in <see cref="RobotFieldStates"/>, played with its battles
/// (<see cref="Capture"/>), runs in every robot week from 1E7E:0004 through the lineup into the battle 0EDE:0009; at the entries of 0EDE:016D and 0EDE:0224 the data segment is captured (every
/// <see cref="Every"/>-th entry – coprime to the four players per pass –, at most <see cref="PerBattle"/> per battle; then Esc
/// is held (DS:3D48 = 1, the key table byte the battle loop tests) so the battle ends as when a player presses Esc, and released
/// at 0535:06CE). Each state runs in the original and the port as in <see cref="CombatMovesDifferentialTests"/> – once as captured
/// (computer) and once with <c>IsComputer[p]</c> = 0 (the human branches of 0224 and 1851). States stay in memory (AGENTS.md 2.1).
/// </summary>
public class CombatMovesGameDifferentialTests(ITestOutputHelper output)
{
    private const int Every = 37, PerBattle = 200;

    /// <summary>Battles with moves in the field wanted; robot weeks played at most.</summary>
    private const int Battles = 4, RobotWeeks = 12;

    /// <summary>Emulated seconds from 1E7E:0004 to the battle's end at most, and to the next robot week.</summary>
    private const double BattleSeconds = 900, WeekSeconds = 1800;

    private sealed record State(int Week, ushort Entry, byte[] Ds);

    private static readonly Lazy<(IReadOnlyList<State> States, string Report)> Captured = new(Capture);

    /// <summary>
    /// The game of <see cref="RobotFieldStates"/> (default game, ROBOT BATTLE switched on at the start of week 0) played with its
    /// battles through up to <see cref="RobotWeeks"/> robot weeks until <see cref="Battles"/> battles had moves in the field.
    /// </summary>
    private static (IReadOnlyList<State>, string) Capture()
    {
        var list = new List<State>();
        var report = new List<string>();
        int battles = 0;
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        Assert.True(p.RunToWeekStart(0, 600), "week 0 not reached");
        p.WriteByte(0x411A, 1); // ROBOT BATTLE on, as RobotFieldStates
        for (int w = 0; w < RobotWeeks && battles < Battles; w++)
        {
            if (!p.RunToRoutine(0x1E7E, 0x0004, WeekSeconds))
            {
                report.Add($"no further robot week after week {p.Week}");
                break;
            }
            battles += Battle(p, list, report) ? 1 : 0;
        }
        report.Add($"{battles} battles with moves in the field");
        return (list, string.Join("\n", report));
    }

    /// <summary>Code hooks on the move entries of one machine (added once; the RefEmu has no removal), counters per battle.</summary>
    private sealed class Recorder
    {
        public int Seen, Kept, Field, Week;
        public List<State>? List;

        public Recorder(OriginalProgram p)
        {
            foreach (ushort entry in (ushort[])[0x016D, 0x0224])
                p.Machine.AddCodeHook(p.Segment(0x0EDE), entry, _ =>
                {
                    if (List is null) return;
                    if (entry == 0x016D) Field++;
                    if (Seen++ % Every != 0 || Kept >= PerBattle) return;
                    Kept++;
                    List.Add(new State(Week, entry, p.DataSegment().AsSpan(0, L.Size).ToArray()));
                    if (Kept == PerBattle) p.WriteByte(L.BattleEscKey, 1); // Esc held: the battle ends at the next pass (0009:004A)
                });
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OriginalProgram, Recorder> Recorders = [];

    /// <summary>From 1E7E:0004 to the battle's end 0535:06CE, capturing move entries; true if a robot moved in the field.</summary>
    private static bool Battle(OriginalProgram p, List<State> list, List<string> report)
    {
        var r = Recorders.GetValue(p, q => new Recorder(q));
        (r.Seen, r.Kept, r.Field, r.Week, r.List) = (0, 0, 0, p.Week, list);
        byte cycle = p.ReadByte(0x08EC);
        bool ended = p.RunToRoutine(0x0535, 0x06CE, BattleSeconds);
        p.WriteByte(L.BattleEscKey, 0); // Esc released
        r.List = null;
        report.Add($"week {r.Week} (cycle {cycle}): {r.Seen} move entries ({r.Field} in the field), {r.Kept} kept, battle end {(ended ? "reached" : "not reached")}");
        return r.Field > 0;
    }

    // [DIFFERENTIAL] 0EDE:016D
    // [DIFFERENTIAL] 0EDE:0224
    [GameDataFact]
    public void Moves_of_real_battles_match_the_original()
    {
        var (states, report) = Captured.Value;
        output.WriteLine(report);
        Assert.True(states.Where(s => s.Entry == 0x016D).Select(s => s.Week).Distinct().Count() >= Battles,
            $"fewer than {Battles} battles with moves in the field:\n{report}");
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
