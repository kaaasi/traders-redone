using Traders.Core;
using Traders.Core.Ai.Combat;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Phase;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Robots.Phase;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.App;

/// <summary>
/// #559: a whole game of four computers whose robot battle of week 104 never ended: the last computer robot goes round in circles at an obstacle
/// (150F:0844). <see cref="BattleForecast"/> looks ahead, <see cref="BattleCycle"/> proves that the battle only repeats itself, and it ends as with K. The states before the battles of this game,
/// fought again with other random numbers, give more such battles; the original shows that it repeats itself as well.
/// </summary>
public class RepeatingBattleSessionTests(ITestOutputHelper output)
{
    private const int CircleWeek = 104, Circling = 2;

    /// <summary>Frames of the longest battles in the games of the sample are about 70,000 (PR #558).</summary>
    private const int BattleLimit = 150_000;

    /// <summary>Passes the proof is held against: more than one round of the battle's counter DS:3D1A (10,000).</summary>
    private const int Proof = 12_000;

    /// <summary>Battles of the game fought again with the rules of the game that never ended: week and random state at their start.</summary>
    private static readonly (int Week, uint Seed)[] Circles = [(41, 1923), (86, 270), (88, 1113), (101, 1079), (104, 19)];

    /// <summary>The battle of the circle fought again: other ways into the same circle, some with a random number as the last event.</summary>
    private static readonly (int Week, uint Seed)[] CirclesOfTheGame = [.. new uint[] { 25, 27, 195, 295, 324, 376, 408, 413, 451, 452, 521, 557, 615 }.Select(seed => (CircleWeek, seed))];

    /// <summary>The same for battles with the bare rules in which the last robot stands and holds fire for ever (#557).</summary>
    private static readonly (int Week, uint Seed)[] Stands = [(68, 214), (79, 242), (92, 73), (101, 193)];

    /// <param name="Starts">Data segment before the battle of a week.</param>
    /// <param name="Last">Data segment in the last frame of the battle of <see cref="CircleWeek"/>.</param>
    private sealed record Game(Dictionary<int, byte[]> Starts, byte[] Last, int CircleFrames, int EndWeek);

    private static readonly Lazy<Game> Played = new(Play);

    /// <summary>As <see cref="Proof"/>, for the two robots at the gap: their joint round has 5,777 passes.</summary>
    private const int GapProof = 18_000;

    private const int GapWeek = 96;

    /// <summary>
    /// Battles from the state before the battle of week 96 in another game (KK-1): a robot without bridge parts stands at a gap in the plan for ever. 150F:11E9 draws for a
    /// detour again and again, but both neighbour directions are closed. One and two robots are left.
    /// </summary>
    private static readonly uint[] Gaps = [1087404362, 2654949861];

    private static readonly Lazy<byte[]> BeforeGap = new(PlayToGap);

