using Traders.Assets;
using Traders.Core;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Purchase;
using Traders.Core.State;
using Traders.Presentation.Menus;
using Traders.Presentation.Robots;
using Traders.RefEmu;
using Traders.RefEmu.Machine;
using Traders.Tests.Harvest;
using Traders.Tests.Startup;
using Traders.Vga;
using Traders.Vga.Layers;
using K = Traders.Core.Ai.RobotPurchaseLayout;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Robots.Purchase.RobotShopLayout;

namespace Traders.Tests.Robots.Purchase;

/// <summary>
/// The robot purchase 1C68:00A5 with the decision 1C68:006B frame by frame in a running game against the original (lane kauf
/// part 2). The original runs from a snapshot at the entry of 00A5 (reached by the game itself with four computers and ROBOT
/// BATTLE on; see <see cref="Games"/>) with live graphics and sound. Seats made human get control 4 (arrows, Ins) or 3 (letters); their keys
/// come from a scripted player (<see cref="Shopper"/>) that looks at the original's data segment at the end of every retrace
/// and writes the key table there; the port gets the same keys for its next frame. A frame of the original is one retrace
/// wait (entry into 0D73:00D3). The port runs <see cref="RobotPurchaseStep"/> as call 18 of a <see cref="PhaseMachine"/>, one
/// <see cref="PhaseTick"/> per frame. At the k-th retrace of the original the port must wait its k-th frame; there the data
/// segment (outside <see cref="Owned"/>), the number of random() calls and the number of output calls so far are compared; at
/// the return of 006B (1C68:0031) once more, with AL and the whole list of output calls (routine and arguments; calls made by
/// the output layers or inside the drawing routines of 1C68 left out, see <see cref="Recorded"/>). Part 3: the port's
/// <see cref="PurchaseShopScene"/> plays every output call when the core reports it, on graphics layers set up from the
/// original at the entry (VRAM, atlas, DAC, layers' data segment); at every retrace and at the return the picture (VRAM planes,
/// display start, DAC) and the command list 0A96 are compared with the original's, and the scene must wait exactly the core's
/// retraces (as <c>FatMikeFrameHarness</c>). Expected values come only from the RefEmu; nothing derived from T.EXE is written to
/// disk (AGENTS.md 2.1).
/// </summary>
internal static class RobotShopFrameHarness
{
    private const ushort Seg1C68 = 0x1C68, Seg21FD = 0x21FD, SegRetrace = 0x0D73;

    /// <summary>Return address of the call of 1C68:006B in 1C68:000B (the port's step ends there).</summary>
    private const ushort AfterDecision = 0x0031;

    /// <summary>Data segment bytes the output layers and interrupt handlers own (the harvest's set and the picture cache).</summary>
    public static readonly (int Offset, int Length, string Owner)[] Owned =
    [
        .. HarvestFrameHarness.Owned,
        (0x4C04, 0x10F, "186C:0002 picture cache with heap pointers (host); starts after the budgets DS:4BF4…4C03"),
    ];

    private const long MaxFrames = 12_000;

    /// <summary>A game: robot cycle DS:08EC and computer IQ (null = default) set at the start of week 0.</summary>
    public sealed record Game(byte Cycle, short? Iq);

    public static readonly Game Cycle1 = new(1, null);
    public static readonly Game Cycle2Dim = new(2, 0);

    /// <summary>
    /// The default game (four computers) with ROBOT BATTLE on, run on to the purchase entries asked for; snapshots per robot week.
    /// The battle part of call 18 is skipped (at the return of 006B the run continues at <c>pop bp; retf</c> of 000B), so later
    /// weeks are games without battle results; the purchase is the original's.
    /// </summary>
    private static class Games
    {
        private sealed class Run
        {
            public required Lazy<OriginalProgram> Program { get; init; }
            public Dictionary<int, MachineSnapshot> Taken { get; } = [];
        }

        private static readonly object Gate = new();
        private static readonly Dictionary<Game, Run> Runs = [];

