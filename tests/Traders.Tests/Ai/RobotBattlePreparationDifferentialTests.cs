using Traders.Core.Ai;
using Traders.Core.Robots.Field;
using Traders.Core.State;
using Traders.Tests.Robots.Field;
using Traders.Tests.Rules;
using F = Traders.Core.Robots.Field.BattleFieldLayout;
using P = Traders.Core.Ai.RobotBattlePreparation;

namespace Traders.Tests.Ai;

/// <summary>
/// Differential tests of the battle preparation 150F:012E and its callees (finding
/// docs/routines/150F_012E_kampfvorbereitung.md): the same data segment goes into the original and the port; the whole data
/// segment must be equal afterwards, the original must draw no random number and log no host service
/// (<see cref="RulesHarness"/>). States come from the running game (<see cref="RobotFieldStates"/>, entry of 012E in four
/// robot weeks, as captured and with players made human) and from prepared inputs (plans, robot and start cells, edges).
/// Expected values come only from the original.
/// </summary>
public class RobotBattlePreparationDifferentialTests
{
    private static readonly RulesHarness Harness = new();

    private static void Prepare(Dgroup d) => P.Prepare(d);

    // [DIFFERENTIAL] 150F:012E
    // [DIFFERENTIAL] 150F:02C2
    // [DIFFERENTIAL] 150F:0331
    // [DIFFERENTIAL] 150F:0406
    // [DIFFERENTIAL] 150F:0438
    // [DIFFERENTIAL] 150F:04D1
    // [DIFFERENTIAL] 150F:05BB
    // [DIFFERENTIAL] 150F:065A
    [GameDataFact]
    public void Preparation_of_four_robot_weeks_matches_the_original_in_the_running_game()
    {
        var states = RobotFieldStates.All;
        Assert.Equal(RobotFieldStates.Weeks, states.Count);
        var reached = new HashSet<byte>();
        foreach (var s in states)
        {
            // In the game itself: the port on the entry state gives the original's state at the entry of 12C8:000B.
            var d = RobotFieldStates.Dgroup(s.FieldExit);
            P.Prepare(d);
            for (int i = 0; i < 0x10000; i++)
            {
                if (d.Bytes[i] != s.PreparationExit[i] && !BattleFieldDifferentialTests.Skipped(i) && !RobotFieldStates.InStack(i, s.Sp))
                    Assert.Fail($"week {s.Week}: DS:{i:X4} original {s.PreparationExit[i]:X2}, port {d.Bytes[i]:X2}");
            }
            for (int i = 0; i < 16; i++) reached.Add(d.U8(P.Reach + i));

            // The same state called directly, as captured and with players 0 and 2 human (012E reads no player type).
            foreach (bool humans in new[] { false, true })
            {
                var input = new Dgroup(s.FieldExit[..DgroupLayout.Size]);
                if (humans)
                {
                    input.Set(DgroupLayout.IsComputer + 0, (byte)0);
                    input.Set(DgroupLayout.IsComputer + 2, (byte)0);
                }
                Harness.AssertSame(input, 0x150F, 0x012E, Prepare, $"week {s.Week} humans {humans}");
            }
        }
        Assert.Contains((byte)0, reached);
    }

    // [DIFFERENTIAL] 150F:012E
    [GameDataFact]
    public void Preparation_matches_the_original_for_prepared_plans_and_cells()
    {
        var reached = new HashSet<string>();
        for (int n = 0; n < 300; n++)
        {
            var r = new Random(0x012E + n);
            var d = Harness.Initial();
            d.Set(DgroupLayout.ActivePlayer, (byte)r.Next(256));
            int solid = n % 5 == 0 ? 100 : r.Next(40, 100);
            for (int i = 0; i < F.PlanSize * F.PlanSize; i++)
                d.Set(F.Plan + i, (byte)(r.Next(100) < solid ? (r.Next(10) == 0 ? r.Next(2, 256) : 1) : 0));
            for (int p = 0; p < 4; p++)
            {
                d.Set(F.RobotX + p, Cell(r));
                d.Set(F.RobotY + p, Cell(r));
                d.Set(F.StartX + p, Cell(r));
                d.Set(F.StartY + p, Cell(r));
            }
            // garbage in the work areas: 012E must set what it reads
            for (int i = 0; i < 16; i++) d.Set(P.Reach + i, (byte)r.Next(256));
            for (int i = 0; i < 60; i++)
            {
                d.Set(P.QueueX + i, (byte)r.Next(256));
                d.Set(P.QueueY + i, (byte)r.Next(256));
            }
            d.Set(P.NextLast, (byte)r.Next(256));
            d.Set(P.Last, (byte)r.Next(256));
            d.Set(P.Flags, (byte)r.Next(256));
            var ported = Harness.AssertSame(d, 0x150F, 0x012E, Prepare, $"case {n}");
            reached.Add(string.Concat(Enumerable.Range(0, 16).Select(i => ported.U8(P.Reach + i).ToString())));
        }
        Assert.True(reached.Count > 20, $"only {reached.Count} reach matrices");
    }

    /// <summary>A field coordinate of a robot or start cell: mostly 1…24 as in the game, sometimes the edges 0, 25, 26, 255.</summary>
    private static byte Cell(Random r) => r.Next(8) == 0 ? new byte[] { 0, 25, 26, 255 }[r.Next(4)] : (byte)r.Next(1, 25);

    // [DIFFERENTIAL] 150F:0406
    [GameDataFact]
    public void Steps_match_the_original_for_all_players_and_cells()
    {
        var program = Traders.RefEmu.OriginalProgram.LoadOnly(TestGameData.DosDir);
        byte[] initial = program.DataSegment();
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(0x0406 + n);
            program.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(program.Dgroup, 0), initial);
            for (int i = 0; i < 128; i++) program.WriteByte((ushort)(P.PathMap + i), (byte)r.Next(256));
            var d = new Dgroup(program.DataSegment());
            byte x = (byte)(r.Next(6) == 0 ? r.Next(256) : r.Next(8)), y = (byte)(r.Next(6) == 0 ? r.Next(256) : r.Next(8));
            byte player = (byte)r.Next(4);
            // the high bytes of the argument words are ignored (0406 reads bytes)
            var (ax, _) = program.Call(0x150F, 0x0406, (ushort)(x | r.Next(256) << 8), (ushort)(y | r.Next(256) << 8),
                (ushort)(player | r.Next(256) << 8));
            Assert.True((byte)ax == P.Steps(d, x, y, player), $"case {n}: 0406({x},{y},{player}) original {(byte)ax}");
            byte[] after = program.DataSegment();
            Assert.DoesNotContain(Enumerable.Range(0, 0x10000), i => after[i] != d.Bytes[i] && !BattleFieldDifferentialTests.Skipped(i));
        }
    }
}
