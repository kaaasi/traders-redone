using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Ai.Combat;
using Traders.Core.Input;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Traders.Core.Trade;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat;

/// <summary>
/// The conditions of the proof that a battle only repeats itself (<see cref="BattleCycle"/>, #559) one by one, on a made-up data segment: robot 0 of
/// four computers goes round and round over a few places. The real battles are in <see cref="App.RepeatingBattleSessionTests"/>.
/// </summary>
public class BattleCycleTests
{
    private const int Round = 3, Many = 3000;

    private static Dgroup Field()
    {
        var d = new Dgroup(new byte[L.Size]);
        for (int p = 0; p < 4; p++)
        {
            d.Set(TradeLayout.PlayerBits + p, (byte)(1 << p));
            d.Set(L.IsComputer + p, (byte)1);
            d.Set(L.RobotPhaseMode + p, (byte)(p == 0 ? 0x10 : 0x0F));
            d.Set(CombatAiLayout.Goal + p, (byte)2);
            d.Set(HitsLayout.MineTarget + 2 * p, (short)-1);
            for (int i = 0; i < 7; i++) d.Set(LineupLayout.MarkerX + 7 * p + i, (byte)0xFF);
        }
        d.Set(L.BattleAlive, (byte)1);
        d.Set(L.BattleCountdown, (short)5000);
        d.Set(L.RobotCellX, (short)12);
        d.Set(L.RobotCellY, (short)12);
        return d;
    }

    /// <summary>The pass before which the battle is found endless, or −1; <paramref name="pass"/> is what a pass does besides the robot's round.</summary>
    private static int Found(Dgroup d, Action<int, OriginalRandom>? pass = null, int round = Round, int passes = Many)
    {
        var cycle = new BattleCycle();
        var random = new OriginalRandom(new RecordedClock([]));
        for (int i = 0; i < passes; i++)
        {
            d.Set(L.RobotX10, (short)(1000 + i % round));
            byte[] before = (byte[])d.Bytes.Clone();
            uint seed = random.Seed;
            bool endless = cycle.Endless(d, random);
            Assert.True(d.Bytes.AsSpan().SequenceEqual(before) && random.Seed == seed, "the question has changed something");
            if (endless) return i;
            short countdown = (short)(d.S16(L.BattleCountdown) - 1);
            d.Set(L.BattleCountdown, countdown == 0 ? BattleLayout.CountdownWrap : countdown);
            pass?.Invoke(i, random);
        }
        return -1;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(150)]
    [InlineData(1000)]
    public void A_round_is_found_after_at_most_three_times_its_length(int round) => Assert.InRange(Found(Field(), round: round, passes: 5000), round, 3 * round);

    /// <summary>Rounds of two robots of different length repeat themselves together.</summary>
    [Fact]
    public void Several_computer_robots_are_found_when_all_of_them_repeat_themselves()
    {
        var d = Field();
        d.Set(L.BattleAlive, (byte)5);
        d.Set(L.RobotPhaseMode + 2, (byte)0x10);
        Assert.InRange(Found(d, (i, _) => d.Set(L.RobotY10 + 4, (short)(i % 7))), 21, 63);
    }

    [Fact]
    public void Only_random_numbers_that_decide_nothing_are_allowed()
    {
        Assert.InRange(Found(Field(), (_, r) => r.NextUndecided(3)), Round, 3 * Round);
        Assert.Equal(-1, Found(Field(), (i, r) => { if (i % Round == 1) r.Next(4); }));
        Assert.Equal(-1, Found(Field(), (i, r) => { r.NextUndecided(3); if (i % Round == 1) r.Decide(); }));
        Assert.InRange(Found(Field(), (i, r) => { if (i < 500) r.Next(4); }), 500, 500 + 3 * Round + 1);
    }

