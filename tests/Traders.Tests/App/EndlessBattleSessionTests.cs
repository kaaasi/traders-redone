using Traders.Core;
using Traders.Core.Ai.Combat;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Phase;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Robots.Phase;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.App;

/// <summary>
/// #557: a whole game of four computers up to 40,000 whose robot battle of week 30 never ended. Only the robot of the second player is left; it
/// answers the third one's, which has gone home, by holding fire for a rocket that finds no target (<see cref="LostThreat"/>). The state
/// comes from the start value and the course of the game alone; from it the original, the port with the original's rules and the game go on.
/// </summary>
public class EndlessBattleSessionTests(ITestOutputHelper output)
{
    private const int StandWeek = 30, Last = 1, Gone = 2;

    /// <summary>Frames of the longest battles in the games of the sample are about 70,000 (PR #558).</summary>
    private const int BattleLimit = 150_000;

    /// <summary>Passes the proof is held against: more than one round of the battle's counter DS:3D1A (10,000), on which every clock depends.</summary>
    private const int Proof = 12_000;

    private sealed record Game(byte[] Stand, int EndWeek, int StandFrames);

    private static readonly Lazy<Game> Played = new(Play);

    private static Game Play()
    {
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter);
        s.Start(unchecked((uint)(1268L * 0x1234567)), false, MenuKeys.Enter);
        s.Core.Set(L.Target, 40_000);
        s.Core.Set(L.ComputerIq, (short)1);
        s.Core.Set(FieldCursor.TimeLimit, (byte)1);
        byte[]? stand = null;
        int week = 0, frames = 0, rest = 0;
        for (; s.Ending is null; s.Frame())
        {
            Assert.Null(s.Host.Halt);
            if (s.Host.Machine.WeekMachine is not { } w) continue;
            bool battle = w.NextStep == WeekSteps.RobotCall && s.Host.Robots!.Parts is [.., (RobotPhasePart.Battle, _)];
            if (!battle || w.Week != week) frames = 0;
            week = w.Week;
            if (!battle) continue;
            Assert.True(++frames < BattleLimit, $"the battle of week {week} does not end");
            if (stand is null && LostThreat.StandsForEver(s.Core) is not null) stand = (byte[])s.Core.Bytes.Clone();
            if (stand is not null && week == StandWeek) rest++;
        }
        var ending = s.Ending!;
        for (long until = s.Next + HostSession.EndLimit; ending.Polls == 0; s.Frame())
            Assert.True(s.Next < until, "the end screens do not end");
        Assert.NotNull(stand);
        Assert.Equal(StandWeek, new Dgroup(stand).S16(L.Week));
        return new Game(stand, week, rest);
    }

    [GameDataFact]
    public void The_battle_of_week_30_ends_and_the_game_goes_on_to_its_end()
    {
        var game = Played.Value;
        output.WriteLine($"from the stand to the end of the battle {game.StandFrames} frames; end of the game in week {game.EndWeek}");
        Assert.InRange(game.EndWeek, StandWeek + 3, StandWeek + 100);
    }

    private static readonly CombatHost Silent = new(null, null);

    /// <summary>A pass of the battle loop with the routines of the original alone, without <see cref="LostThreat"/>.</summary>
    private static void BarePass(Dgroup d, OriginalRandom random)
    {
        short counter = (short)(d.S16(L.BattleCountdown) - 1);
        d.Set(L.BattleCountdown, counter == 0 ? BattleLayout.CountdownWrap : counter);
        foreach (var _ in Battle.Flags(d, Silent)) { }
        Turn(d, random);
        Battle.MoveSound(d, Silent);
        Battle.FieldAnimation(d, Silent);
    }

    /// <summary>The part of a pass in which the robots are moved: 150F:06E4, 0E9E:000E, 0EDE:00F1.</summary>
    private static void Turn(Dgroup d, OriginalRandom random)
    {
        CombatAi.ChooseMoves(d, random);
        ControlReader.ReadAll(d);
        d.Set(L.BattleMoved, (byte)0);
        Battle.MovesAndHits(d, random, Silent);
    }

    private static OriginalRandom RandomOf(Dgroup d) => new(new RecordedClock([])) { Seed = d.U32(L.RandomSeed) };

    /// <summary>Place, direction, mode, orders, rockets, parts: everything about the last robot and who is in the battle.</summary>
    private static string Robot(Dgroup d, int c) => string.Join(" ",
        d.S16(L.RobotX10 + 2 * c), d.S16(L.RobotY10 + 2 * c), d.S16(L.RobotDirection + 2 * c), d.U8(L.RobotPhaseMode + c), d.U8(CombatAiLayout.Threat + c),
        d.U8(CombatAiLayout.AttackTarget + c), d.U8(CombatAiLayout.Order48E4 + c), d.U8(CombatAiLayout.Goal + c), d.U32(L.Robot376C + 4 * c),
        Convert.ToHexString(d.Bytes, L.RobotParts + 6 * c, 6), d.U8(L.BattleAlive), d.U8(L.RocketsInFlight));

    /// <summary>
    /// The original from the same state: 3000 passes of its moves, every one equal to the port's with the bare rules (data segment and
    /// random state), and the robot stands, turns to nothing, fires nothing and keeps its orders.
    /// </summary>
    // [DIFFERENTIAL] 150F:0C7E – the endless stand of #557
    // [DIFFERENTIAL] 0EDE:0A37 – the rocket without a target (#557)
    [GameDataFact]
    public void The_original_stands_for_ever()
    {
        var o = OriginalProgram.LoadOnly(TestGameData.DosDir);
        var d = Stand();
        var random = RandomOf(d);
        for (int i = 0; i < L.Size; i++) o.WriteByte((ushort)i, d.Bytes[i]);
        Assert.Equal(Last, LostThreat.StandsForEver(d));
        Assert.Equal(Gone, d.U8(CombatAiLayout.Threat + Last));
        string robot = Robot(d, Last);
        int inVain = 0;
        o.Machine.AddCodeHook(o.Segment(0x0EDE), 0x0A37, _ => inVain++);
        for (int pass = 0; pass < 3000; pass++)
        {
            short counter = (short)(5000 - pass);
            o.WriteWord(L.BattleCountdown, (ushort)counter);
            d.Set(L.BattleCountdown, counter);
            o.Call(0x0A96, 0x001B); // the command list starts empty
            o.Call(0x150F, 0x06E4);
            o.Call(0x0E9E, 0x000E);
            o.WriteByte(L.BattleMoved, 0);
            o.Call(0x0EDE, 0x00F1);
            Turn(d, random);
            d.Set(L.RandomSeed, random.Seed);
            byte[] original = o.DataSegment()[..L.Size];
            foreach (var (offset, length, _) in RobotPhaseFrameHarness.Owned) Array.Copy(d.Bytes, offset, original, offset, length);
            int same = original.AsSpan().CommonPrefixLength(d.Bytes);
            Assert.True(same == L.Size, $"pass {pass}: DS:{same:X4}");
            Assert.Equal(robot, Robot(new Dgroup(original), Last));
        }
        output.WriteLine($"{inVain} rockets without a target");
        Assert.True(inVain > 100);
    }

    private static Dgroup Stand() => new((byte[])Played.Value.Stand.Clone());

    /// <summary>
    /// The proof against what the bare rules really do: states around the stand (strengths, rockets, mines, damage, orders, the others' robots)
    /// and real courses from them. A battle that ends with the bare rules is never touched; a robot found standing for ever does nothing in the next
    /// 12,000 passes with the bare rules; and the game's battle always ends.
    /// </summary>
    [GameDataFact]
    public void Only_an_endless_stand_is_ended()
    {
        int ended = 0, stands = 0, longest = 0, repaired = 0;
        for (int n = 0; n < 600; n++)
        {
            var r = new Random(n);
            var d = Stand();
            d.Set(L.RandomSeed, (uint)r.Next());
            for (int change = r.Next(4); change >= 0; change--) Change(d, r);
            var bare = new Dgroup((byte[])d.Bytes.Clone());
            var random = RandomOf(bare);
            int passes = 0;
            int? c = null;
            for (; Battle.Running(bare) && passes < 60_000 && (c = LostThreat.StandsForEver(bare)) is null; passes++) BarePass(bare, random);
            longest = Math.Max(longest, passes);
            if (c is { } robot)
            {
                stands++;
                string before = Robot(bare, robot);
                for (int i = 0; i < Proof; i++)
                {
                    BarePass(bare, random);
                    if (i % 97 == 0 || i == Proof - 1) Assert.Equal(before, Robot(bare, robot));
                }
            }
            else
            {
                Assert.False(Battle.Running(bare), $"state {n}: endless, but not found");
                ended++;
            }

            random = RandomOf(d);
            int game = 0;
            for (; Battle.Running(d) && game < 200_000; game++) Battle.Pass(d, random, Silent);
            Assert.False(Battle.Running(d), $"state {n}: the game's battle does not end");
            if (c is null)
            {
                Assert.Equal(passes, game);
                Assert.True(bare.Bytes.AsSpan().SequenceEqual(d.Bytes), $"state {n}: the course differs");
            }
            else repaired = Math.Max(repaired, game);
        }
        output.WriteLine($"{ended} battles end with the bare rules, {stands} stand for ever, each within {longest} passes; repaired they last at most {repaired} passes");
        Assert.True(ended > 150 && stands > 150, $"{ended} and {stands}");
    }

    private static void Change(Dgroup d, Random r)
    {
        int p = r.Next(4);
        switch (r.Next(12))
        {
            case 0: d.Set(RobotSharedLayout.BattleLevel + p, (sbyte)r.Next(0, 8)); break;
            case 1: d.Set(L.Robot376E + 4 * p, (short)r.Next(0, 4)); break;
            case 2: d.Set(L.Robot376C + 4 * p, (short)r.Next(1, 60)); break;
            case 3: // mines around the robot, on free cells only as the players place them
                d.Set(L.Robot2EF8 + 2 * p, (short)r.Next(0, 30));
                int i = 7 * p + r.Next(7), x = d.S16(L.RobotCellX + 2 * Last) + r.Next(-5, 3), y = d.S16(L.RobotCellY + 2 * Last) + r.Next(-5, 3);
                if (d.U8(BattleFieldLayout.Grid + BattleFieldLayout.Stride * x + y) / 8 != 0) break;
                d.Set(LineupLayout.MarkerX + i, (byte)x);
                d.Set(LineupLayout.MarkerY + i, (byte)y);
                break;
            case 4: d.Set(HitsLayout.MineTarget + 2 * p, (short)r.Next(-1, 2)); break;
            case 5: d.Set(L.Robot37A6 + Last, (byte)r.Next(0, 30)); d.Set(L.HitFlash + Last, (byte)4); break;
            case 6: // a robot without shots has gone home and fights no more (0EDE:0C0D, 1851)
                if (p == Last) break;
                d.Set(L.Robot376C + 4 * p, (short)0);
                d.Set(L.RobotFights + p, (byte)0);
                break;
            case 7: if (p != Last) d.Set(CombatAiLayout.Goal + p, (byte)r.Next(3)); break;
            case 8: d.Set(CombatAiLayout.Threat + Last, (byte)new[] { 0, 2, 3, 0xFF }[p]); break;
            case 9: for (int k = 0; k < 6; k++) d.Set(L.RobotParts + 6 * p + k, (byte)r.Next(k == 0 ? 10 : 0, 60)); break; // some part is left
            case 10: d.Set(L.Cash + 4 * p, r.Next(20_000)); break;
            default: d.Set(CombatAiLayout.Order3480 + Last, (byte)20); d.Set(CombatAiLayout.Order3484 + Last, (byte)20); d.Set(L.Robot45C0 + Last, (byte)0); break;
        }
    }

    /// <summary>A human's robot is never moved on, whatever it does; a human who has left the battle does not keep the last computer standing.</summary>
    [GameDataFact]
    public void A_human_last_robot_is_left_alone()
    {
        var d = Stand();
        foreach (int p in new[] { 0, Gone, 3 }) d.Set(L.RobotFights + p, (byte)0); // or they would come back to attack the human (WEH-1)
        Assert.Equal(Last, LostThreat.StandsForEver(d));
        d.Set(L.IsComputer + Last, (byte)0);
        Assert.Null(LostThreat.StandsForEver(d));
        d = Stand();
        d.Set(L.IsComputer + Gone, (byte)0);
        d.Set(L.RobotFights + Gone, (byte)1);
        foreach (int p in new[] { 0, 3 }) d.Set(L.RobotFights + p, (byte)0); // or they would come back to attack the human
        Assert.Equal(Last, LostThreat.StandsForEver(d));
        d.Set(L.BattleAlive, (byte)(d.U8(L.BattleAlive) | 1 << Gone)); // the human waits at his start: he still is in the battle
        Assert.Null(LostThreat.StandsForEver(d));
    }

    /// <summary>While a flag, a rocket or a field animation is still under way something can change: the stand is not proved (WEH-1).</summary>
    [GameDataFact]
    public void A_running_event_is_waited_for()
    {
        (string Name, Action<Dgroup> Set)[] events =
        [
            ("flag", d => d.Set(L.BattleFlags, (byte)1)),
            ("rocket", d => d.Set(L.RocketsInFlight, (byte)1)),
            ("field animation", d => d.Set(L.FieldAnimFrames, (short)1)),
        ];
        foreach (var (name, set) in events)
        {
            var d = Stand();
            Assert.Equal(Last, LostThreat.StandsForEver(d));
            set(d);
            Assert.True(LostThreat.StandsForEver(d) is null, name);
        }
    }

    /// <summary>Without the repair of #557 the general proof (#559) would find this stand as well and end the battle.</summary>
    [GameDataFact]
    public void The_proof_of_a_repeating_battle_finds_the_stand_without_the_repair()
    {
        var d = Stand();
        var random = RandomOf(d);
        var cycle = new BattleCycle();
        int passes = 0;
        for (; !cycle.Endless(d, random); passes++)
        {
            Assert.True(passes < 2000, "not found");
            BarePass(d, random);
        }
        output.WriteLine($"found after {passes} passes");
        Assert.NotNull(LostThreat.StandsForEver(d));
    }
}