        public static MachineSnapshot At(Game game, int week)
        {
            Run? run;
            lock (Gate)
            {
                if (!Runs.TryGetValue(game, out run))
                {
                    run = new Run { Program = new Lazy<OriginalProgram>(() => Start(game)) };
                    Runs[game] = run;
                }
            }
            // one lock per game: the two games of the tests run in parallel
            lock (run)
            {
                while (!run.Taken.ContainsKey(week))
                {
                    var p = run.Program.Value;
                    Assert.True(p.RunToRoutine(Seg1C68, 0x00A5, 3600), $"purchase not reached (week {p.Week})");
                    Assert.True(p.Week <= week, $"purchase of week {week} not in this game (now week {p.Week})");
                    run.Taken[p.Week] = p.Snapshot();
                    p.Machine.Run(1);
                }
                return run.Taken[week];
            }
        }

        private static OriginalProgram Start(Game game)
        {
            var p = OriginalProgram.StartGame(TestGameData.DosDir);
            Assert.True(p.RunToWeekStart(0, 600), "week 0 not reached");
            p.WriteByte(L.RobotBattle, 1);
            p.WriteByte(L.RobotCycle, game.Cycle);
            if (game.Iq is short iq) p.WriteWord(L.ComputerIq, (ushort)iq);
            p.Machine.AddCodeHook(p.Segment(Seg1C68), AfterDecision, mm => mm.Cpu.IP = 0x0069);
            return p;
        }
    }

    /// <summary>The original's data segment at the purchase entry of <paramref name="week"/> (before any change of a script).</summary>
    public static byte[] EntryState(Game game, int week) =>
        OriginalProgram.Resume(TestGameData.DosDir, Games.At(game, week)).DataSegment()[..L.Size];

    /// <summary>One wish of a scripted human: buy item <c>Item</c> (or, with <c>Left</c>, step left so many times at its counter first).</summary>
    public sealed record Wish(int Item, int Left = 0);

    /// <summary>
    /// A human seat with its wishes; after the last one he walks to the exit and enters it. Control 4 (arrows, Ins) or, with
    /// <c>Letters</c>, control 3 (X, Z, Q, A, space): two humans on control 4 would share their keys.
    /// </summary>
    public sealed record Seat(int Player, Wish[] Wishes, bool Letters = false);

    /// <summary>A run: game and robot week (snapshot at the entry of 00A5), human seats, bytes set at the entry (both sides).</summary>
    public sealed record Script(Game Game, int Week, Seat[] Humans, (int Offset, byte[] Bytes)[] Set);

    /// <summary>Result of a run (diagnostics and coverage of the scenarios).</summary>
    public sealed record Result(int Retraces, int Passes, long RandomCalls, bool Fights, List<string> Events, byte[] DataSegment,
        List<string> Log, int PicturesCompared, int DistinctPictures)
    {
        /// <summary>
        /// Per retrace wait the work before it (#429): instructions of the original from the end of the previous wait to the
        /// entry of this one without those of hardware interrupts, and the instructions the port charges in between (driver
        /// and core); the first wait counts from the entry of 1C68:00A5.
        /// </summary>
        public List<(long Original, long Port)> Work { get; init; } = [];
    }

    /// <summary>
    /// Counter-tests: a mutation of the port (core frames or input) or of what the scene is given (an item panel 10DC left
    /// out, the type picture 0DEA of the next type, the part bar 1372 of the pair before).
    /// </summary>
    public enum Mutation { None, DoubleFrame, HumanInputTwice, SkipItemPanel, NextTypePicture, PartBarOfPairBefore }

    /// <summary>Retrace wait of the port's layers: notes the port frame of every wait.</summary>
    private sealed class FrameRetraces : IRetraceWait
    {
        public long CurrentFrame { get; set; }

        public List<long> Frames { get; } = [];

        /// <summary>Instructions charged by the port (driver and core) at every wait (#429).</summary>
        public List<long> Charged { get; } = [];

        public Func<long>? Instructions { get; set; }

        public void WaitForRetrace()
        {
            Frames.Add(CurrentFrame);
            Charged.Add(Instructions?.Invoke() ?? 0);
        }
    }

    /// <summary>Picture resources (186C:0002) from the original files.</summary>
    private sealed class Pictures : IPictureSource
    {
        public byte[] Decrunched(int resource) =>
            PowerPacker.Decrunch(File.ReadAllBytes(TestGameData.Dos(ResourceTable.Pictures[resource].Vga)));
    }

