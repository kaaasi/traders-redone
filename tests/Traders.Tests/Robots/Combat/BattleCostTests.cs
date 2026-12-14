using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Field;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Ai.Combat;
using Traders.Tests.Timing;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat;

/// <summary>
/// Computing time of the battle's head (#429 A063, PR #432): 0EDE:20AC, 150F:004C, 0EDE:0388 with 051C and its routines, and
/// 0EDE:1CBB charge the instructions the original executes (RefEmu, interrupts masked, the test's call subtracted as in
/// <see cref="LogicCostTests.Count"/>). The output routines the output layers count – the list routines of 0A96 and the page
/// flip 21FD:051F – are stubbed with a far return and subtracted per call. The start 0388 is compared piece by piece between
/// its page flips (the waits of the game), the target choice 150F:18A0 of the computers included (A084 removed in PR #439).
/// </summary>
public class BattleCostTests(ITestOutputHelper output)
{
    private static readonly (ushort Segment, ushort Offset)[] OutputRoutines =
        [(0x0A96, 0x001B), (0x0A96, 0x06A8), (0x0A96, 0x04D7), (0x0A96, 0x02D6), (0x0A96, 0x0311), (0x21FD, 0x051F)];

    private sealed class Stubs
    {
        public long Calls;
    }

    private static Stubs Stub(OriginalProgram p)
    {
        var s = new Stubs();
        foreach (var (seg, off) in OutputRoutines)
        {
            p.Machine.AddCodeHook(p.Segment(seg), off, _ => s.Calls++);
            p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
        }
        return s;
    }

    private static void RandomBytes(OriginalProgram o, Random r, int at, int count, Func<Random, int> value)
    {
        for (int i = 0; i < count; i++) o.WriteByte((ushort)(at + i), (byte)value(r));
    }

