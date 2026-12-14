using Traders.Core;
using Traders.Core.Robots.Field;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Vga;
using Traders.Vga.Layers;
using L = Traders.Core.Robots.Field.BattleFieldLayout;

namespace Traders.Tests.Robots.Field;

/// <summary>
/// Differential tests of the battle field 1E7E:0004 and its callees (finding docs/routines/1E7E_0004_kampffeld.md): the
/// same data segment goes into the original (RefEmu, from snapshots of a running game at the entry of 0004,
/// <see cref="RobotFieldStates"/>) and the port. The port's commands are put into
/// the command list of <see cref="GraphicsLayers"/> on a copy of the data segment and executed there; afterwards the whole
/// 64 KB data segment – grid, plan, hole count, list, DS:37AA, robot frames and the random state DS:10D2 – and the number of
/// random() calls must be equal. Expected values come only from the original.
/// </summary>
public class BattleFieldDifferentialTests
{
    private const ushort Seg = 0x1E7E;

    /// <summary>Instruction budget of one call of 1E7E:0004 (a run takes about 1.5 million; the hole loop ends, see the finding).</summary>
    private const long Budget = 40_000_000;

    internal sealed class Case
    {
        private readonly List<short> _draws = [];
        private ushort _sp;

        public Case(OriginalProgram p)
        {
            P = p;
            p.Machine.AddCodeHook(p.Segment(0x21FD), 0x01BA, _ => _draws.Add((short)p.StackArgument(0)));
        }

        public OriginalProgram P { get; }
        public IReadOnlyList<short> Draws => _draws;

        public byte[] Port { get; private set; } = [];
        public Dgroup D { get; private set; } = null!;
        public GraphicsLayers Layers { get; private set; } = null!;
        public List<FieldCommand> Commands { get; } = [];
        public OriginalRandom Random { get; private set; } = null!;

        /// <summary>Takes the original's data segment as it is now as the port's input.</summary>
        public void Begin()
        {
            _sp = RobotFieldStates.StackInDs(P);
            Port = P.DataSegment();
            D = new Dgroup(Port);
            Layers = new GraphicsLayers(Traders.Tests.Field.FieldSceneHarness.DriverFrom(P), Port, new VgaDac(), new RetraceCounter())
                { DataSegment = P.Dgroup, OtherMemory = new Traders.Tests.Field.FieldSceneHarness.MachineMemory(P.Machine.Mem) };
            Random = new OriginalRandom(new RecordedClock([]), D.U32(DgroupLayout.RandomSeed));
            Commands.Clear();
            _draws.Clear();
        }

        /// <summary>Runs 1E7E:0004 in both and compares.</summary>
        public void RunAndAssert(string label)
        {
            Begin();
            Build(D, Random, Commands);
            D.Set(DgroupLayout.RandomSeed, Random.Seed);
            P.CallWithBudget(Budget, Seg, 0x0004);
            AssertSame(label);
        }

        public void AssertSame(string label)
        {
            Assert.True(_draws.Count == Random.Calls, $"{label}: original drew {_draws.Count} times, port {Random.Calls}");
            Play(Layers, Commands);
            byte[] original = P.DataSegment();
            for (int i = 0; i < 0x10000; i++)
            {
                if (original[i] != Port[i] && !Skipped(i) && !RobotFieldStates.InStack(i, _sp))
                    Assert.Fail($"{label}: DS:{i:X4} original {original[i]:X2}, port {Port[i]:X2} ({Commands.Count} commands, {_draws.Count} draws)");
            }
        }
    }

    /// <summary>
    /// Bytes the interrupt handlers of the original change while it runs (timer ticks, key table); the core has no
    /// interrupts. Nothing of the field, the plan, the list or the random state may be among them
    /// (<see cref="Skipped_bytes_are_only_those_of_the_interrupt_handlers"/>).
    /// </summary>
    /// <summary>The port's 1E7E:0004 with the abort guard of the test setup (#312): a loop without end fails instead of hanging.</summary>
    private static void Build(Dgroup d, OriginalRandom random, List<FieldCommand> commands) =>
        PortTimeLimit.Run(() => BattleField.Build(d, random, commands), "1E7E:0004");

    internal static bool Skipped(int offset) =>
        Traders.Tests.Phases.RefEmuWeekOracle.InterruptOwned.Any(r => offset >= r.Offset && offset < r.Offset + r.Length);

    [Fact]
    public void Skipped_bytes_are_only_those_of_the_interrupt_handlers()
    {
        int[] never =
        [
            .. Enumerable.Range(L.Grid, L.Size * L.Size), .. Enumerable.Range(L.Plan, L.PlanSize * L.PlanSize), L.HoleCount,
            .. Enumerable.Range(0x15BA, 6 + 100 * 0x1C), .. Enumerable.Range(DgroupLayout.RandomSeed, 4),
            DgroupLayout.ActivePlayer, .. Enumerable.Range(L.RobotFrame, 4), 0x082E,
            .. Enumerable.Range(Traders.Core.Ai.RobotBattlePreparation.Reach, 16),
            .. Enumerable.Range(Traders.Core.Ai.RobotBattlePreparation.PathMap, 128),
            .. Enumerable.Range(Traders.Core.Ai.RobotBattlePreparation.QueueX, 60),
            .. Enumerable.Range(Traders.Core.Ai.RobotBattlePreparation.QueueY, 60),
        ];
        Assert.DoesNotContain(never, Skipped);
        Assert.Equal(4 + 0x80 + 1 + 1, Enumerable.Range(0, 0x10000).Count(Skipped));
    }