    /// <summary>Real-mode memory as a flat copy (texts outside DS).</summary>
    private sealed class LinearMemory(byte[] memory) : IFarMemory
    {
        public byte Read(ushort segment, ushort offset) => memory[((segment << 4) + offset) & 0xFFFFF];

        public void Write(ushort segment, ushort offset, byte value) => memory[((segment << 4) + offset) & 0xFFFFF] = value;
    }

    private sealed record PortOutput(PurchaseShopScene Scene, ModeXDriver Driver, VgaDac Dac, FrameRetraces Retraces);

    private static PortOutput SetUpOutput(OriginalProgram o, Dgroup core)
    {
        var retraces = new FrameRetraces();
        var driver = Traders.Tests.Field.FieldSceneHarness.DriverFrom(o);
        var dac = new VgaDac();
        o.Machine.Vga.Dac.CopyTo(dac.Registers, 0);
        var memory = o.Machine.Mem.ReadBlock(0, 0, 0x100000);
        var layers = new GraphicsLayers(driver, o.DataSegment(), dac, retraces)
            { DataSegment = o.Dgroup, OtherMemory = new LinearMemory(memory) };
        return new PortOutput(new PurchaseShopScene(layers, core, new Pictures()), driver, dac, retraces);
    }

    /// <summary>Picture state: VRAM planes, DAC, CRTC start (first difference named).</summary>
    private static void ComparePicture(OriginalProgram o, PortOutput port, string where)
    {
        var vga = o.Machine.Vga;
        Assert.True(vga.StartAddress == port.Driver.DisplayStart,
            $"{where}: display start original {vga.StartAddress:X4}, port {port.Driver.DisplayStart:X4}");
        for (int pl = 0; pl < 4; pl++)
        {
            var a = vga.Planes[pl].AsSpan();
            var b = port.Driver.Vram.Planes[pl].AsSpan();
            int k = a.CommonPrefixLength(b);
            if (k < a.Length)
                Assert.Fail($"{where}: plane {pl} offset {k:X4} (page {k / 0x4000}, x {(k % 0x4000) % 80 * 4 + pl}, y {k % 0x4000 / 80}) " +
                            $"original {a[k]:X2} port {b[k]:X2}");
        }
        int d = vga.Dac.AsSpan().CommonPrefixLength(port.Dac.Registers);
        if (d < port.Dac.Registers.Length)
            Assert.Fail($"{where}: DAC colour {d / 3} component {d % 3} original {vga.Dac[d]:X2} port {port.Dac.Registers[d]:X2}");
    }

    /// <summary>The command list 0A96: count DS:15BE and its used entries of the original against the port's layers.</summary>
    private static void CompareList(OriginalProgram o, PortOutput port, string where)
    {
        var ods = o.DataSegment();
        var pds = port.Scene.Layers.Ds;
        int count = ods[GraphicsLayers.ListCount] | ods[GraphicsLayers.ListCount + 1] << 8;
        int portCount = pds[GraphicsLayers.ListCount] | pds[GraphicsLayers.ListCount + 1] << 8;
        Assert.True(count == portCount, $"{where}: command list with {count} entries in the original, {portCount} in the port");
        var a = ods.AsSpan(GraphicsLayers.ListStart, count * GraphicsLayers.EntrySize);
        var b = pds.AsSpan(GraphicsLayers.ListStart, count * GraphicsLayers.EntrySize);
        int k = a.CommonPrefixLength(b);
        if (k < a.Length)
            Assert.Fail($"{where}: command list entry {k / GraphicsLayers.EntrySize} byte {k % GraphicsLayers.EntrySize:X2} " +
                        $"original {a[k]:X2} port {b[k]:X2}");
    }

    private static ulong PictureHash(OriginalProgram o) =>
        Traders.Tests.Presentation.MenuSceneHarness.Hash(o.Machine.Vga.Planes, o.Machine.Vga.Dac, o.Machine.Vga.StartAddress);