    // [DIFFERENTIAL] 0EDE:20AC – instruction count (with 21AF:022B and 21AF:00CA)
    [GameDataFact]
    public void Objects_cost_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        h.Original.Machine.Out8(0x21, 0xFF);
        for (int n = 0; n < 6; n++)
        {
            var r = new Random(0x20AC + n);
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.ActivePlayer, (byte)rr.Next(-3, 8));
                RandomBytes(o, rr, L.IsComputer, 4, x => x.Next(2));
            });
            long original = LogicCostTests.Count(h.Original, 0x0EDE, 0x20AC, []);
            Assert.Equal(Battle.ObjectsCost, original);
        }
    }

    // [DIFFERENTIAL] 0EDE:1CBB – instruction count (with 21FD:026C and 0535:0B8D)
    [GameDataFact]
    public void Palette_costs_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        h.Original.Machine.Out8(0x21, 0xFF);
        for (int weather = 0; weather <= 6; weather++)
        {
            var r = new Random(0x1CBB + weather);
            int w = weather;
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.Weather, (byte)w);
                for (int i = 0; i < 0x300; i++) o.WriteByte((ushort)(Traders.Core.Robots.Lineup.LineupLayout.Palette + i), (byte)rr.Next(0x40));
            });
            long original = LogicCostTests.Count(h.Original, 0x0EDE, 0x1CBB, []);
            var cost = new LogicCost();
            h.Output.Cost = cost;
            Battle.Palette(h.D, h.Output);
            h.Output.Cost = null;
            Assert.True(original == cost.Instructions, $"weather {weather}: original {original}, port {cost.Instructions}");
        }
    }

    /// <summary>
    /// 0EDE:0388 with 051C (1D67/22CF, 0489, 1DB2 with 0535:095C, 1DCF and 1C68:0E87, 1DFF, 150F:1B56, 21FD:060D) and 150F:000B:
    /// the work between the page flips equal, the target choice 18A0 of the computers included. Seats human or computer at random, part
    /// bytes, ammunition, ranks and hit flashes at random in half the cases.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0388 – instruction count between the page flips (with 051C and its routines, 150F:000B)
    [GameDataFact]
    public void Start_costs_the_instructions_of_the_original_between_the_flips()
    {
        var h = new BattleHarness();
        var p = h.Original;
        var m = p.Machine;
        m.Out8(0x21, 0xFF);
        var stubs = Stub(p);
        long Own(Traders.RefEmu.Machine.PcMachine mm) => mm.Cpu.InstructionCount - mm.InterruptInstructions;
        var flips = new List<(long Instr, long Stubs)>();
        long entry = 0, targetStart = 0, targets = 0, targetCalls = 0;
        bool inTarget = false;
        m.AddCodeHook(p.Segment(0x0EDE), 0x0388, mm => entry = Own(mm));
        m.AddCodeHook(p.Segment(0x21FD), 0x051F, mm => flips.Add((Own(mm), stubs.Calls)));
        m.AddCodeHook(p.Segment(0x150F), 0x18A0, mm => { inTarget = true; targetStart = Own(mm); });
        m.AddCodeHook(p.Segment(0x0EDE), 0x047C, mm =>
        {
            if (!inTarget) return;
            inTarget = false;
            targets += Own(mm) - targetStart;
            targetCalls++;
        });
        var spread = new List<long>();
        for (int n = 0; n < 60; n++)
        {
            var r = new Random(0x0388 + n);
            h.Begin(r, (o, rr) =>
            {
                RandomBytes(o, rr, L.IsComputer, 4, x => x.Next(2));
                if (n % 2 == 1)
                {
                    RandomBytes(o, rr, L.RobotParts, 24, x => x.Next(4) == 0 ? x.Next(0, 12) : x.Next(256));
                    for (int i = 0; i < 4; i++) o.WriteDword((ushort)(L.Robot376C + 4 * i), (uint)rr.Next(0, 200));
                    o.WriteByte(Traders.Core.Ai.Combat.CombatAiLayout.CommonTarget, (byte)(rr.Next(3) == 0 ? rr.Next(4) : 0xFF));
                    RandomBytes(o, rr, L.Rank, 4, x => x.Next(4));
                    RandomBytes(o, rr, L.HitFlash, 4, x => x.Next(3) == 0 ? x.Next(1, 20) : 0);
                }
            });
            flips.Clear();
            long t0 = targets, c0 = targetCalls, s0 = stubs.Calls;
            long total = LogicCostTests.Count(p, 0x0EDE, 0x0388, []) - (stubs.Calls - s0);
            var original = new List<long>();
            long last = entry, lastStubs = s0 + 1; // the first flip's far return runs after its hook
            foreach (var (instr, s) in flips)
            {
                original.Add(instr - last - (s - lastStubs));
                last = instr;
                lastStubs = s;
            }
            original.Add(total - original.Sum());

            var cost = new LogicCost();
            h.Output.Cost = cost;
            var port = new List<long>();
            long mark = 0;
            foreach (var _ in Battle.Start(h.D, h.Random, h.Output))
                if (cost.Instructions != mark)
                {
                    port.Add(cost.Instructions - mark);
                    mark = cost.Instructions;
                }
            h.Output.Cost = null;
            long computers = targetCalls - c0;
            port.Add(cost.Instructions - mark);
            if (computers > 0) spread.Add((targets - t0) / computers);
            Assert.True(original.SequenceEqual(port),
                $"case {n}: original {string.Join(" ", original)}, port {string.Join(" ", port)}");
        }
        output.WriteLine($"150F:18A0: {targetCalls} calls, mean {(double)targets / Math.Max(1, targetCalls):F1}, per case {string.Join(" ", spread)}");
        Assert.True(targetCalls > 60 && spread.Distinct().Count() > 5, $"target choices: {targetCalls} calls, {spread.Distinct().Count()} different means");
    }

    /// <summary>
    /// The move sound 0EDE:23BA with the sound call 21A7:0054 (sound on or off, BattleMoved and MovedBefore at random): the work
    /// of the original from its entry to its return equals the port's. Counter-check (local): the jump of the first branch left
    /// out (1 → 0) turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:23BA – instruction count (with 21A7:0054)
    [GameDataFact]
    public void Move_sound_costs_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        h.Original.Machine.Out8(0x21, 0xFF);
        int sounds = 0;
        for (int n = 0; n < 48; n++)
        {
            var r = new Random(0x23BA + n);
            int k = n;
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.BattleMoved, (byte)(k % 3 == 0 ? 0 : rr.Next(1, 256)));
                o.WriteByte(BattleLayout.MovedBefore, (byte)((k / 3) % 4 == 3 ? rr.Next(2, 256) : (k / 3) % 4 % 2));
                o.WriteWord(L.Sound, (ushort)(k / 12 % 2));
            });
            long original = LogicCostTests.Count(h.Original, 0x0EDE, 0x23BA, []);
            var cost = new LogicCost();
            h.Output.Cost = cost;
            int before = h.Output.Events.Count;
            Battle.MoveSound(h.D, h.Output);
            if (h.Output.Events.Count > before) sounds++;
            h.Output.Cost = null;
            Assert.True(original == cost.Instructions, $"23BA case {n}: original {original}, port {cost.Instructions}");
        }
        Assert.True(sounds >= 12, $"only {sounds} sound calls");
    }

    /// <summary>
    /// The flags 0EDE:0362 with the flash 1D7E (BattleFlags 0 to 3, FlashCounter at random): the own work of the original from its
    /// entry to its return equals the port's, the battle preparation 150F:012E on the real field included. The palette step
    /// 21FD:03EB (the output layers' work with its retrace wait) is stubbed with a far return and subtracted per call.
    /// Counter-check (local): 3 instead of 4 for a negative counter in 1D7E turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0362 – instruction count (with 1D7E and 150F:012E; 21FD:03EB stubbed)
    [GameDataFact]
    public void Flags_cost_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        var p = h.Original;
        p.Machine.Out8(0x21, 0xFF);
        long stubs = 0;
        foreach (var (seg, off) in new (ushort, ushort)[] { (0x21FD, 0x03EB) })
        {
            p.Machine.AddCodeHook(p.Segment(seg), off, _ => stubs++);
            p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
        }
        int flashes = 0, ends = 0;
        for (int n = 0; n < 64; n++)
        {
            var r = new Random(0x0362 + n);
            int k = n;
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.BattleFlags, (byte)(k % 4 | (rr.Next(4) == 0 ? rr.Next(256) & 0xFC : 0)));
                o.WriteByte(BattleLayout.FlashCounter, (byte)(rr.Next(3) == 0 ? rr.Next(256) : rr.Next(0, 3)));
            });
            long s0 = stubs;
            byte counter = h.D.U8(BattleLayout.FlashCounter);
            long original = LogicCostTests.Count(p, 0x0EDE, 0x0362, []) - (stubs - s0);
            var cost = new LogicCost();
            h.Output.Cost = cost;
            foreach (var _ in Battle.Flags(h.D, h.Output)) { }
            h.Output.Cost = null;
            if ((k & 2) != 0)
            {
                flashes++;
                if (unchecked((sbyte)(counter - 1)) < 0) ends++;
            }
            Assert.True(original == cost.Instructions, $"0362 case {n}: original {original}, port {cost.Instructions}");
        }
        Assert.True(flashes >= 20 && ends >= 4, $"branches: flashes {flashes}, ends {ends}");
    }

    /// <summary>
    /// The field animation 1E7E:0BCA with 0C87 and 0DB3 (counters, delays, positions, steps and grid values at random as in
    /// <see cref="BattleDifferentialTests.Field_animation_matches_the_original"/>): the work of the original from its entry to
    /// its return equals the port's; the cell blit 0A96:0311 (the output layers' work) is stubbed with a far return and
    /// subtracted per call. Counter-check (local): 20 → 19 for the row of 0C87 turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 1E7E:0BCA – instruction count (with 0C87 and 0DB3; 0A96:0311 stubbed)
    [GameDataFact]
    public void Field_animation_costs_the_instructions_of_the_original()
    {
        var h = new BattleHarness();
        var p = h.Original;
        p.Machine.Out8(0x21, 0xFF);
        long stubs = 0;
        p.Machine.AddCodeHook(p.Segment(0x0A96), 0x0311, _ => stubs++);
        p.Machine.Mem.Write8(p.Segment(0x0A96), 0x0311, 0xCB);
        int steps = 0;
        long blits = 0;
        for (int n = 0; n < 400; n++)
        {
            var r = new Random(0x0BCA + n);
            h.Begin(r, (o, rr) =>
            {
                BattleDifferentialTests.RandomGrid(o, rr);
                o.WriteWord(L.FieldAnimFrames, (ushort)(rr.Next(5) == 0 ? 0 : rr.Next(1, 4)));
                o.WriteWord(L.FieldAnimDelay, (ushort)(rr.Next(4) == 0 ? rr.Next(0, 3) : 1));
                o.WriteWord(L.FieldAnimX, (ushort)rr.Next(0, 25));
                o.WriteWord(L.FieldAnimY, (ushort)rr.Next(0, 25));
                bool vertical = rr.Next(2) == 0;
                o.WriteByte(L.FieldAnimStepX, (byte)(vertical ? 0 : rr.Next(2) == 0 ? 1 : 0xFF));
                o.WriteByte(L.FieldAnimStepY, (byte)(vertical ? (rr.Next(2) == 0 ? 1 : 0xFF) : 0));
            });
            long s0 = stubs;
            short before = h.D.S16(L.FieldAnimFrames);
            long original = LogicCostTests.Count(p, 0x1E7E, 0x0BCA, []) - (stubs - s0);
            blits += stubs - s0;
            var cost = new LogicCost();
            h.Output.Cost = cost;
            Battle.FieldAnimation(h.D, h.Output);
            h.Output.Cost = null;
            if (h.D.S16(L.FieldAnimFrames) != before) steps++;
            Assert.True(original == cost.Instructions, $"0BCA case {n}: original {original}, port {cost.Instructions}");
        }
        Assert.True(steps > 150 && blits > 200, $"steps {steps}, blits {blits}");
    }

    /// <summary>
    /// 150F:18A0 with 18F1, 1A8E, 1AD8, 1BFE, LMOD 0000:4F98 and random 21FD:01BA from its entry to its return, on the
    /// randomised states of <see cref="CombatAiTargetsDifferentialTests"/> (half of them past the early exits of 18F1).
    /// Counter-check (local): one instruction less for the robot index test of 18F1 (5 → 4) turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 150F:18A0 – instruction count (with 18F1, 1A8E, 1AD8, 1BFE, LMOD 0000:4F98 and 21FD:01BA)
    [GameDataFact]
    public void Target_choice_costs_the_instructions_of_the_original()
    {
        var h = new CombatAiHarness();
        h.P.Machine.Out8(0x21, 0xFF);
        int attack = 0, loops = 0, common = 0;
        long low = long.MaxValue, high = 0;
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x18A0 + n);
            var d = CombatAiTargetsDifferentialTests.Arrange(h, r);
            if (n % 2 == 0) CombatAiTargetsDifferentialTests.Favour(d, r);
            h.Load(d);
            long original = LogicCostTests.Count(h.P, 0x150F, 0x18A0, []);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var random = new Traders.Core.OriginalRandom(new Traders.Core.RecordedClock([]), ported.U32(L.RandomSeed));
            var cost = new LogicCost();
            Traders.Core.Ai.Combat.CombatAi.ChooseTarget(ported, random, cost);
            Assert.True(original == cost.Instructions, $"18A0 case {n}: original {original}, port {cost.Instructions}");
            if (h.P.ReadByte((ushort)(Traders.Core.Ai.Combat.CombatAiLayout.AttackTarget + d.S8(L.ActivePlayer))) != 0xFF) attack++;
            if (random.Seed != ported.U32(L.RandomSeed)) loops++;
            if (d.U8(Traders.Core.Ai.Combat.CombatAiLayout.CommonTarget) != 0xFF) common++;
            low = Math.Min(low, original);
            high = Math.Max(high, original);
        }
        output.WriteLine($"150F:18A0: {low}–{high} instructions, {loops} with the loop of 18F1, {common} with a common target");
        Assert.True(loops > 200 && common > 200 && attack > 50, $"branches: loop {loops}, common {common}, attack {attack}");
    }

    // [DIFFERENTIAL] 150F:004C – instruction count (with 0825:06CB, LUDIV, LXMUL and 21FD:01BA)
    [GameDataFact]
    public void Battle_start_of_the_ai_costs_the_instructions_of_the_original()
    {
        var h = new CombatAiHarness();
        h.P.Machine.Out8(0x21, 0xFF);
        int common = 0, early = 0;
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x004C + n);
            var d = CombatAiTargetsDifferentialTests.Arrange(h, r);
            d.Set(L.ComputerIq, (ushort)(r.Next(6) == 0 ? r.Next(0x10000) : r.Next(4)));
            d.Set(MenuLayout.AllComputers, (byte)(r.Next(3) == 0 ? r.Next(1, 256) : 0));
            d.Set(L.Target, r.Next(4) == 0 ? (uint)r.Next() * 3u : (uint)(10000 * r.Next(1, 6)));
            for (int i = 0; i < 4; i++)
                d.Set(L.Cash + 4 * i, r.Next(3) == 0 ? r.Next(-5000, 80000) : r.Next(0, 60000));
            if (n % 5 == 0)
            {
                // wealths near 9·(Target / 10), the edges of the comparison (input only)
                uint threshold = d.U32(L.Target) / 10 * 9 + (uint)(n % 3) - 1;
                byte keep = d.U8(L.ActivePlayer);
                for (int i = 0; i < 4; i++)
                {
                    d.Set(L.ActivePlayer, (byte)i);
                    int gap = unchecked((int)threshold - Traders.Core.Rules.Wealth.Total(d));
                    d.Set(L.Cash + 4 * i, unchecked(d.S32(L.Cash + 4 * i) + gap));
                }
                d.Set(L.ActivePlayer, keep);
            }
            h.Load(d);
            long original = LogicCostTests.Count(h.P, 0x150F, 0x004C, []);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var random = new Traders.Core.OriginalRandom(new Traders.Core.RecordedClock([]), ported.U32(L.RandomSeed));
            var cost = new LogicCost();
            Traders.Core.Ai.Combat.CombatAi.StartBattle(ported, random, cost);
            Assert.True(original == cost.Instructions, $"004C case {n}: original {original}, port {cost.Instructions}");
            if (h.P.ReadByte((ushort)Traders.Core.Ai.Combat.CombatAiLayout.CommonTarget) != 0xFF) common++;
            if (original < 20) early++;
        }
        Assert.True(common > 150 && early > 50, $"branches: common target {common}, early return {early}");
    }

    /// <summary>
    /// The move choice 150F:06E4 with 18A0 and the dispatcher 07C2 with its orders and helpers on the randomised move states of
    /// <see cref="CombatAiMovesDifferentialTests"/> (half the seats computers, half the computers in mode 0Fh with BattleCountdown a
    /// multiple of 50 in a third of the cases): the work of the original from its entry to its return equals the port's.
    /// Counter-check (local): 6 → 5 for the countdown test, 41 → 40 per try of 0844 or 12 → 11 for the slope test of 12CF turns
    /// the test red.
    /// </summary>
    // [DIFFERENTIAL] 150F:06E4 – instruction count (with 18A0 and 07C2)
    // [DIFFERENTIAL] 150F:07C2 – instruction count (with 0844, 0964, 09CA, 0AB4, 0BB6, 0C0B, 0C60, 0C7E, 0DCC, 0DEC, 0FA3, 0FD4,
    // 100B, 11E9, 12CF, 13C6, 140E, 15AB, 15E2, 15F2, 1629, 1644, 0406, 000B and 21FD:01BA)
    [GameDataFact]
    public void Move_choice_costs_the_instructions_of_the_original()
    {
        var h = new CombatAiHarness();
        var m = h.P.Machine;
        m.Out8(0x21, 0xFF);
        var reached = new Dictionary<ushort, int>();
        foreach (ushort at in Orders)
        {
            ushort a = at;
            m.AddCodeHook(h.P.Segment(0x150F), a, _ => reached[a] = reached.GetValueOrDefault(a) + 1);
        }
        for (int n = 0; n < 4000; n++)
        {
            var r = new Random(0x06E4 + n);
            var d = CombatAiMovesDifferentialTests.Arrange(h, r);
            for (int i = 0; i < 4; i++)
            {
                if (r.Next(2) == 0) d.Set(L.IsComputer + i, (byte)1);
                if (r.Next(2) == 0) d.Set(L.RobotPhaseMode + i, (byte)0x0F);
            }
            if (n % 3 == 0) d.Set(L.BattleCountdown, (short)(50 * r.Next(-3, 200)));
            h.Load(d);
            long original = LogicCostTests.Count(h.P, 0x150F, 0x06E4, []);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var random = new Traders.Core.OriginalRandom(new Traders.Core.RecordedClock([]), ported.U32(L.RandomSeed));
            var cost = new LogicCost();
            Traders.Core.Ai.Combat.CombatAi.ChooseMoves(ported, random, cost);
            Assert.True(original == cost.Instructions, $"06E4 case {n}: original {original}, port {cost.Instructions}");
        }
        output.WriteLine(string.Join(", ", Orders.Select(a => $"{a:X4} {reached.GetValueOrDefault(a)}")));
        foreach (ushort a in Orders) Assert.True(reached.GetValueOrDefault(a) > 20, $"150F:{a:X4} reached {reached.GetValueOrDefault(a)} times");
    }

    private static readonly ushort[] Orders =
        [0x07A6, 0x0844, 0x0964, 0x09CA, 0x0AB4, 0x0BB6, 0x0C0B, 0x0C7E, 0x0DEC, 0x0FD4, 0x100B, 0x11E9, 0x12CF, 0x140E, 0x1644];

    /// <summary>
    /// The battle preparation 150F:012E with 02C2, 0331, 0406, 0438, 04D1, 05BB and 065A on random plans, robot and start cells
    /// and, in every fourth case, other direction tables (waves above 30 cells) as in
    /// <see cref="Traders.Tests.Ai.RobotBattlePreparationDifferentialTests"/>: the work of the original from its entry to its
    /// return equals the port's. Counter-check (local): 22 → 21 for queueing a cell in 0331 turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 150F:012E – instruction count (with 02C2, 0331, 0406, 0438, 04D1, 05BB and 065A)
    [GameDataFact]
    public void Battle_preparation_costs_the_instructions_of_the_original()
    {
        var h = new CombatAiHarness();
        h.P.Machine.Out8(0x21, 0xFF);
        long low = long.MaxValue, high = 0;
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(0x012E + n);
            var d = h.Fresh();
            d.Set(L.ActivePlayer, (byte)r.Next(256));
            int solid = n % 5 == 0 ? 100 : r.Next(40, 100);
            for (int i = 0; i < BattleFieldLayout.PlanSize * BattleFieldLayout.PlanSize; i++)
                d.Set(BattleFieldLayout.Plan + i, (byte)(r.Next(100) < solid ? (r.Next(10) == 0 ? r.Next(2, 256) : 1) : 0));
            for (int p = 0; p < 4; p++)
            {
                d.Set(BattleFieldLayout.RobotX + p, PlanCell(r));
                d.Set(BattleFieldLayout.RobotY + p, PlanCell(r));
                d.Set(BattleFieldLayout.StartX + p, PlanCell(r));
                d.Set(BattleFieldLayout.StartY + p, PlanCell(r));
            }
            for (int i = 0; i < 16; i++) d.Set(Traders.Core.Ai.RobotBattlePreparation.Reach + i, (byte)r.Next(256));
            if (n % 4 == 3)
            {
                for (int k = 0; k < 8; k++)
                {
                    d.Set(Traders.Core.Ai.RobotBattlePreparation.DirectionX + k, (sbyte)r.Next(-7, 8));
                    d.Set(Traders.Core.Ai.RobotBattlePreparation.DirectionY + k, (sbyte)r.Next(-7, 8));
                    d.Set(Traders.Core.Ai.RobotBattlePreparation.DirectionStep + k, (byte)r.Next(8));
                }
            }
            h.Load(d);
            long original = LogicCostTests.Count(h.P, 0x150F, 0x012E, []);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var cost = new LogicCost();
            Traders.Core.Ai.RobotBattlePreparation.Prepare(ported, cost);
            Assert.True(original == cost.Instructions, $"012E case {n}: original {original}, port {cost.Instructions}");
            low = Math.Min(low, original);
            high = Math.Max(high, original);
        }
        output.WriteLine($"150F:012E: {low}–{high} instructions");
    }

    private static byte PlanCell(Random r) => r.Next(8) == 0 ? new byte[] { 0, 25, 26, 255 }[r.Next(4)] : (byte)r.Next(1, 25);
}