    /// <summary>Puts the port's commands into the output layers in their order.</summary>
    internal static void Play(GraphicsLayers layers, IEnumerable<FieldCommand> commands) =>
        new Traders.Presentation.Robots.FieldScene(layers).Play(commands);

    /// <summary>A machine at the entry of 1E7E:0004 of robot week <paramref name="k"/> of the captured game.</summary>
    internal static Case At(int k) => new(RobotFieldStates.Resume(k));

    /// <summary>
    /// Random input on a real state: seed, page index, player byte, robot and start cells, labels and robot frames, player
    /// types and robot cycle; the
    /// grid, the plan and the hole count with garbage (0004 must overwrite them).
    /// </summary>
    internal static void Vary(Case c, Random r, int n)
    {
        for (int i = 0; i < L.Size * L.Size; i++) c.P.WriteByte((ushort)(L.Grid + i), (byte)r.Next(256));
        for (int i = 0; i < L.PlanSize * L.PlanSize; i++) c.P.WriteByte((ushort)(L.Plan + i), (byte)r.Next(3));
        c.P.WriteByte(L.HoleCount, (byte)r.Next(256));
        for (int p = 0; p < 4; p++)
        {
            if (r.Next(2) == 0)
            {
                c.P.WriteByte((ushort)(L.RobotX + p), (byte)r.Next(0, 25));
                c.P.WriteByte((ushort)(L.RobotY + p), (byte)r.Next(0, 25));
                c.P.WriteByte((ushort)(L.StartX + p), (byte)r.Next(0, 26));
                c.P.WriteByte((ushort)(L.StartY + p), (byte)r.Next(0, 26));
            }
            if (r.Next(3) == 0) c.P.WriteByte((ushort)(L.RobotLabel + p), (byte)(r.Next(3) == 0 ? 0xFF : r.Next(4)));
            c.P.WriteByte((ushort)(L.RobotFrame + p), (byte)r.Next(256));
            c.P.WriteByte((ushort)(DgroupLayout.IsComputer + p), (byte)r.Next(2)); // humans and computers (not read)
        }
        c.P.WriteByte(0x08EC, (byte)r.Next(1, 5)); // robot cycle 1…4 (not read)
        c.P.WriteByte(DgroupLayout.ActivePlayer, (byte)r.Next(256));
        c.P.WriteWord(0x082E, (ushort)r.Next(2));
        uint seed = n switch { 0 => 1, 1 => 0, 2 => uint.MaxValue, _ => (uint)r.Next() ^ ((uint)r.Next() << 16) };
        c.P.WriteDword(OriginalProgram.RandomStateOffset, seed);
    }

    // [DIFFERENTIAL] 1E7E:0004
    // [DIFFERENTIAL] 1E7E:0132
    // [DIFFERENTIAL] 1E7E:049C
    // [DIFFERENTIAL] 1E7E:06A7
    // [DIFFERENTIAL] 1E7E:07AA
    // [DIFFERENTIAL] 1E7E:07E8
    // [DIFFERENTIAL] 1E7E:0812
    // [DIFFERENTIAL] 1E7E:09C4
    [GameDataFact]
    public void Field_of_four_robot_weeks_matches_the_original_in_the_running_game()
    {
        var states = RobotFieldStates.All;
        Assert.Equal(RobotFieldStates.Weeks, states.Count);
        Assert.Equal(RobotFieldStates.Weeks, states.Select(s => s.Week).Distinct().Count());
        for (int k = 0; k < states.Count; k++)
        {
            var c = At(k);
            int retraces = 0;
            c.P.Machine.AddCodeHook(c.P.Segment(0x0D73), 0x00D3, _ => retraces++);
            c.Begin();
            Assert.Equal(states[k].FieldEntry, c.Port);
            Build(c.D, c.Random, c.Commands);
            c.D.Set(DgroupLayout.RandomSeed, c.Random.Seed);
            Assert.True(c.P.RunToRoutine(0x150F, 0x012E, 60), "150F:012E not reached");
            c.AssertSame($"robot week {k} (week {states[k].Week})");
            Assert.Equal(0, retraces); // no frame: 0004 runs within the frame of its call
            Assert.Equal(states[k].FieldExit, c.P.DataSegment());
        }
    }

    // [DIFFERENTIAL] 1E7E:0004
    [GameDataFact]
    public void Field_matches_the_original_for_many_seeds_and_inputs()
    {
        var holes = new HashSet<int>();
        var draws = new HashSet<int>();
        for (int n = 0; n < 48; n++)
        {
            var r = new Random(0x0004 + n);
            var c = At(n % RobotFieldStates.Weeks);
            Vary(c, r, n);
            c.RunAndAssert($"case {n}");
            holes.Add(c.D.U8(L.HoleCount));
            draws.Add(c.Draws.Count);
            Assert.Equal(4, c.D.S8(DgroupLayout.ActivePlayer));
        }
        Assert.Contains(0, holes); // random(4) = 0: no holes
        Assert.True(holes.Count > 10, $"hole counts {string.Join(",", holes)}");
        Assert.True(draws.Count > 10, $"draw counts {string.Join(",", draws)}");
    }
}