    /// <summary>What the scene is given for an output call of the core under <paramref name="mutation"/> (null: left out).</summary>
    private static PurchaseEvent? ForScene(PurchaseEvent e, Mutation mutation) => mutation switch
    {
        Mutation.SkipItemPanel when e.Call == PurchaseCall.DrawItemPanel => null,
        Mutation.NextTypePicture when e.Call == PurchaseCall.DrawType => e with { Args = [e.Args[0], e.Args[1], (short)((e.Args[2] + 1) % 3)] },
        Mutation.PartBarOfPairBefore when e.Call == PurchaseCall.DrawPartBar => e with { Args = [(short)((e.Args[0] + 2) % 3)] },
        _ => e,
    };

    /// <summary>Output calls recorded on the original's side: routine and number of word arguments.</summary>
    private static readonly (PurchaseCall Call, int Args)[] Recorded =
    [
        (PurchaseCall.LoadPicture, 1), (PurchaseCall.ObjectBuffers, 5), (PurchaseCall.ObjectImage, 6), (PurchaseCall.ShowObject, 2),
        (PurchaseCall.HideObjects, 0), (PurchaseCall.FadeOut, 1), (PurchaseCall.BasePalette, 2), (PurchaseCall.FadeIn, 0),
        (PurchaseCall.ClearList, 0), (PurchaseCall.RunList, 0), (PurchaseCall.Flip, 0), (PurchaseCall.RestoreObjects, 0),
        (PurchaseCall.DrawObjects, 0), (PurchaseCall.Pause, 0), (PurchaseCall.LastFrame, 0), (PurchaseCall.Sound, 2),
        (PurchaseCall.Blit, 6), (PurchaseCall.Blit8, 5), (PurchaseCall.Blit16, 5), (PurchaseCall.DrawShop, 0),
        (PurchaseCall.DrawTypeFrame, 2), (PurchaseCall.DrawType, 3), (PurchaseCall.DrawPart, 3), (PurchaseCall.DrawBudget, 0),
        (PurchaseCall.DrawStock, 0), (PurchaseCall.DrawTypeText, 0), (PurchaseCall.ClearPanel, 0), (PurchaseCall.DrawEmptyPanel, 0),
        (PurchaseCall.DrawItemPanel, 0), (PurchaseCall.DrawPartBar, 1), (PurchaseCall.DrawPartBars, 1),
    ];

    /// <summary>
    /// A call counts when it comes straight from the purchase code of 1C68: the return address lies in 1C68 outside its pure
    /// drawing routines 0B75…14B8 (their own calls are the scene's).
    /// </summary>
    private static bool FromPurchase(ushort retIp) => retIp is < 0x0B75 or >= 0x14B9;

    // The three switches below hold per execution context (review P3-5, PR #434): a test that sets one changes only its own
    // runs, not those of test classes running in parallel (before, RobotShopCallProbe's probe ran in the runs of
    // RobotShopCostTests and failed with "Collection was modified").
    private static readonly AsyncLocal<Action<OriginalProgram>?> ProbeOfContext = new();
    private static readonly AsyncLocal<bool> DropLogicCostOfContext = new();
    private static readonly AsyncLocal<Action<PurchaseEvent, long>?> PortEventCostOfContext = new();

    /// <summary>Measuring probes only: called with the original right after it is resumed.</summary>
    internal static Action<OriginalProgram>? Probe { get => ProbeOfContext.Value; set => ProbeOfContext.Value = value; }

    /// <summary>Counter-check of the computing time: the core charges nothing.</summary>
    internal static bool DropLogicCost { get => DropLogicCostOfContext.Value; set => DropLogicCostOfContext.Value = value; }

    /// <summary>Measuring probes only: instructions the scene charged for each output call.</summary>
    internal static Action<PurchaseEvent, long>? PortEventCost { get => PortEventCostOfContext.Value; set => PortEventCostOfContext.Value = value; }

