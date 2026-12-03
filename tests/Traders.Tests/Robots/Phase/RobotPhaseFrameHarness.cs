using Traders.Core;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Field;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Lineup;
using Traders.Presentation.Robots.Combat;
using Traders.Tests.Field;
using Traders.Tests.Presentation;
using Traders.Vga;
using Traders.Vga.Layers;
using Traders.Core.Robots.Phase;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.RefEmu.Machine;
using Traders.Tests.Robots.Purchase;
using Traders.Tests.Startup;
using K = Traders.Core.Ai.RobotPurchaseLayout;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Robots.Purchase.RobotShopLayout;
using A = Traders.Core.Ai.RobotLineupLayout;
using X = Traders.Core.Robots.Lineup.LineupLayout;

namespace Traders.Tests.Robots.Phase;

/// <summary>
/// Call 18, the robot phase 1C68:000B, frame by frame in a running game against the original (lane roboter part 2; finding
/// docs/routines/1C68_000B_roboterphase.md). The default game (four computers) runs in the RefEmu with ROBOT BATTLE on
/// (DS:411A = 1) and the cycle DS:08EC of the <see cref="Game"/>, with every robot phase in full (purchase, field, lineup and
/// battle of the original), and is captured at the entry of 1C68:000B in every week (see <see cref="Games"/>). A run resumes
/// such a snapshot with live graphics and sound; seats made human (control 4) walk straight to the exit of the shop
/// (<see cref="ExitWalker"/>, keys written into the original's key table at the end of a retrace, the port gets the same table
/// for its next frame). The port runs <see cref="RobotPhaseStep"/> as call 18 of a <see cref="PhaseMachine"/>, one
/// <see cref="PhaseTick"/> per frame of the original (a retrace wait, entry into 0D73:00D3). At every retrace the port must wait
/// its frame; the data segment outside <see cref="Owned"/>, the number of random() calls and the frame counter of the step are
/// compared there; at the entry of every part (the far calls at 1C68:0027 … 005F) the port must begin the same part at the same
/// frame counter. The run ends at the return of 1C68:000B into the week loop (nobody fights, or the battle from the oracle) or
/// at the entry of the battle 0EDE:0009, where the port without a rest must have halted (machine blocked) with the same data
/// segment. With <see cref="Script.Battle"/> the rest of the call (0EDE:0009 and 0535:06CE) is the oracle's: at its begin the
/// data segment is compared once more, then the original runs to the return and the core takes over its data segment.
/// Expected values come only from the RefEmu; nothing derived from T.EXE is written to disk (AGENTS.md 2.1).
/// </summary>
internal static class RobotPhaseFrameHarness
{
    private const ushort Seg1C68 = 0x1C68, SegRetrace = 0x0D73, Seg21FD = 0x21FD, Seg0EDE = 0x0EDE, Seg16D6 = 0x16D6;

    /// <summary>The random call of the purchase AI in 16D6:0067 (R10K-1, #314).</summary>
    private const ushort Draw0067 = 0x0196;

    /// <summary>Data segment bytes of the output layers and the interrupt handlers (those of the purchase's harness).</summary>
    public static readonly (int Offset, int Length, string Owner)[] Owned = RobotShopFrameHarness.Owned;

    private const long MaxFrames = 40_000;

    /// <summary>The far calls of 1C68:000B: call site (IP in 1C68) of each part.</summary>
    private static readonly (ushort Site, RobotPhasePart Part)[] Sites =
    [
        (0x0027, RobotPhasePart.Purchase), (0x003B, RobotPhasePart.FadeOut), (0x0041, RobotPhasePart.Field),
        (0x0046, RobotPhasePart.Preparation), (0x004B, RobotPhasePart.LineupMarks), (0x0050, RobotPhasePart.StrengthPanels),
        (0x0055, RobotPhasePart.PanelValues), (0x005A, RobotPhasePart.Lineup), (0x005F, RobotPhasePart.Battle),
    ];

    /// <summary>A game: the robot cycle DS:08EC set at the start of week 0 (the battle switch DS:411A = 1).</summary>
    public sealed record Game(byte Cycle);