    private static byte[] PlayToGap()
    {
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter);
        foreach (int columns in new[] { L.FieldColumns, 0x5330 }) s.Core.Set(columns, (short)6);
        foreach (int rows in new[] { L.FieldRows, 0x5332 }) s.Core.Set(rows, (short)3);
        Rules(s.Core, land: 0, iq: 1, pirates: 2);
        s.Start(581783169, false, MenuKeys.Enter);
        s.Core.Set(L.Target, 80_000);
        Rules(s.Core, land: 0, iq: 1, pirates: 2);
        byte[] before = new byte[L.Size];
        for (; ; s.Frame())
        {
            Assert.Null(s.Host.Halt);
            Assert.Null(s.Ending);
            if (s.Host.Machine.WeekMachine is not { Week: GapWeek, NextStep: WeekSteps.RobotCall }) continue;
            if (s.Host.Robots!.Parts is [.., (RobotPhasePart.Lineup, _)]) s.Core.Bytes.AsSpan(0, L.Size).CopyTo(before);
            if (s.Host.Robots!.Parts is [.., (RobotPhasePart.Battle, _)]) return before;
        }
    }

    private static Game Play()
    {
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter);
        foreach (int columns in new[] { L.FieldColumns, 0x5330 }) s.Core.Set(columns, (short)4);
        foreach (int rows in new[] { L.FieldRows, 0x5332 }) s.Core.Set(rows, (short)5);
        Rules(s.Core);
        s.Start(unchecked((uint)(240 * 0x1234567L + 99)), false, MenuKeys.Enter);
        s.Core.Set(L.Target, 80_000);
        Rules(s.Core);
        var starts = new Dictionary<int, byte[]>();
        byte[] before = new byte[L.Size], last = new byte[L.Size];
        int week = 0, frames = 0, circle = 0;
        for (; s.Ending is null; s.Frame())
        {
            Assert.Null(s.Host.Halt);
            if (s.Host.Machine.WeekMachine is not { } w) continue;
            if (w.Week != week) (week, frames) = (w.Week, 0);
            if (w.NextStep != WeekSteps.RobotCall) continue;
            if (s.Host.Robots!.Parts is [.., (RobotPhasePart.Lineup, _)]) s.Core.Bytes.AsSpan(0, L.Size).CopyTo(before);
            if (s.Host.Robots!.Parts is not [.., (RobotPhasePart.Battle, _)]) continue;
            if (frames++ == 0) starts[week] = (byte[])before.Clone();
            Assert.True(frames < BattleLimit, $"the battle of week {week} does not end");
            if (week != CircleWeek) continue;
            s.Core.Bytes.AsSpan(0, L.Size).CopyTo(last);
            circle = frames;
        }
        var ending = s.Ending!;
        for (long until = s.Next + HostSession.EndLimit; ending.Polls == 0; s.Frame())
            Assert.True(s.Next < until, "the end screens do not end");
        return new Game(starts, last, circle, week);
    }

    private static void Rules(Dgroup d, byte land = 1, short iq = 2, short pirates = 3)
    {
        d.Set(L.LandType, land);
        d.Set(L.ComputerIq, iq);
        d.Set(L.OilConsumption, (byte)1);
        d.Set(L.RobotBattle, (byte)1);
        d.Set(L.GemTrading, (byte)0);
        d.Set(L.Catastrophes, (byte)0);
        d.Set(L.PiratePresence, pirates);
    }

    [GameDataFact]
    public void The_battle_of_week_104_ends_and_the_game_goes_on_to_its_end()
    {
        var game = Played.Value;
        var last = new Dgroup(game.Last);
        output.WriteLine($"battle of week {CircleWeek}: {game.CircleFrames} frames; end of the game in week {game.EndWeek}");
        Assert.Equal(1 << Circling, last.U8(L.BattleAlive)); // the robot is still on its way: nothing but the proof has ended the battle
        Assert.InRange(last.S16(L.RobotCellX + 2 * Circling), 16, 17);
        Assert.InRange(last.S16(L.RobotCellY + 2 * Circling), 21, 22);
        Assert.InRange(game.EndWeek, CircleWeek + 3, CircleWeek + 100);
    }

    private static readonly CombatHost Silent = new(null, null);

    private static OriginalRandom RandomOf(uint seed) => new(new RecordedClock([])) { Seed = seed };

    /// <summary>The head of 0EDE:0009 up to its loop.</summary>
    private static void Head(Dgroup d, OriginalRandom random)
    {
        Battle.Objects(d, Silent);
        CombatAi.StartBattle(d, random);
        foreach (var _ in Battle.Start(d, random, Silent)) { }
        d.Set(L.BattleFlags, (byte)0);
        d.Set(L.BattleAlive, (byte)0x0F);
        d.Set(L.BattleCountdown, (short)1);
        d.Set(L.RocketsInFlight, (byte)0);
    }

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

    /// <param name="LastEvent">Pass before which a random number decided or something was under way for the last time.</param>
    private sealed record Fight(Dgroup State, OriginalRandom Random, int Passes, bool Endless, int LastEvent);

    /// <summary>A battle from <paramref name="start"/> until it ends or is found endless; <paramref name="bare"/>: without the repair of #557.</summary>
    private static Fight Play(byte[] start, uint seed, bool bare = false)
    {
        var d = new Dgroup((byte[])start.Clone());
        var random = RandomOf(seed);
        Head(d, random);
        var cycle = new BattleCycle();
        int passes = 0, last = 0;
        long decisions = 0;
        bool endless = false;
        for (; Battle.Running(d) && !(endless = cycle.Endless(d, random)); passes++)
        {
            if (random.Decisions != decisions || !BattleCycle.Possible(d)) (decisions, last) = (random.Decisions, passes);
            Assert.True(passes < 300_000, $"random state {seed}: the battle neither ends nor is found endless");
            if (bare) BarePass(d, random);
            else Battle.Pass(d, random, Silent);
        }
        return new Fight(d, random, passes, endless, last);
    }

    /// <summary>Places, directions, modes, orders and stocks of all robots, and who is in the battle.</summary>
    private static string Robots(Dgroup d)
    {
        (int Offset, int Length)[] fields =
        [
            (L.RobotX10, 16), (L.RobotDirection, 8), (L.RobotPhaseMode, 4), (L.BattleAlive, 1), (L.RobotParts, 24), (L.Robot376C, 16), (L.Robot43C6, 8), (CombatAiLayout.Order37C8, 4),
            (CombatAiLayout.Order3480, 8), (CombatAiLayout.Order48E4, 8), (CombatAiLayout.Threat, 4), (CombatAiLayout.AttackTarget, 4), (CombatAiLayout.Goal, 4),
        ];
        return string.Join(" ", fields.Select(f => Convert.ToHexString(d.Bytes, f.Offset, f.Length)));
    }

    /// <summary>
    /// Goes on without the proof for more than a round of every clock: the robots only do again what they did, whatever the random numbers are. Returns the
    /// passes of a round.
    /// </summary>
    private static int Round(Fight fight, bool bare = false, int passes = Proof)
    {
        var seen = new string[2][];
        for (int other = 0; other < 2; other++)
        {
            var d = new Dgroup((byte[])fight.State.Bytes.Clone());
            var random = RandomOf(fight.Random.Seed + (uint)other * 99);
            seen[other] = new string[passes];
            for (int i = 0; i < passes; i++)
            {
                seen[other][i] = Robots(d);
                if (bare) BarePass(d, random);
                else Battle.Pass(d, random, Silent);
            }
            Assert.True(Battle.Running(d));
        }
        Assert.Equal(seen[0], seen[1]);
        return Period(seen[0]);
    }

    /// <summary>The shortest round the whole course <paramref name="seen"/> consists of, at most a third of it.</summary>
    private static int Period(string[] seen)
    {
        for (int round = 1; round <= seen.Length / 3; round++)
            if (seen.AsSpan(round).SequenceEqual(seen.AsSpan(0, seen.Length - round))) return round;
        Assert.Fail("the robots do not repeat themselves");
        return 0;
    }

    /// <summary>Single battles that went on for ever with the repair of #557, all by circling robots: one or several.</summary>
    [GameDataFact]
    public void Single_battles_that_repeat_themselves_end()
    {
        foreach (var (week, seed) in Circles)
        {
            var start = Played.Value.Starts[week];
            var fight = Play(start, seed);
            Assert.True(fight.Endless, $"week {week}, {seed}: ends by itself after {fight.Passes} passes");
            int round = Round(fight);
            output.WriteLine($"week {week}, {seed}: BattleAlive {fight.State.U8(L.BattleAlive)}, found after {fight.Passes} passes, a round {round}");

            // the battle as the game runs it ends there and keeps what the robots have
            var d = new Dgroup((byte[])start.Clone());
            int retraces = 0;
            foreach (var _ in Battle.Run(d, RandomOf(seed), Silent)) Assert.True(++retraces < BattleLimit, $"week {week}, {seed}: does not end");
            Assert.Equal(fight.State.U8(L.BattleAlive), d.U8(L.BattleAlive));
        }
    }

    /// <summary>
    /// Draws without effect do not hide the endless stand at a gap (KK-1): it is found although 150F:11E9 goes on drawing, nothing else happens whatever is drawn, and the battle
    /// as the game runs it ends.
    /// </summary>
    [GameDataFact]
    public void A_robot_that_stands_at_a_gap_for_ever_ends_the_battle()
    {
        foreach (uint seed in Gaps)
        {
            var d = new Dgroup((byte[])BeforeGap.Value.Clone());
            int retraces = 0;
            foreach (var _ in Battle.Run(d, RandomOf(seed), Silent)) Assert.True(++retraces < BattleLimit, $"{seed}: does not end");
            var fight = Play(BeforeGap.Value, seed);
            Assert.True(fight.Endless, $"{seed}: ends by itself after {fight.Passes} passes");
            Assert.Equal(seed == Gaps[0] ? 0x02 : 0x0A, fight.State.U8(L.BattleAlive));
            Assert.Equal(fight.State.U8(L.BattleAlive), d.U8(L.BattleAlive));
            var (ended, passes, waited, _, _) = Ahead(BeforeGap.Value, seed);
            Assert.True(ended && passes <= fight.Passes);
            output.WriteLine($"{seed}: found after {fight.Passes} passes, ahead {passes} ({waited} after the last event), a round {Round(fight, passes: GapProof)}");
        }
    }

    /// <summary>Ended by the proof, the battle leaves what Esc (which K stands for, #517) leaves a few frames earlier: everybody keeps his loot.</summary>
    [GameDataFact]
    public void The_loot_is_kept_as_with_the_key()
    {
        var (week, seed) = Circles[2]; // more than 20 frames after the last event
        var start = Played.Value.Starts[week];
        var fight = Play(start, seed);
        int robot = System.Numerics.BitOperations.Log2(fight.State.U8(L.BattleAlive)), loot = fight.State.RobotLoot(robot), cash = fight.State.S32(L.Cash + 4 * robot);
        Assert.True(loot > 0, "the circling robot has taken nothing");
        Dgroup byProof = new((byte[])start.Clone()), byKey = new((byte[])start.Clone());
        int all = Frames(byProof, seed, int.MaxValue), early = Frames(byKey, seed, all - 20);
        Assert.True(early < all);
        Assert.Equal(cash + loot, byProof.S32(L.Cash + 4 * robot));
        foreach (var (offset, length) in new[] { (L.Cash, 16), (L.Stock, 32), (L.RobotParts, 24), (L.Robot376C, 16), (L.Robot2EF8, 8), (BattleFieldLayout.Grid, 26 * 26) })
            Assert.True(byKey.Bytes.AsSpan(offset, length).SequenceEqual(byProof.Bytes.AsSpan(offset, length)), $"DS:{offset:X4}");
    }

    /// <summary>Runs a battle as the game does and holds Esc from frame <paramref name="key"/> on; returns its frames.</summary>
    private static int Frames(Dgroup d, uint seed, int key)
    {
        int frames = 0;
        foreach (var _ in Battle.Run(d, RandomOf(seed), Silent))
            if (++frames == key) d.Set(L.BattleEscKey, (byte)1);
        return frames;
    }

    /// <summary>
    /// The original from the state in which the battle is found endless, with two robots and with the circle of week 104: 1,500 passes, every one equal to the port's with the bare rules (data segment and random
    /// state), and its robots come back to the same places, directions, orders and stocks again and again.
    /// </summary>
    // [DIFFERENTIAL] 150F:0844 – the endless circle of #559
    // [DIFFERENTIAL] 150F:0AB4 – the same obstacle again (#559)
    [GameDataTheory]
    [InlineData(0)]
    [InlineData(4)]
    public void The_original_repeats_itself_as_well(int battle)
    {
        var (week, seed) = Circles[battle];
        RepeatsInTheOriginal(Play(Played.Value.Starts[week], seed), 1500);
    }

    /// <summary>The same for the stand at a gap: the original draws for a detour, too, and nothing comes of it.</summary>
    // [DIFFERENTIAL] 150F:11E9 – draws without effect at a gap (KK-1)
    [GameDataTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_original_stands_at_the_gap_as_well(int battle) => RepeatsInTheOriginal(Play(BeforeGap.Value, Gaps[battle]), GapProof);

    private void RepeatsInTheOriginal(Fight fight, int passes)
    {
        var (d, random) = (fight.State, fight.Random);
        var o = OriginalProgram.LoadOnly(TestGameData.DosDir);
        d.Set(L.RandomSeed, random.Seed);
        for (int i = 0; i < L.Size; i++) o.WriteByte((ushort)i, d.Bytes[i]);
        ushort pixel = o.Segment(0x23CD);
        o.Machine.Mem.Write8(pixel, 0x06DE, 0xCB); // the sparks 0EDE:1FC3 ask for a pixel of the picture, which is not there: retf
        var seen = new List<string>();
        for (int pass = 1; pass <= passes; pass++)
        {
            short counter = (short)(20_000 - pass);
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
            string now = Robots(new Dgroup(original));
            foreach (var (offset, length, _) in RobotPhaseFrameHarness.Owned) Array.Copy(d.Bytes, offset, original, offset, length);
            int same = original.AsSpan().CommonPrefixLength(d.Bytes);
            Assert.True(same == L.Size, $"pass {pass}: DS:{same:X4}");
            seen.Add(now);
        }
        int round = Period([.. seen]);
        output.WriteLine($"the original needs {round} passes for a round");
        Assert.True(round > 1);
    }

    /// <summary>
    /// The battle as the game runs it, pass by pass, with the look ahead: whether it is ended by it, after how many passes and how many after the last event, and that the look
    /// changes nothing.
    /// </summary>
    private static (bool Ended, int Passes, int Waited, Dgroup State, OriginalRandom Random) Ahead(byte[] start, uint seed)
    {
        var d = new Dgroup((byte[])start.Clone());
        var random = RandomOf(seed);
        Head(d, random);
        var forecast = new BattleForecast();
        byte[] before = new byte[L.Size];
        long decisions = 0;
        int last = 0;
        for (int passes = 0; ; passes++)
        {
            Assert.True(passes < 300_000, $"random state {seed}: the battle neither ends nor is ended");
            if (random.Decisions != decisions || !BattleCycle.Possible(d)) (decisions, last) = (random.Decisions, passes);
            if (!Battle.Running(d)) return (false, passes, passes - last, d, random);
            d.Bytes.CopyTo(before, 0);
            var (drawn, calls) = (random.Seed, random.Calls);
            bool endless = forecast.Endless(d, random);
            Assert.True(d.Bytes.AsSpan().SequenceEqual(before) && (random.Seed, random.Calls) == (drawn, calls), "the look ahead has changed something");
            if (endless) return (true, passes, passes - last, d, random);
            Battle.Pass(d, random, Silent);
        }
    }

    /// <summary>
    /// The look ahead ends a battle if and only if its own course, followed to the end, is found endless; not before the robots that get home are there, and soon after the last
    /// event instead of after several rounds of all robots together.
    /// </summary>
    [GameDataFact]
    public void The_look_ahead_ends_the_endless_battles_early_and_no_other()
    {
        int ended = 0, longest = 0;
        var battles = Played.Value.Starts.Where(w => w.Key % 4 == 1).SelectMany(w => Enumerable.Range(1, 8).Select(seed => (Week: w.Key, Seed: (uint)seed)));
        foreach (var (week, seed) in battles.Concat(Circles).Concat(CirclesOfTheGame))
        {
            var course = Play(Played.Value.Starts[week], seed);
            var ahead = Ahead(Played.Value.Starts[week], seed);
            Assert.True(course.Endless == ahead.Ended, $"week {week}, {seed}: endless {course.Endless}, ended {ahead.Ended}");
            if (!course.Endless)
            {
                Assert.Equal(course.Passes, ahead.Passes);
                Assert.True(course.State.Bytes.AsSpan().SequenceEqual(ahead.State.Bytes), $"week {week}, {seed}: the course differs");
                continue;
            }
            ended++;
            longest = Math.Max(longest, ahead.Waited);
            output.WriteLine($"week {week}, {seed}: endless, ended after {ahead.Passes} passes (without the look ahead {course.Passes}), {ahead.Waited} after the last event");
            Assert.Equal(course.State.U8(L.BattleAlive), ahead.State.U8(L.BattleAlive));
            Assert.InRange(ahead.Passes, course.LastEvent, course.Passes);
        }
        Assert.True(ended >= Circles.Length && longest < 1000, $"{ended}, {longest}");
    }

    /// <summary>
    /// The battles of the game fought again with other random numbers, every second one without the repair of #557: each one ends by itself or is found endless, and one found endless
    /// does nothing new in the next 12,000 passes.
    /// </summary>
    [GameDataFact]
    public void Only_battles_without_an_end_are_found()
    {
        int ended = 0, endless = 0, longest = 0;
        foreach (var (week, start) in Played.Value.Starts.Where(w => w.Key % 3 == 2))
            for (uint seed = 1; seed <= 20; seed++)
            {
                bool bare = seed % 2 == 0;
                var fight = Play(start, seed, bare);
                longest = Math.Max(longest, fight.Passes);
                if (!fight.Endless) ended++;
                else
                {
                    endless++;
                    output.WriteLine($"week {week}, {seed}, bare {bare}: {fight.Passes} passes, a round {Round(fight, bare)}");
                }
            }
        output.WriteLine($"{ended} battles end by themselves, {endless} never; each was decided within {longest} passes");
        Assert.True(ended > 500 && endless > 0, $"{ended} and {endless}");
    }

    /// <summary>The endless stand of #557 is found without its repair, too.</summary>
    [GameDataFact]
    public void The_endless_stand_is_found_without_its_repair()
    {
        foreach (var (week, seed) in Stands)
        {
            var start = Played.Value.Starts[week];
            var fight = Play(start, seed, bare: true);
            Assert.True(fight.Endless);
            Assert.NotNull(LostThreat.StandsForEver(fight.State));
            output.WriteLine($"week {week}, {seed}: found after {fight.Passes} passes, a round {Round(fight, bare: true)}; with the repair: endless {Play(start, seed).Endless}");
        }
    }

    /// <summary>The same robots, but the last one is a human's: whether he stands still or not, the battle is his to end.</summary>
    [GameDataFact]
    public void A_human_as_the_last_player_is_never_interrupted()
    {
        var (week, seed) = Circles[0];
        foreach (bool keys in new[] { false, true })
        {
            var fight = Play(Played.Value.Starts[week], seed);
            var d = fight.State;
            int human = System.Numerics.BitOperations.Log2(d.U8(L.BattleAlive));
            d.Set(L.BattleAlive, (byte)(1 << human));
            for (int p = 0; p < L.PlayerCount; p++)
                if (p != human && d.U8(L.RobotPhaseMode + p) == 0x10) d.Set(L.RobotPhaseMode + p, (byte)0x0F);
            d.Set(L.IsComputer + human, (byte)0);
            d.Set(L.ControlDevice + human, (byte)4);
            var forecast = new BattleForecast();
            for (int i = 0; i < Proof; i++)
            {
                Assert.False(forecast.Endless(d, fight.Random), $"pass {i}");
                if (keys) d.Set(L.KeyState + 0x4B, (byte)1); // turns on the spot for ever
                Battle.Pass(d, fight.Random, Silent);
            }
            Assert.True(Battle.Running(d));
        }
    }

    /// <summary>
    /// The search for a target 150F:18F1 draws where it starts: whether it finds one never depends on that, so a draw without a target has decided nothing
    /// (<see cref="OriginalRandom.Decisions"/>); with a target it may have.
    /// </summary>
    [GameDataFact]
    public void The_start_of_the_search_decides_only_with_a_target()
    {
        int with = 0, without = 0;
        foreach (var start in Played.Value.Starts.Values)
            for (byte p = 0; p < L.PlayerCount; p++)
            {
                bool? any = null;
                for (uint seed = 0; seed < 12; seed++)
                {
                    var d = new Dgroup((byte[])start.Clone());
                    d.Set(L.ActivePlayer, p);
                    d.Set(CombatAiLayout.CommonTarget, (byte)0xFF);
                    var random = RandomOf(seed * 12_345_678);
                    CombatAi.ChooseAttackTarget(d, random);
                    if (random.Calls == 0) continue;
                    bool found = d.U8(CombatAiLayout.AttackTarget + p) != 0xFF;
                    Assert.Equal(any ??= found, found);
                    Assert.Equal(found, random.Decisions > 0);
                    if (found) with++;
                    else without++;
                }
            }
        Assert.True(with > 100 && without > 100, $"{with} and {without}");
    }

    /// <summary>
    /// A human who has left the battle comes back after the look ahead has proved it endless, but before it is ended: it goes on as long as he is in it, and is ended when he has left again.
    /// Keys he holds, also P for the pause, do not reach the copy.
    /// </summary>
    [GameDataFact]
    public void A_human_who_comes_back_keeps_the_battle_going()
    {
        const int Human = 0, Robot = 3, Key = L.KeyState;
        var (week, seed) = Circles[2];
        var start = Played.Value.Starts[week];
        int end = Ahead(start, seed).Passes;
        var d = new Dgroup((byte[])start.Clone());
        var random = RandomOf(seed);
        Head(d, random);
        var forecast = new BattleForecast();
        for (int i = 0; i < end - 20; i++)
        {
            Assert.False(forecast.Endless(d, random));
            Battle.Pass(d, random, Silent);
        }
        Assert.Equal(0x0F, d.U8(L.RobotPhaseMode + Human)); // his robot is back, and he has left
        Assert.Equal(0, d.U8(L.BattleAlive) & 1 << Human);
        d.Set(L.IsComputer + Human, (byte)0);
        d.Set(L.ControlDevice + Human, (byte)4);
        d.Set(ControlReader.MoveDelay + 4 * Human, 0);

        bool Pass(byte key)
        {
            d.Set(Key + 0x50, (byte)(key == 0x50 ? 1 : 0));
            d.Set(Key + 0x48, (byte)(key == 0x48 ? 1 : 0));
            d.Set(Key + 0x19, (byte)1); // P
            bool ends = forecast.Endless(d, random);
            d.Set(Key + 0x19, (byte)0);
            Battle.Pass(d, random, Silent);
            return ends;
        }

        Assert.False(Pass(0x50)); // down
        Assert.NotEqual(0, d.U8(L.BattleAlive) & 1 << Human);
        for (int i = 0; i < 2000; i++) Assert.False(Pass(0), $"pass {i}");
        byte[] inBattle = (byte[])d.Bytes.Clone();
        uint drawn = random.Seed;
        Assert.False(Pass(0x48)); // up
        Assert.Equal(0, d.U8(L.BattleAlive) & 1 << Human);
        int more = 0;
        while (!Pass(0)) Assert.True(++more < 2000, "not ended after he has left");

        // had he freed the robot from its circle meanwhile, the old proof would be void: it gets home, and the battle ends by itself
        inBattle.CopyTo(d.Bytes, 0);
        random = RandomOf(drawn);
        foreach (int order in new[] { CombatAiLayout.Order48E4, CombatAiLayout.Order3480, CombatAiLayout.Order37C8, CombatAiLayout.AttackTarget, CombatAiLayout.Threat })
            d.Set(order + Robot, (byte)0xFF);
        d.Set(CombatAiLayout.Goal + Robot, (byte)2);
        Assert.False(Pass(0x48));
        for (more = 0; Battle.Running(d); more++)
        {
            Assert.True(more < 20_000, "does not end");
            Assert.False(Pass(0), $"ended {more} passes after he has left");
        }
    }
}