    public static Result Run(Script script, Mutation mutation = Mutation.None)
    {
        var o = OriginalProgram.Resume(TestGameData.DosDir, Games.At(script.Game, script.Week));
        var m = o.Machine;
        Assert.True(o.IsAt(Seg1C68, 0x00A5), "snapshot not at 1C68:00A5");
        Probe?.Invoke(o);
        foreach (var seat in script.Humans)
        {
            o.WriteByte((ushort)(ControlReader.IsComputer + seat.Player), 0);
            o.WriteByte((ushort)(ControlReader.ControlType + seat.Player), (byte)(seat.Letters ? 3 : 4));
        }
        foreach (var (at, bytes) in script.Set)
            for (int i = 0; i < bytes.Length; i++) o.WriteByte((ushort)(at + i), bytes[i]);

        ushort seg1C68 = o.Segment(Seg1C68), dgroup = o.Dgroup;
        var originalEvents = new List<string>();
        int originalFlips = 0;
        foreach (var (call, n) in Recorded)
        {
            var (s, off) = PurchaseEvent.Address(call);
            m.AddCodeHook(o.Segment(s), off, mm =>
            {
                ushort retIp = mm.Mem.Read16(mm.Cpu.Ss, mm.Cpu.Sp), retCs = mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 2));
                if (retCs != seg1C68 || !FromPurchase(retIp)) return;
                var args = Enumerable.Range(0, n).Select(i => o.StackArgument(i)).Select(a => a == dgroup ? PurchaseEvent.DataSegment : (short)a);
                originalEvents.Add(new PurchaseEvent(call, [.. args]).ToString());
                if (call == PurchaseCall.Flip) originalFlips++;
            });
        }
        var run = new OriginalRun(o, seg1C68, AfterDecision);

        var core = new Dgroup(o.DataSegment()[..L.Size]);
        var random = new OriginalRandom(new RecordedClock([]), core.U32(L.RandomSeed));
        var portEvents = new List<string>();
        var output = SetUpOutput(o, core);
        var cost = new LogicCost();
        long portStart = output.Driver.Instructions;
        output.Retraces.Instructions = () => output.Driver.Instructions + cost.Instructions - portStart;
        var step = new RobotPurchaseStep(KeyboardOnlyDevices.Instance, e =>
        {
            portEvents.Add(e.ToString());
            long before = output.Driver.Instructions;
            if (ForScene(e, mutation) is PurchaseEvent given) output.Scene.Apply(given);
            PortEventCost?.Invoke(e, output.Driver.Instructions - before);
        }, ProgramStartDifferentialTests.Files, DropLogicCost ? null : cost);
        IWeekStepHandler handler = mutation == Mutation.DoubleFrame ? new DoubleTick(step, 300) : step;
        var machine = new PhaseMachine(core, random, new Dictionary<int, IWeekStepHandler> { [18] = handler }, nextStep: 18);
        var shoppers = script.Humans.Select(h => new Shopper(h)).ToList();
        var log = new List<string>();

        long frame = 0;
        IReadOnlyCollection<byte> held = [];
        var keysOfPass = new Dictionary<int, List<byte>>();
        output.Scene.NextFrame(held);
        machine.Advance(new PhaseTick(frame, held));
        int retraces = 0, sceneWaits = 0, pictures = 0;
        var distinct = new HashSet<ulong>();
        while (machine.Status == PhaseStatus.Waiting)
        {
            Assert.True(frame < MaxFrames, $"purchase did not end within {MaxFrames} frames; {string.Join("; ", log.TakeLast(10))}");
            Assert.True(run.RunToRetraceOrReturn(), $"port waits frame {frame}, the original returned (retrace {retraces})");
            string where = $"retrace {retraces} (port frame {frame}, pass {originalFlips})";
            run.Compare(core, random.Calls, where);
            Assert.True(originalEvents.Count == portEvents.Count,
                $"{where}: output calls original {originalEvents.Count}, port {portEvents.Count}; " + FirstDifference(originalEvents, portEvents));
            sceneWaits++;
            Assert.True(output.Retraces.Frames.Count == sceneWaits && output.Retraces.Frames[^1] == frame,
                $"{where}: the core waits its retrace {sceneWaits - 1}, the scene made {output.Retraces.Frames.Count} waits");
            ComparePicture(o, output, where);
            CompareList(o, output, where);
            pictures++;
            distinct.Add(PictureHash(o));
            retraces++;
            run.RunToRetraceEnd();
            run.CheckControls();
            // the scripted humans look at the original's state now and hold their keys until the next retrace ends
            var ds = new Dgroup(o.DataSegment()[..L.Size]);
            var keys = new List<byte>();
            foreach (var s in shoppers)
            {
                byte? k = s.Key(ds, originalFlips, log);
                if (k is byte key) keys.Add(key);
            }
            run.Hold(keys);
            frame++;
            held = run.Held();
            // counter-test: the port sees every key of the humans for one more pass (one press taken twice)
            keysOfPass[originalFlips] = keys;
            if (mutation == Mutation.HumanInputTwice && keysOfPass.TryGetValue(originalFlips - 1, out var before))
                held = [.. held.Union(before)];
            output.Retraces.CurrentFrame = frame;
            output.Scene.NextFrame(held);
            machine.Advance(new PhaseTick(frame, held));
        }
        Assert.False(run.RunToRetraceOrReturn(), $"the port returned after {retraces} retraces, the original waits another");
        run.CheckControls();
        run.Compare(core, random.Calls, $"return of 1C68:006B after {retraces} retraces");
        bool fights = (m.Cpu.Ax & 0xFF) != 0;
        Assert.True(step.Fights == fights, $"1C68:006B: original AL {m.Cpu.Ax & 0xFF}, port {step.Fights}");
        Assert.True(originalEvents.SequenceEqual(portEvents), "output calls differ: " + FirstDifference(originalEvents, portEvents));
        Assert.False(output.Scene.Presenting, "the scene still presents after the return");
        Assert.Equal(sceneWaits, output.Retraces.Frames.Count);
        ComparePicture(o, output, $"return of 1C68:006B after {retraces} retraces");
        CompareList(o, output, $"return of 1C68:006B after {retraces} retraces");
        pictures++;
        Assert.Equal(retraces, step.Retraces);
        Assert.Equal(0, step.Polls);
        var work = new List<(long, long)>();
        for (int i = 0; i < run.Work.Count; i++)
            work.Add((run.Work[i], output.Retraces.Charged[i] - (i == 0 ? 0 : output.Retraces.Charged[i - 1])));
        foreach (var s in shoppers)
        {
            Assert.True(s.AllWishesTried, $"player {s.Player}: the scripted human did not try all his wishes");
            Assert.True(core.U8(L.RobotShop + s.Player) == 0, $"player {s.Player}: the scripted human did not leave by the exit");
        }
        return new Result(retraces, step.Shop!.Passes, random.Calls, fights, portEvents, core.Bytes, log, pictures, distinct.Count)
            { Work = work };
    }

    private static string FirstDifference(List<string> a, List<string> b)
    {
        int i = 0;
        while (i < a.Count && i < b.Count && a[i] == b[i]) i++;
        string At(List<string> l) => string.Join(" ", l.Skip(Math.Max(0, i - 2)).Take(5));
        return $"first difference at call {i}: original … {At(a)} …; port … {At(b)} …";
    }

    /// <summary>Counter-test: the step processes frame <paramref name="at"/> twice (two of its frames in one tick).</summary>
    private sealed class DoubleTick(IWeekStepHandler inner, int at) : IWeekStepHandler
    {
        private int _ticks;

        public StepOutcome Begin(StepContext context) => inner.Begin(context);

        public StepOutcome Tick(StepContext context)
        {
            var outcome = inner.Tick(context);
            if (++_ticks == at && !outcome.Done) outcome = inner.Tick(context);
            return outcome;
        }
    }

    /// <summary>
    /// A scripted human (arrows, Ins) driven by the original's data segment: keys only on even passes of the shop loop (so each
    /// press is a new one: a human's delays are cleared on release). Walking, he steers to the middle of the counter of his
    /// current wish (from the counter ranges DS:0898/089D and edges DS:08B2/08B4) and enters it; at a counter he steps the item to
    /// the wish (right), and presses Ins once; at the wrong counter he leaves (down). After the last wish he enters the exit
    /// (counter with shop 0) and stays.
    /// </summary>
    private sealed class Shopper(Seat seat)
    {
        private readonly byte Right = seat.Letters ? (byte)0x2D : (byte)0x4D, Left = seat.Letters ? (byte)0x2C : (byte)0x4B,
            Up = seat.Letters ? (byte)0x10 : (byte)0x48, Down = seat.Letters ? (byte)0x1E : (byte)0x50, Fire = seat.Letters ? (byte)0x39 : (byte)0x52;
        private int _wish, _lefts;

        public int Player => seat.Player;

        public bool Done { get; private set; }

        public bool AllWishesTried => _wish == seat.Wishes.Length;

        private static int CounterOf(Dgroup d, int item)
        {
            for (int c = 0; c <= 4; c++)
                if (d.S8(K.ShopFirstItem + c) <= item && item <= d.S8(K.ShopLastItem + c) && d.U8(S.CounterShop + c) != 0) return c;
            throw new InvalidOperationException($"no counter sells item {item}");
        }

        private static int Exit(Dgroup d)
        {
            for (int c = 0; c <= 4; c++)
                if (d.U8(S.CounterShop + c) == 0) return c;
            throw new InvalidOperationException("no exit");
        }

        private int _pass = -1;
        private byte? _key;

        /// <summary>The key for this pass (decided once per pass, at the first retrace end after its flip).</summary>
        public byte? Key(Dgroup d, int pass, List<string> log)
        {
            if (pass == _pass) return _key;
            _pass = pass;
            _key = Decide(d, pass, log);
            return _key;
        }

        private byte? Decide(Dgroup d, int pass, List<string> log)
        {
            if (Done || pass % 2 == 1) return null;
            int p = seat.Player;
            byte mode = d.U8(L.RobotPhaseMode + p);
            if (pass % 100 == 0)
                log.Add($"pass {pass}: player {p} mode {mode:X2} x {d.S16(L.ObjectX + p * L.ObjectStride)} shop {d.U8(L.RobotShop + p)} " +
                        $"item {d.S8(L.RobotItem + p)} wish {_wish} done {d.S16(L.RobotPlayersDone)} step {d.S8(L.RobotStep + p)} " +
                        $"target {(_wish < seat.Wishes.Length ? CounterOf(d, seat.Wishes[_wish].Item) : Exit(d))} edges " +
                        string.Join(",", Enumerable.Range(0, 5).Select(c => $"{d.S16(K.ShopLeft + 4 * c)}-{d.S16(K.ShopRight + 4 * c)}/{d.U8(S.CounterShop + c)}")) +
                        $" delay {d.S32(L.MoveDelay + 4 * p)} last {_key}");
            bool shopping = _wish < seat.Wishes.Length;
            int target = shopping ? CounterOf(d, seat.Wishes[_wish].Item) : Exit(d);
            if (mode == 0x0B)
            {
                short x = d.S16(L.ObjectX + p * L.ObjectStride);
                short left = d.S16(K.ShopLeft + 4 * target), right = d.S16(K.ShopRight + 4 * target);
                int margin = right - left >= 16 ? 4 : 1; // decisions every second pass see x in steps of 4
                sbyte step = d.S8(L.RobotStep + p);
                if (x >= left + margin && x <= right - margin) return Up;
                if (x < left + margin) return step > 0 ? null : Right;
                return step < 0 ? null : Left;
            }
            if (mode != 0x0C) return null;
            int shop = d.U8(L.RobotShop + p);
            if (shop == 0 && !shopping)
            {
                Done = true;
                log.Add($"pass {pass}: player {p} done");
                return null;
            }
            if (d.U8(S.CounterShop + target) != shop) return Down;
            var wish = seat.Wishes[_wish];
            if (_lefts < wish.Left)
            {
                _lefts++;
                return Left;
            }
            if (d.S8(L.RobotItem + p) != wish.Item) return Right;
            log.Add($"pass {pass}: player {p} buys item {wish.Item}, budget {d.S32(L.RobotBudget + 4 * p)}, price {d.S32(L.RobotPrice + 4 * p)}");
            _wish++;
            _lefts = 0;
            return Fire;
        }
    }

    /// <summary>The original side: run to retraces and the return, keys, compare, controls read.</summary>
    private sealed class OriginalRun
    {
        private readonly OriginalProgram _o;
        private readonly ushort _retCs, _retIp, _retraceCs;
        private readonly List<(int Index, byte[] Keys)> _controlReads = [];
        private byte[] _keysGiven = new byte[KeyTable.Length];
        private int _retraceIndex = -1;

        public OriginalRun(OriginalProgram o, ushort retCs, ushort retIp)
        {
            _o = o;
            _retCs = retCs;
            _retIp = retIp;
            _retraceCs = o.Segment(SegRetrace);
            _workFrom = Own();
            o.Machine.AddCodeHook(o.Segment(Seg21FD), 0x01BA, _ => RandomCalls++);
            o.Machine.AddCodeHook(o.Segment(0x0E9E), 0x000E, _ => _controlReads.Add((_retraceIndex, Keys())));
        }

        public long RandomCalls { get; private set; }

        /// <summary>Work before every retrace wait: own instructions (no hardware interrupts) since the end of the one before.</summary>
        public List<long> Work { get; } = [];

        private long _workFrom;

        private long Own() => _o.Machine.Cpu.InstructionCount - _o.Machine.InterruptInstructions;

        private byte[] Keys() => _o.Machine.Mem.ReadBlock(_o.Dgroup, L.KeyState, KeyTable.Length);

        private bool At(ushort cs, ushort ip) => _o.Machine.Cpu.Cs == cs && _o.Machine.Cpu.IP == ip;

        /// <summary>Writes the key table of the original: <paramref name="keys"/> held, all others released.</summary>
        public void Hold(IReadOnlyCollection<byte> keys)
        {
            for (int sc = 0; sc < KeyTable.Length; sc++) _o.WriteByte((ushort)(L.KeyState + sc), (byte)(keys.Contains((byte)sc) ? 1 : 0));
        }

        /// <summary>Held keys for the next port frame: the original's key table now.</summary>
        public IReadOnlyCollection<byte> Held()
        {
            _keysGiven = Keys();
            return [.. Enumerable.Range(0, KeyTable.Length).Where(sc => _keysGiven[sc] != 0).Select(sc => (byte)sc)];
        }

        /// <summary>Runs the original to the next retrace entry (true) or the step's return (false).</summary>
        public bool RunToRetraceOrReturn()
        {
            var m = _o.Machine;
            m.Run(1);
            m.Run(4_000_000_000, mm => (mm.Cpu.Cs == _retCs && mm.Cpu.IP == _retIp) || (mm.Cpu.Cs == _retraceCs && mm.Cpu.IP == 0x00D3));
            Assert.False(m.Exited, "original exited");
            if (At(_retraceCs, 0x00D3))
            {
                Work.Add(Own() - _workFrom);
                _retraceIndex++;
                return true;
            }
            Assert.True(At(_retCs, _retIp), $"original stopped at {m.Cpu.Cs - _o.Segment(0):X4}:{m.Cpu.IP:X4}");
            return false;
        }

        /// <summary>Runs the original through the retrace wait it stands at (to 0D73:00F7).</summary>
        public void RunToRetraceEnd()
        {
            var m = _o.Machine;
            m.Run(4_000_000, mm => mm.Cpu.Cs == _retraceCs && mm.Cpu.IP == 0x00F7);
            Assert.True(At(_retraceCs, 0x00F7), "retrace wait did not end");
            _workFrom = Own();
        }

        /// <summary>Every control read of the original since the last check saw the keys the port got for that frame.</summary>
        public void CheckControls()
        {
            foreach (var (index, keys) in _controlReads)
                Assert.True(keys.AsSpan().SequenceEqual(_keysGiven),
                    $"keys changed between the end of retrace {index} and the control read of the original (script ambiguous)");
            _controlReads.Clear();
        }

        public void Compare(Dgroup core, long portRandomCalls, string where)
        {
            var expected = _o.DataSegment()[..L.Size];
            foreach (var (offset, length, _) in Owned) Array.Copy(core.Bytes, offset, expected, offset, length);
            if (!expected.AsSpan().SequenceEqual(core.Bytes))
            {
                var diffs = Enumerable.Range(0, expected.Length).Where(i => expected[i] != core.Bytes[i]).ToList();
                int first = diffs[0];
                Assert.Fail($"{where}: DS:{first:X4} original {expected[first]:X2}, port {core.Bytes[first]:X2}; " +
                            $"differing {string.Join(" ", diffs.Take(40).Select(i => i.ToString("X4")))}");
            }
            Assert.True(RandomCalls == portRandomCalls, $"{where}: original drew {RandomCalls} times, port {portRandomCalls}");
        }
    }
}