    public static readonly Game Cycle1 = new(1);
    public static readonly Game Cycle2 = new(2);

    /// <summary>The default game with ROBOT BATTLE on, every robot phase in full, snapshots at the entry of 1C68:000B per week.</summary>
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
            lock (run)
            {
                while (!run.Taken.ContainsKey(week))
                {
                    var p = run.Program.Value;
                    Assert.True(p.RunToRoutine(Seg1C68, 0x000B, 3600), $"1C68:000B not reached (week {p.Week})");
                    Assert.True(p.Week <= week, $"call 18 of week {week} not in this game (now week {p.Week})");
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
            return p;
        }
    }

    /// <summary>The original stopped at the entry of the battle 0EDE:0009 of call 18 in <paramref name="week"/> (lane kampf).</summary>
    public static MachineSnapshot BattleEntry(Game game, int week)
    {
        var p = OriginalProgram.Resume(TestGameData.DosDir, Games.At(game, week));
        Assert.True(p.RunToRoutine(Seg0EDE, 0x0009, 600), $"0EDE:0009 not reached in week {week}");
        return p.Snapshot();
    }

    /// <summary>The original's data segment at the entry of 1C68:000B in <paramref name="week"/>.</summary>
    public static byte[] EntryState(Game game, int week) =>
        OriginalProgram.Resume(TestGameData.DosDir, Games.At(game, week)).DataSegment()[..L.Size];

    /// <summary>
    /// A run: game and week (snapshot at the entry of 1C68:000B), human seats (control 4, straight to the exit), bytes set at
    /// the entry (both sides), the battle from the oracle (else the port halts before it) and a counter-test; with the port's
    /// battle (lane kampf) how the humans fight, the picture of the battle with a counter-test of the scene, and bytes given to
    /// both sides at the end of a retrace of the battle (frames counted from the begin of the part Battle).
    /// </summary>
    public sealed record Script(Game Game, int Week, int[] Humans, (int Offset, byte[] Bytes)[] Set, bool Battle = false,
        Mutation Mutation = Mutation.None, bool PortBattle = false, Fighter? Fight = null, bool Picture = false,
        PictureMutation Drop = PictureMutation.None, (int BattleFrame, int Offset, byte[] Bytes)[]? Inject = null);

    /// <summary>Counter-tests of the battle scene: a kind of the port's battle requests left out (lane kampf part 2).</summary>
    public enum PictureMutation { None, Commands, Hits, Cells, PaletteStep, BothPages }

    /// <summary>
    /// How the human seats play the battle (lane kampf): <paramref name="Frames"/> frames after the battle's first pass the
    /// human leaves (up while waiting) – before that he enters with fire and drives with keys drawn from
    /// <paramref name="Seed"/> (held four frames each); Esc is held from frame <paramref name="EscAt"/> of the battle on
    /// (null: never), which ends the loop without a frame. Without <paramref name="Drive"/> the robot stands still in the field;
    /// in the windows <paramref name="FireHolds"/> (battle frames from, length) fire is held without a break in the field: about
    /// 25 to 49 passes fire a rocket, 50 and more leave the field on the start cell or start the field action elsewhere
    /// (0EDE:0548). A <paramref name="Route"/> is played from the human's first frame in the field: each key (0: none) held
    /// without a break for its frames, then the other rules.
    /// </summary>
    public sealed record Fighter(int Frames, int Seed, int? EscAt = null, bool Drive = true, (int From, int Length)[]? FireHolds = null,
        (byte Key, int Frames)[]? Route = null);

    /// <summary>Counter-tests of the port: one frame processed twice.</summary>
    public enum Mutation { None, DoubleFrame }

    /// <summary>What a run saw (diagnostics and coverage).</summary>
    public sealed record Result(int Retraces, bool ReturnedAtOnce, bool? Fights, bool Halted, bool Returned,
        List<(RobotPhasePart Part, int Frame)> Parts, long RandomCalls, int Draws0067, int Compared, BattleSeen? Seen = null);