    /// <summary>
    /// The draws of 150F:11E9 for a detour decide if and only if one of the two neighbour directions is open, whatever they are: otherwise every draw gives the
    /// same step (KK-1).
    /// </summary>
    [Fact]
    public void The_draws_for_a_detour_decide_only_with_an_open_neighbour()
    {
        (int X, int Y)[] ways = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];
        var d = Field();
        for (int w = 0; w < 8; w++)
        {
            d.Set(RobotBattlePreparation.DirectionX + w, unchecked((byte)ways[w].X));
            d.Set(RobotBattlePreparation.DirectionY + w, unchecked((byte)ways[w].Y));
        }
        var plans = new Random(559);
        int closed = 0, open = 0;
        for (int plan = 0; plan < 6; plan++)
        {
            for (int i = 0; i < 64; i++) d.Set(BattleFieldLayout.Plan + i, (byte)(plans.Next(4) == 0 ? 1 : 0));
            for (byte x = 0; x < 8; x++)
                for (byte y = 0; y < 8; y++)
                    for (byte s = 0; s < 16; s++)
                    {
                        if (s == 8) continue; // no way: nothing is drawn
                        var steps = new HashSet<byte>();
                        var decided = new HashSet<bool>();
                        for (uint seed = 0; seed < 60; seed++)
                        {
                            var random = new OriginalRandom(new RecordedClock([]), seed * 12_345_678);
                            steps.Add(CombatAi.Step(d, random, x, y, s));
                            decided.Add(random.Decisions > 0);
                        }
                        Assert.True(decided.SetEquals([steps.Count > 1]), $"plan {plan}, ({x}, {y}), {s}: {steps.Count} steps, decided {string.Join("/", decided)}");
                        if (steps.Count > 1) open++;
                        else closed++;
                    }
        }
        Assert.True(open > 200 && closed > 200, $"{open} and {closed}");
    }

    [Fact]
    public void Draws_that_decide_nothing_are_the_same_draws()
    {
        OriginalRandom a = new(new RecordedClock([])), b = new(new RecordedClock([]));
        for (short n = 1; n < 200; n++) Assert.Equal(a.Next(n), b.NextUndecided(n));
        Assert.Equal((a.Seed, a.Calls), (b.Seed, b.Calls));
        Assert.Equal((199L, 0L), (a.Decisions, b.Decisions));
    }

    /// <summary>
    /// A computer waiting outside that fights looks for a target every 50 passes. That clock counts if it would find one in some pass of the round, also where the countdown
    /// starts anew; if it finds none anywhere, it does not.
    /// </summary>
    [Theory]
    [InlineData(5000)]
    [InlineData(40)]
    public void The_clock_of_the_target_choice_counts_if_a_target_would_be_found(short countdown)
    {
        Dgroup Waiting(byte reach)
        {
            var d = Field();
            d.Set(L.BattleCountdown, countdown);
            d.Set(L.RobotFights + 3, (byte)1);
            d.Set(L.Robot376C + 4 * 3, (short)20);
            d.Set(L.Rank + 3, (byte)2);
            d.Set(CombatAiLayout.CommonTarget, (byte)0);
            d.Set(CombatAiLayout.AttackTarget + 3, (byte)0xFF);
            d.Set(CombatAiLayout.Threat + 3, (byte)0xFF);
            d.Set(RobotBattlePreparation.Reach + 4 * 3, reach);
            return d;
        }
        Assert.InRange(Found(Waiting(2)), 150, 450);
        Assert.InRange(Found(Waiting(0)), Round, 3 * Round);
        var d = Waiting(2);
        d.Set(L.IsComputer + 3, (byte)0); // a human chooses no target
        Assert.InRange(Found(d), Round, 3 * Round);
        d = Waiting(2);
        d.Set(L.RobotFights + 3, (byte)0);
        Assert.InRange(Found(d), Round, 3 * Round);
        d = Waiting(0); // the target can be reached in one pass of the round only
        Assert.InRange(Found(d, (i, _) => d.Set(RobotBattlePreparation.Reach + 4 * 3, (byte)(i % Round == 1 ? 2 : 0))), 150, 450);
    }

    [Theory]
    [InlineData(12, 12 + 3, true)]
    [InlineData(12 - 3, 12 - 3, true)]
    [InlineData(12, 12 + 4, false)]
    [InlineData(12 - 4, 12, false)]
    public void The_clock_of_the_mines_counts_with_a_robot_in_their_reach(int x, int y, bool counts)
    {
        var d = Field();
        d.Set(L.Robot2EF8 + 2, (short)5);
        d.Set(LineupLayout.MarkerX + 7 + 6, (byte)x);
        d.Set(LineupLayout.MarkerY + 7 + 6, (byte)y);
        void Clock(int i, OriginalRandom _)
        {
            d.Set(HitsLayout.MineTimer + 2, (short)(i % 7));
            d.Set(HitsLayout.MineSlot + 1, (byte)(i / 7 % 7));
        }
        int found = Found(d, Clock);
        if (counts) Assert.InRange(found, 147, 441);
        else Assert.InRange(found, Round, 3 * Round);
        d.Set(L.Robot2EF8 + 2, (short)0);
        Assert.InRange(Found(d, Clock), Round, 3 * Round); // no mine left
    }

    /// <summary>
    /// Robots on made-up rounds past mines whose clocks are the game's own (0EDE:189C): a battle found endless never sets off a mine in the time in which every mine has met
    /// every place, and where no mine ever goes off it is found in a few rounds, without waiting for all clocks to come together again.
    /// </summary>
    [Fact]
    public void Mines_that_never_meet_a_robot_do_not_delay_the_proof()
    {
        int never = 0, later = 0, waited = 0;
        for (int n = 0; n < 600; n++)
        {
            var r = new Random(n);
            var d = Field();
            int round = r.Next(1, 40), robots = r.Next(1, 3);
            for (int t = 0; t < 5; t++) d.Set(HitsLayout.MineTicks + 2 * t, (short)(25 - 4 * t));
            d.Set(L.BattleAlive, (byte)(robots == 2 ? 5 : 1));
            if (robots == 2) d.Set(L.RobotPhaseMode + 2, (byte)0x10);
            for (int p = 0; p < 4; p++)
            {
                d.Set(L.RobotType + p, (byte)(sbyte)r.Next(-1, 4));
                d.Set(HitsLayout.MineTimer + 2 * p, (short)r.Next(1, 9));
                d.Set(HitsLayout.MineSlot + p, (byte)r.Next(7));
                if (r.Next(2) == 0) continue;
                d.Set(L.Robot2EF8 + 2 * p, (short)9);
                int at = 7 * p + r.Next(7);
                d.Set(LineupLayout.MarkerX + at, (byte)r.Next(6, 20));
                d.Set(LineupLayout.MarkerY + at, (byte)r.Next(6, 20));
            }
            if (n % 2 == 0) round = Math.Max(1, (25 - 4 * (d.S8(L.RobotType) + 1)) * r.Next(1, 3)); // in step with the mines of player 0
            int[] places = [.. Enumerable.Range(0, round * 2).Select(_ => r.Next(8, 18))];
            bool gone = false;
            void Pass(int i, OriginalRandom random)
            {
                for (d.Set(L.ActivePlayer, (sbyte)0); d.S8(L.ActivePlayer) < 4; d.Set(L.ActivePlayer, (sbyte)(d.S8(L.ActivePlayer) + 1)))
                {
                    int p = d.S8(L.ActivePlayer);
                    if (p % 2 == 0 && p < 2 * robots) d.Set(L.RobotCellX + 2 * p, (short)places[(i + 1) % round + p / 2 * round]); // the robots move before the mines look
                    CombatHits.Mines(d, random, new List<HitCommand>());
                }
                gone |= Enumerable.Range(0, 4).Any(p => d.S16(HitsLayout.MineTarget + 2 * p) != -1);
            }
            d.Set(L.RobotCellY + 4, (short)12);
            d.Set(L.RobotCellX, (short)places[0]);
            d.Set(L.RobotCellX + 4, (short)places[round]);
            int found = Found(d, Pass, round, 4 * round);
            bool before = gone;
            var other = new OriginalRandom(new RecordedClock([]));
            for (int i = found < 0 ? 4 * round : found; i < 7 * 25 * 50 && !gone; i++) Pass(i, other);
            if (found >= 0)
            {
                Assert.False(gone, $"{n}: found endless before pass {found}, but a mine goes off");
                never++;
            }
            else if (gone) later += before ? 0 : 1;
            else waited++;
        }
        Assert.True(never > 120 && later > 40 && waited < 25, $"{never} never, {later} later, {waited} not found at once");
    }

    /// <summary>While anything is under way the battle is not found endless, even if all else repeats itself.</summary>
    [Fact]
    public void Nothing_may_be_under_way()
    {
        (string, Action<Dgroup, bool>)[] events =
        [
            ("shot", (d, on) => d.Set(L.ShotState + 2, (short)(on ? 2 : 0))), ("rocket", (d, on) => d.Set(L.RocketsInFlight, (byte)(on ? 1 : 0))),
            ("flag", (d, on) => d.Set(L.BattleFlags, (byte)(on ? 2 : 0))), ("field animation", (d, on) => d.Set(L.FieldAnimFrames, (short)(on ? 1 : 0))),
            ("damage", (d, on) => d.Set(L.Robot37A6, (byte)(on ? 1 : 0))), ("mine", (d, on) => d.Set(HitsLayout.MineTarget + 4, (short)(on ? 0 : -1))),
        ];
        foreach (var (name, set) in events)
        {
            var d = Field();
            set(d, true);
            Assert.True(Found(d) == -1, name);
            d = Field();
            Assert.True(Found(d, (i, _) => set(d, i % Round == 1)) == -1, name + " in every round");
            d = Field();
            Assert.True(Found(d, (i, _) => set(d, i < 100)) is >= 100 and <= 100 + 3 * Round + 1, name + " once");
        }
    }

    /// <summary>Whatever else in the data segment never comes back keeps the battle going; what is left out of the comparison is listed here.</summary>
    [Fact]
    public void Every_other_byte_of_the_data_segment_counts()
    {
        var left = new HashSet<int>();
        void Out(int offset, int length) => left.UnionWith(Enumerable.Range(offset, length));
        Out(L.RandomSeed, 4);
        Out(L.BattleCountdown, 2);
        Out(L.KeyState, 128);
        Out(LineupLayout.Blink, 8);
        Out(0x33E4, 64); // restore records of the objects, 23CD:071C
        Out(HitsLayout.MineTimer, 8);
        Out(HitsLayout.MineSlot, 4);
        for (int at = 0; at < L.Size; at++)
        {
            if (at is >= L.RobotX10 and < L.RobotX10 + 2) continue;
            var d = Field();
            byte was = d.U8(at);
            int found = Found(d, (i, _) => d.Set(at, (byte)(was ^ (i + 1 & 1) << 7)), round: 1, passes: 12);
            bool counted = found is not 1;
            if (left.Contains(at)) Assert.True(!counted, $"DS:{at:X4} counts");
            else Assert.True(counted, $"DS:{at:X4} is left out");
        }
    }

    /// <summary>With a human in the battle it is never ended; one who has left is no obstacle unless he holds "down" to come back.</summary>
    [Fact]
    public void A_human_in_the_battle_is_left_alone()
    {
        var d = Field();
        d.Set(L.IsComputer, (byte)0);
        Assert.Equal(-1, Found(d)); // his is the last robot
        d = Field();
        d.Set(L.IsComputer + 2, (byte)0);
        d.Set(L.BattleAlive, (byte)5);
        Assert.Equal(-1, Found(d)); // he waits at his start
        d = Field();
        d.Set(L.IsComputer + 2, (byte)0);
        Assert.InRange(Found(d, (i, _) => // he has left and plays with the other keys
        {
            d.Set(ControlReader.Bits + 2, (byte)(i * 5 % 32 & ~8));
            d.Set(ControlReader.MoveDelay + 8, 10_000 - i);
            d.Set(ControlReader.FireDelay + 8, i);
            d.Set(ControlReader.FlagUp + 2, (byte)(i & 1));
            d.Set(L.KeyState + 0x48, (byte)(i & 1));
        }), Round, 3 * Round);
        d = Field();
        d.Set(L.IsComputer + 2, (byte)0);
        Assert.Equal(-1, Found(d, (_, _) => d.Set(ControlReader.Bits + 2, (byte)8)));
    }

    /// <summary>Nobody in the battle: the loop ends by itself.</summary>
    [Fact]
    public void Without_a_robot_nothing_is_found()
    {
        var d = Field();
        d.Set(L.BattleAlive, (byte)0);
        d.Set(L.RobotPhaseMode, (byte)0x0F);
        Assert.Equal(-1, Found(d));
    }
}