    /// <summary>
    /// What the ported battle did (lane kampf part 2): pictures compared, distinct pictures, the battle's own requests by kind,
    /// palette steps of the flash 1D7E, field animation steps 1E7E:0BCA, the last values of the loop conditions and the passes.
    /// </summary>
    public sealed record BattleSeen(int Pictures, int Distinct, Dictionary<CombatEventKind, int> Requests, int Passes,
        string EndedBy, int FlashFrames = 0, int RocketFrames = 0, int AnimationFrames = 0, List<string>? Notes = null);

    public static Result Run(Script script)
    {
        var o = OriginalProgram.Resume(TestGameData.DosDir, Games.At(script.Game, script.Week));
        var m = o.Machine;
        Assert.True(o.IsAt(Seg1C68, 0x000B), "snapshot not at 1C68:000B");
        foreach (int seat in script.Humans)
        {
            o.WriteByte((ushort)(ControlReader.IsComputer + seat), 0);
            o.WriteByte((ushort)(ControlReader.ControlType + seat), 4);
        }
        foreach (var (at, bytes) in script.Set)
            for (int i = 0; i < bytes.Length; i++) o.WriteByte((ushort)(at + i), bytes[i]);

        ushort seg1C68 = o.Segment(Seg1C68), retraceCs = o.Segment(SegRetrace), battleCs = o.Segment(Seg0EDE);
        ushort retIp = m.Mem.Read16(m.Cpu.Ss, m.Cpu.Sp), retCs = m.Mem.Read16(m.Cpu.Ss, (ushort)(m.Cpu.Sp + 2));
        int retraces = -1; // index of the retrace the original stands at
        long randomCalls = 0;
        int draws0067 = 0, flips = 0;
        var originalParts = new List<(RobotPhasePart Part, int Frame)>();
        foreach (var (site, part) in Sites)
            m.AddCodeHook(seg1C68, site, _ => originalParts.Add((part, retraces + 1)));
        m.AddCodeHook(o.Segment(Seg21FD), 0x01BA, _ => randomCalls++);
        m.AddCodeHook(o.Segment(Seg16D6), Draw0067, _ => draws0067++);
        m.AddCodeHook(o.Segment(Seg21FD), 0x051F, mm =>
        {
            if (mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 2)) == seg1C68) flips++;
        });

        bool At(ushort cs, ushort ip) => m.Cpu.Cs == cs && m.Cpu.IP == ip;
        bool AtBattle() => At(battleCs, 0x0009);
        bool AtReturn() => At(retCs, retIp);
        // runs the original to its next retrace entry (true), or to the battle entry or the return (false)
        bool RunOriginal()
        {
            m.Run(1);
            m.Run(4_000_000_000, mm => (mm.Cpu.Cs == retraceCs && mm.Cpu.IP == 0x00D3)
                                      || (!script.PortBattle && mm.Cpu.Cs == battleCs && mm.Cpu.IP == 0x0009)
                                      || (mm.Cpu.Cs == retCs && mm.Cpu.IP == retIp));
            Assert.False(m.Exited, "original exited");
            if (At(retraceCs, 0x00D3))
            {
                retraces++;
                return true;
            }
            Assert.True(AtBattle() || AtReturn(), $"original stopped at {m.Cpu.Cs - o.Segment(0):X4}:{m.Cpu.IP:X4}");
            return false;
        }
        void RunToRetraceEnd()
        {
            m.Run(4_000_000, mm => mm.Cpu.Cs == retraceCs && mm.Cpu.IP == 0x00F7);
            Assert.True(At(retraceCs, 0x00F7), "retrace wait did not end");
        }

        var core = new Dgroup(o.DataSegment()[..L.Size]);
        var random = new OriginalRandom(new RecordedClock([]), core.U32(L.RandomSeed));
        int compared = 0;
        long oracleDraws = 0; // draws of the battle from the oracle (not the port's)
        void Compare(string where)
        {
            var expected = o.DataSegment()[..L.Size];
            foreach (var (offset, length, _) in Owned) Array.Copy(core.Bytes, offset, expected, offset, length);
            if (!expected.AsSpan().SequenceEqual(core.Bytes))
            {
                var diffs = Enumerable.Range(0, expected.Length).Where(i => expected[i] != core.Bytes[i]).ToList();
                int first = diffs[0];
                Assert.Fail($"{where}: DS:{first:X4} original {expected[first]:X2}, port {core.Bytes[first]:X2}; " +
                            $"differing {string.Join(" ", diffs.Take(40).Select(i => i.ToString("X4")))}");
            }
            // DS:10D2 is stored back by the machine after the frame; the generator itself is compared
            Assert.True(random.Seed == BitConverter.ToUInt32(o.DataSegment(), L.RandomSeed), $"{where}: random state differs");
            Assert.True(randomCalls - oracleDraws == random.Calls, $"{where}: original drew {randomCalls - oracleDraws} times, port {random.Calls}");
            compared++;
        }

        // the battle scene (Script.Picture): set up from the original's output layers at the entry of 0EDE:0009
        CombatPicture? picture = null;
        int captureRetraces = 0;
        if (script.PortBattle && script.Picture)
            m.AddCodeHook(battleCs, 0x0009, _ =>
            {
                Assert.True(picture is null, "a second battle in call 18");
                picture = new CombatPicture(o, core, script.Drop);
                captureRetraces = retraces + 1;
            });
        void ComparePicture(string where, long frame, bool end = false)
        {
            if (picture is null || !picture.Begun) return;
            int waits = retraces + 1 - captureRetraces;
            // at a retrace the scene's last wait lies in the port's frame; at the return in the frame before (no retrace since)
            long last = end ? frame - 1 : frame;
            Assert.True(picture.Retraces.Frames.Count == waits && (waits == 0 || picture.Retraces.Frames[^1] == last),
                $"{where}: the original waited {waits} retraces in the battle, the scene {picture.Retraces.Frames.Count} " +
                $"(last in frame {(picture.Retraces.Frames.Count > 0 ? picture.Retraces.Frames[^1] : -1)})");
            picture.Compare(o, where);
        }

        bool battleBegun = false;
        var battle = script.Battle ? new OracleBattle(() =>
        {
            Assert.True(AtBattle(), "the port begins the battle, the original is not at 0EDE:0009");
            core.Set(L.RandomSeed, random.Seed); // the machine stores it back only after the frame
            Compare($"entry of 0EDE:0009 after {retraces + 1} retraces (port)");
            battleBegun = true;
            // the rest of the call in the original (battle, follow-up), then its data segment for the core
            long before = randomCalls;
            m.Run(1);
            m.Run(60_000_000_000, _ => AtReturn());
            oracleDraws += randomCalls - before;
            Assert.True(AtReturn(), "the original did not return from 1C68:000B after the battle");
            o.DataSegment().AsSpan(0, L.Size).CopyTo(core.Bytes);
            random.Seed = core.U32(L.RandomSeed);
        }) : null;

        IWeekStepHandler? rest = battle;
        if (script.PortBattle)
            rest = new BattleStep(script.Picture
                ? new CombatHost(e => Scene().Apply(e), e => Scene().Apply(e), e => Scene().Apply(e))
                : new CombatHost(null, null));
        CombatPicture Scene() => picture?.Begin() ?? throw new Xunit.Sdk.XunitException("the port draws the battle, the original is not in it");
        var step = new RobotPhaseStep(KeyboardOnlyDevices.Instance, RobotPhaseOutputs.None, ProgramStartDifferentialTests.Files, rest);
        IWeekStepHandler handler = script.Mutation == Mutation.DoubleFrame ? new DoubleTick(step, 200) : step;
        var machine = new PhaseMachine(core, random, new Dictionary<int, IWeekStepHandler> { [WeekSteps.RobotCall] = handler },
            nextStep: WeekSteps.RobotCall);
        var walkers = script.Humans.Select(h => new ExitWalker(h, script.Fight)).ToList();
        int battleFrame = -1; // frames since the battle's first pass (port's step in the part Battle)

        long frame = 0;
        IReadOnlyCollection<byte> held = [];
        var lastNonZero = new Dictionary<string, long>(); // the loop conditions of 0EDE:0009 (and Esc): last frame not zero
        var notes = new List<string>();
        string lastNote = "";
        HashSet<long> flashes = [], rocketFrames = [], animFrames = [];
        bool waits = RunOriginal();
        Advance();
        while (machine.Status == PhaseStatus.Waiting)
        {
            Assert.True(frame < MaxFrames, $"call 18 did not end within {MaxFrames} frames (part {step.Parts[^1].Part}, humans done " +
                $"{string.Join(",", walkers.Select(w => w.Done))}, modes {string.Join(",", Enumerable.Range(0, 4).Select(i => core.U8(L.RobotPhaseMode + i).ToString("X2")))}, " +
                $"fights {string.Join(",", Enumerable.Range(0, 4).Select(i => core.U8(L.RobotFights + i)))})");
            string where = $"retrace {retraces} (port frame {frame}, part {step.Parts[^1].Part})";
            Assert.True(waits, $"{where}: the port waits a frame, the original {(AtBattle() ? "is at the battle" : "returned")}");
            Assert.True(step.Frames == retraces + 1, $"{where}: frame counter of the port {step.Frames}, retraces {retraces + 1}");
            Compare(where);
            ComparePicture(where, frame);
            RunToRetraceEnd();
            var ds = new Dgroup(o.DataSegment()[..L.Size]);
            if (step.Parts.Count > 0 && step.Parts[^1].Part == RobotPhasePart.Battle) battleFrame++;
            var keys = walkers.Select(w => w.Key(ds, flips, frame, battleFrame)).OfType<byte>().ToList();
            if (script.Fight?.EscAt is int esc && battleFrame >= esc) keys.Add(Esc);
            for (int sc = 0; sc < KeyTable.Length; sc++) o.WriteByte((ushort)(L.KeyState + sc), (byte)(keys.Contains((byte)sc) ? 1 : 0));
            // an oracle state given to both sides at the end of a retrace of the battle (Script.Inject)
            foreach (var (at, offset, bytes) in script.Inject ?? [])
                if (at == battleFrame)
                    for (int i = 0; i < bytes.Length; i++)
                    {
                        o.WriteByte((ushort)(offset + i), bytes[i]);
                        core.Set(offset + i, bytes[i]);
                    }
            held = keys;
            frame++;
            waits = RunOriginal();
            Advance();
        }

        // the frame of the battle from the oracle runs the original's whole battle
        void Advance()
        {
            if (picture is not null)
            {
                picture.Retraces.CurrentFrame = frame;
                if (picture.Begun) picture.Scene.NextFrame(held);
            }
            PortTimeLimit.Run(() => machine.Advance(new PhaseTick(frame, held)), $"call 18, frame {frame}",
                script.Battle ? TimeSpan.FromMinutes(15) : null);
            if (script.PortBattle && step.Parts.Count > 0 && step.Parts[^1].Part == RobotPhasePart.Battle)
            {
                if (core.U8(L.BattleAlive) != 0) lastNonZero["3488"] = frame;
                if (core.U8(L.BattleFlags) != 0) lastNonZero["37C7"] = frame;
                if (core.U8(L.RocketsInFlight) != 0) lastNonZero["2C3E"] = frame;
                if (core.U8(L.BattleEscKey) != 0) lastNonZero.TryAdd("3D48", frame);
                // what happened in the battle: modes of the seats, rockets in flight, flags, field animation
                string now = $"modes {string.Join("", Enumerable.Range(0, 4).Select(i => core.U8(L.RobotPhaseMode + i).ToString("X2")))} " +
                             $"alive {core.U8(L.BattleAlive):X} flags {core.U8(L.BattleFlags)} rockets {core.U8(L.RocketsInFlight)} " +
                             $"anim {core.S16(L.FieldAnimFrames)}";
                if (now != lastNote)
                {
                    if (notes.Count < 60) notes.Add($"f{frame}: {now}");
                    lastNote = now;
                }
                if ((core.U8(L.BattleFlags) & 2) != 0) flashes.Add(frame);
                if (core.U8(L.RocketsInFlight) != 0) rocketFrames.Add(frame);
                if (core.S16(L.FieldAnimFrames) != 0) animFrames.Add(frame);
            }
        }

        string end = $"end after {retraces + 1} retraces";
        Assert.False(waits, $"{end}: the port {(step.Halted ? "halted" : "returned")}, the original waits another retrace");
        if (step.Halted)
        {
            Assert.True(AtBattle(), $"{end}: the port halted before the battle, the original is not at 0EDE:0009");
            Assert.Equal(PhaseStatus.Blocked, machine.Status);
            Assert.Contains(machine.Events, e => e is { Kind: PhaseEventKind.StepPending, Step: WeekSteps.RobotCall, Value: 1 });
            Compare($"{end}: entry of 0EDE:0009");
        }
        else
        {
            Assert.True(AtReturn(), $"{end}: the port returned, the original is at the battle");
            Assert.Equal(script.Battle && step.Fights == true, battleBegun);
            Compare($"{end}: return of 1C68:000B");
            if (picture is { Begun: true })
            {
                Assert.False(picture.Scene.Presenting, $"{end}: the scene still presents");
                ComparePicture($"{end}: return of 1C68:000B", frame, end: true);
            }
        }
        Assert.Equal(step.Frames, retraces + 1);
        Assert.True(originalParts.SequenceEqual(step.Parts),
            $"parts original [{string.Join(", ", originalParts)}], port [{string.Join(", ", step.Parts)}]");
        // the last one to enter the exit ends the shop loop before he sees himself there
        foreach (var w in walkers)
            Assert.True(w.Done || step.Parts.Count == 0 || core.U8(L.RobotShop + w.Player) == 0, $"player {w.Player}: did not leave by the exit");
        string endedBy = lastNonZero.Count == 0 ? "-" : lastNonZero.ContainsKey("3D48") ? "3D48"
            : string.Join("+", lastNonZero.Where(k => k.Value == lastNonZero.Values.Max()).Select(k => k.Key).Order());
        BattleSeen? seen = !script.PortBattle ? null
            : new(picture?.Pictures ?? 0, picture?.Distinct.Count ?? 0, picture?.Requests ?? [],
                core.S16(L.BattleCountdown) is var c && c > 0 ? 0x2711 - c : 0, endedBy, flashes.Count, rocketFrames.Count, animFrames.Count,
                notes);
        return new Result(retraces + 1, step.Parts.Count == 0, step.Fights, step.Halted, !step.Halted, [.. step.Parts], random.Calls,
            draws0067, compared, seen);
    }

    /// <summary>
    /// The port's battle scene (lane kampf part 2): <see cref="CombatScene"/> on graphics layers set up from the original's
    /// VRAM, DAC, data segment and memory at the entry of 0EDE:0009; the comparison of VRAM planes, DAC and CRTC start at a
    /// retrace (<see cref="LineupFrameHarness"/>'s picture state); a mutation leaves out one kind of the battle's requests.
    /// </summary>
    private sealed class CombatPicture
    {
        private readonly OriginalProgram _o;
        private readonly Dgroup _core;
        private readonly PictureMutation _drop;
        private CombatScene? _scene;
        private ModeXDriver? _driver;
        private VgaDac? _dac;

        public CombatPicture(OriginalProgram o, Dgroup core, PictureMutation drop)
        {
            _o = o;
            _core = core;
            _drop = drop;
            // the layers are taken now, at the entry of 0EDE:0009, and used from the port's first request on
            _driver = FieldSceneHarness.DriverFrom(o);
            _dac = new VgaDac();
            o.Machine.Vga.Dac.CopyTo(_dac.Registers, 0);
            var memory = o.Machine.Mem.ReadBlock(0, 0, 0x100000);
            var layers = new GraphicsLayers(_driver, o.DataSegment(), _dac, Retraces)
                { DataSegment = o.Dgroup, OtherMemory = new LinearMemory(memory) };
            _scene = new CombatScene(layers, core);
        }

        public FrameRetraces Retraces { get; } = new();

        public bool Begun { get; private set; }

        public CombatScene Scene => _scene!;

        public int Pictures { get; private set; }

        public HashSet<ulong> Distinct { get; } = [];

        public Dictionary<CombatEventKind, int> Requests { get; } = [];

        public CombatPicture Begin()
        {
            Begun = true;
            return this;
        }

        public void Apply(CombatEvent e)
        {
            Requests[e.Kind] = Requests.GetValueOrDefault(e.Kind) + 1;
            switch (_drop)
            {
                case PictureMutation.Commands when e.Kind == CombatEventKind.Commands:
                case PictureMutation.Hits when e.Kind == CombatEventKind.Hits:
                case PictureMutation.Cells when e.Kind == CombatEventKind.Cells:
                    return;
                case PictureMutation.PaletteStep when e.Kind == CombatEventKind.PaletteStep:
                    Scene.Apply(new FieldEvent(FieldEventKind.Delay, 1, 0)); // its retrace without the palette
                    return;
            }
            Scene.Apply(e);
        }

        public void Apply(FieldEvent e)
        {
            if (_drop == PictureMutation.BothPages && e.Kind == FieldEventKind.ListOnBothPages)
            {
                Scene.Apply(new FieldEvent(FieldEventKind.Delay, 2, 0)); // the flip's two retraces without list and flip
                return;
            }
            Scene.Apply(e);
        }

        public void Apply(LineupEvent e) => Scene.Apply(e);

        /// <summary>Picture state: VRAM planes, DAC, CRTC start (first difference named).</summary>
        public void Compare(OriginalProgram o, string where)
        {
            var vga = o.Machine.Vga;
            Assert.True(vga.StartAddress == _driver!.DisplayStart,
                $"{where}: display start original {vga.StartAddress:X4}, port {_driver.DisplayStart:X4}");
            for (int pl = 0; pl < 4; pl++)
            {
                var a = vga.Planes[pl].AsSpan();
                var b = _driver.Vram.Planes[pl].AsSpan();
                int k = a.CommonPrefixLength(b);
                if (k < a.Length)
                    Assert.Fail($"{where}: plane {pl} offset {k:X4} (page {k / 0x4000}, x {(k % 0x4000) % 80 * 4 + pl}, y {k % 0x4000 / 80}) " +
                                $"original {a[k]:X2} port {b[k]:X2}");
            }
            int d = vga.Dac.AsSpan().CommonPrefixLength(_dac!.Registers);
            if (d < _dac.Registers.Length)
                Assert.Fail($"{where}: DAC colour {d / 3} component {d % 3} original {vga.Dac[d]:X2} port {_dac.Registers[d]:X2}");
            Pictures++;
            Distinct.Add(MenuSceneHarness.Hash(vga.Planes, vga.Dac, vga.StartAddress));
        }
    }

    /// <summary>Retrace wait of the port's layers: notes the port frame of every wait.</summary>
    private sealed class FrameRetraces : IRetraceWait
    {
        public long CurrentFrame { get; set; }

        public List<long> Frames { get; } = [];

        public void WaitForRetrace() => Frames.Add(CurrentFrame);
    }

    /// <summary>Real-mode memory as a flat copy (texts outside DS).</summary>
    private sealed class LinearMemory(byte[] memory) : IFarMemory
    {
        public byte Read(ushort segment, ushort offset) => memory[((segment << 4) + offset) & 0xFFFFF];

        public void Write(ushort segment, ushort offset, byte value) => memory[((segment << 4) + offset) & 0xFFFFF] = value;
    }

    /// <summary>The battle 0EDE:0009 and 0535:06CE from the oracle: one action at the begin, finished in the same frame.</summary>
    private sealed class OracleBattle(Action run) : IWeekStepHandler
    {
        public StepOutcome Begin(StepContext context)
        {
            run();
            return StepOutcome.Finished();
        }

        public StepOutcome Tick(StepContext context) => throw new InvalidOperationException("the oracle's battle ends at once");
    }

    /// <summary>Counter-test: the step processes frame <paramref name="at"/> twice (two of its frames in one tick).</summary>
    private sealed class DoubleTick(IWeekStepHandler inner, int at) : IHaltingWeekStepHandler
    {
        private int _ticks;

        public bool Halted => inner is IHaltingWeekStepHandler { Halted: true };

        public StepOutcome Begin(StepContext context) => inner.Begin(context);

        public StepOutcome Tick(StepContext context)
        {
            var outcome = inner.Tick(context);
            if (++_ticks == at && !outcome.Done && !Halted) outcome = inner.Tick(context);
            return outcome;
        }
    }

    /// <summary>
    /// A human (control 4: arrows, Ins) who buys nothing: walking (mode 0Bh) he steers to the exit counter (shop number 0, table
    /// DS:0E85, edges DS:08B2/08B4) and presses up inside it; at another counter (mode 0Ch) he leaves it (down); keys only on
    /// even passes of the shop loop, so each press is a new one. In the lineup (as LineupFrameHarness's human after wandering)
    /// he moves the pointer to his start cell and fires (back to the menu, mode 0Dh), steps right to "done" and fires; keys held
    /// for two frames, released for two.
    /// </summary>
    private const byte Esc = 0x01;

    internal sealed class ExitWalker(int player, Fighter? fight)
    {
        private const byte Right = 0x4D, Left = 0x4B, Up = 0x48, Down = 0x50, Fire = 0x52;
        private static readonly byte?[] Drive = [Up, Up, Left, Right, Fire, Down, null];

        public int Player => player;

        public bool Done { get; private set; }

        private int? _entered; // battle frame of the first frame in the field (Fighter.Route)

        public byte? Key(Dgroup d, int pass, long frame, int battleFrame)
        {
            byte mode = d.U8(L.RobotPhaseMode + player);
            if (mode is 0x0F or 0x10 && battleFrame >= 0)
            {
                if (fight is null) return null;
                if (mode == 0x10 && fight.FireHolds is { } holds && holds.Any(h => battleFrame >= h.From && battleFrame < h.From + h.Length))
                    return Fire;
                if (mode == 0x10 && fight.Route is { } route)
                {
                    _entered ??= battleFrame;
                    int t = battleFrame - _entered.Value;
                    foreach (var (key, length) in route)
                    {
                        if (t < length) return key == 0 ? null : key;
                        t -= length;
                    }
                }
                if ((frame & 3) >= 2) return null;
                if (mode == 0x0F) return battleFrame < fight.Frames ? Fire : Up;
                if (!fight.Drive) return null;
                int slot = battleFrame / 4;
                return Drive[new Random(fight.Seed * 7919 + player * 104729 + slot).Next(Drive.Length)];
            }
            if (mode is X.ModeMenu or X.ModePlacing)
            {
                if ((frame & 3) >= 2) return null;
                if (mode == X.ModeMenu) return d.U8(X.Option + player) < X.OptionDone ? Right : Fire;
                int px = d.S16(A.PointerX + 2 * player), py = d.S16(A.PointerY + 2 * player);
                int sx = d.U8(A.StartX + player), sy = d.U8(A.StartY + player);
                return px < sx ? Right : px > sx ? Left : py < sy ? Down : py > sy ? Up : Fire;
            }
            if (Done || pass % 2 == 1) return null;
            int exit = Enumerable.Range(0, 5).First(c => d.U8(S.CounterShop + c) == 0);
            if (mode == 0x0C)
            {
                if (d.U8(L.RobotShop + player) == 0)
                {
                    Done = true;
                    return null;
                }
                return Down;
            }
            if (mode != 0x0B) return null;
            short x = d.S16(L.ObjectX + player * L.ObjectStride);
            short left = d.S16(K.ShopLeft + 4 * exit), right = d.S16(K.ShopRight + 4 * exit);
            int margin = right - left >= 16 ? 4 : 1;
            sbyte stepX = d.S8(L.RobotStep + player);
            if (x >= left + margin && x <= right - margin) return Up;
            if (x < left + margin) return stepX > 0 ? null : Right;
            return stepX < 0 ? null : Left;
        }
    }
}
