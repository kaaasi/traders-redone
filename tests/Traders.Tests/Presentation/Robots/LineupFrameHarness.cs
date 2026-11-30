using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.Presentation.Robots;
using Traders.RefEmu;
using Traders.RefEmu.Machine;
using Traders.Tests.Ai;
using Traders.Tests.Field;
using Traders.Vga;
using Traders.Vga.Layers;
using A = Traders.Core.Ai.RobotLineupLayout;
using L = Traders.Core.State.DgroupLayout;
using X = Traders.Core.Robots.Lineup.LineupLayout;

namespace Traders.Tests.Presentation.Robots;

/// <summary>
/// The lineup 0535 frame by frame in a running game against the original (R10 lane aufstellung, part 3; finding
/// docs/routines/0535_000A_aufstellung.md). The default game (four computers) runs with the robot battle switched on (DS:411A
/// = 1 and the cycle DS:08EC = 2 in even, 1 in odd weeks at every entry of 1C68:000B, as <c>RobotLineupGame</c>) to the entries
/// of 0535:078A, 08ED and 000A in a robot week; the original runs from a snapshot there with live graphics and sound, keys reach
/// it as real keyboard interrupts. A frame of the original is one retrace wait (entry into 0D73:00D3). The port runs the
/// <see cref="LineupStep"/> of the entry in a <see cref="PhaseMachine"/> (as call 18 of the week), one <see cref="PhaseTick"/> per
/// frame, with the key table the original held at the end of the retrace before, and its output through
/// <see cref="LineupScene"/> (<see cref="LineupScene.NextFrame"/> before each frame). At the k-th retrace of the original the
/// port must wait its k-th frame (frame counter), the scene must make its k-th retrace wait in that frame; there the data
/// segment (outside <see cref="PlantingFrameHarness.Owned"/>), the number of random() calls, the four VRAM planes, the DAC and
/// the CRTC start are compared; at the return of the routine once more.
///
/// Human players (lineup only): their keys are chosen from the port's state at every retrace entry and given to the original
/// as make and break codes inside that retrace wait; they must be in the key table at its end (the port's next frame), so no
/// control read of the original lies between the change and that frame (checked as well).
/// </summary>
internal static class LineupFrameHarness
{
    private const ushort Seg0535 = 0x0535, SegRetrace = 0x0D73, Seg21FD = 0x21FD;

    public static readonly ushort[] EntryPoints = [0x078A, 0x08ED, 0x000A];

    /// <summary>Weeks whose snapshots are recorded (cycle 1 and 2).</summary>
    public static int[] Weeks => RobotLineupGame.SnapshotWeeks;

    private const long MaxFrames = 20_000;

    /// <summary>
    /// A run: the entry, the week of the snapshot, players made human (control type 4: arrows and Ins, 3: X, Z, Q, A and space;
    /// one value per player in <c>Humans</c>), bytes set in the data segment at the entry (both sides), the frames in which the
    /// humans press random keys before they head for the end (<c>Wander</c>) and the seed of those keys.
    /// </summary>
    public sealed record Script(ushort Entry, int Week, (int Player, byte Control)[] Humans, (int Offset, byte[] Bytes)[] Set,
        int Wander = 0, int Seed = 0);

    /// <summary>Result of a run (diagnostics and coverage).</summary>
    public sealed record Result(int Retraces, int PicturesCompared, int DistinctPictures, int CellsPlaced, int HumanKeyChanges);

    /// <summary>Counter-tests of the comparison: a mutation of the port's output or frames.</summary>
    public enum Mutation { None, SkipFlip, SkipObjects, PanelColour, ExtraFrame }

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

    /// <summary>The port's output: scene, driver, DAC, retrace waits, with the mutation applied.</summary>
    private sealed class PortOutput
    {
        public required LineupScene Scene { get; init; }
        public required ModeXDriver Driver { get; init; }
        public required VgaDac Dac { get; init; }
        public required FrameRetraces Retraces { get; init; }
        public Mutation Mutation { get; init; }
        public int Cells { get; private set; }

        public void Apply(LineupEvent e)
        {
            if (e.Kind == LineupEventKind.CellTile) Cells++;
            if (Mutation == Mutation.PanelColour && e.Kind == LineupEventKind.FillRect && e.Args[2] == 0x32)
            {
                var a = (short[])e.Args.Clone();
                a[4] = (short)(a[4] + 1);
                Scene.Apply(new LineupEvent(e.Kind, a));
                return;
            }
            Scene.Apply(e);
        }

        public void Apply(FieldEvent e)
        {
            switch (Mutation)
            {
                case Mutation.SkipFlip when e.Kind == FieldEventKind.FlipPages:
                    Scene.Apply(new FieldEvent(FieldEventKind.Delay, 2, 0)); // the flip's two retraces without the flip
                    return;
                case Mutation.SkipObjects when e.Kind == FieldEventKind.DrawObjects:
                    return;
            }
            Scene.Apply(e);
        }
    }

    /// <summary>A step that waits one frame more than the lineup's (counter-test of the frame counter).</summary>
    private sealed class ExtraFrameStep(IWeekStepHandler inner) : IWeekStepHandler
    {
        private bool _extra;

        public StepOutcome Begin(StepContext context)
        {
            _extra = false;
            return inner.Begin(context);
        }

        public StepOutcome Tick(StepContext context)
        {
            if (_extra) return StepOutcome.Finished();
            var r = inner.Tick(context);
            if (r.Done)
            {
                _extra = true;
                return StepOutcome.Running;
            }
            return r;
        }
    }

    private static PortOutput SetUpOutput(OriginalProgram o, Dgroup core, Mutation mutation)
    {
        var retraces = new FrameRetraces();
        var driver = FieldSceneHarness.DriverFrom(o);
        var dac = new VgaDac();
        o.Machine.Vga.Dac.CopyTo(dac.Registers, 0);
        var memory = o.Machine.Mem.ReadBlock(0, 0, 0x100000);
        var layers = new GraphicsLayers(driver, o.DataSegment(), dac, retraces)
            { DataSegment = o.Dgroup, OtherMemory = new LinearMemory(memory) };
        var scene = new LineupScene(layers, core);
        return new PortOutput { Scene = scene, Driver = driver, Dac = dac, Retraces = retraces, Mutation = mutation };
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

    private static ulong PictureHash(OriginalProgram o) =>
        MenuSceneHarness.Hash(o.Machine.Vga.Planes, o.Machine.Vga.Dac, o.Machine.Vga.StartAddress);

    private static LineupStep StepFor(ushort entry, LineupHost host) => entry switch
    {
        0x078A => LineupStep.StrengthPanels(host),
        0x08ED => LineupStep.PanelValues(host),
        0x000A => LineupStep.Lineup(host),
        _ => throw new ArgumentOutOfRangeException(nameof(entry)),
    };

    public static Result Run(Script script, Mutation mutation = Mutation.None)
    {
        var o = OriginalProgram.Resume(TestGameData.DosDir, RobotLineupGame.Snapshots.Value[(script.Week, script.Entry)]);
        var m = o.Machine;
        Assert.True(o.IsAt(Seg0535, script.Entry), $"snapshot not at 0535:{script.Entry:X4}");
        // the keys of a frame (break and make codes) must arrive within one retrace wait; the controller's 10 ms between two
        // scancodes would spread them over frames
        m.Keyboard.Spacing = 16;
        ushort retIp = m.Mem.Read16(m.Cpu.Ss, m.Cpu.Sp), retCs = m.Mem.Read16(m.Cpu.Ss, (ushort)(m.Cpu.Sp + 2));
        foreach (var (h, control) in script.Humans)
        {
            o.WriteByte((ushort)(L.IsComputer + h), 0);
            o.WriteByte((ushort)(ControlReader.ControlType + h), control);
        }
        foreach (var (at, bytes) in script.Set)
            for (int i = 0; i < bytes.Length; i++) o.WriteByte((ushort)(at + i), bytes[i]);

        var run = new OriginalRun(o, retCs, retIp);
        var core = new Dgroup(o.DataSegment()[..L.Size]);
        var random = new OriginalRandom(new RecordedClock([]), core.U32(L.RandomSeed));
        var output = SetUpOutput(o, core, mutation);
        var host = new LineupHost(output.Apply, output.Apply);
        var step = StepFor(script.Entry, host);
        IWeekStepHandler handler = mutation == Mutation.ExtraFrame ? new ExtraFrameStep(step) : step;
        var machine = new PhaseMachine(core, random, new Dictionary<int, IWeekStepHandler> { [18] = handler }, nextStep: 18);
        var keys = new HumanKeys(script, o);

        long frame = 0;
        var held = run.Held();
        output.Scene.NextFrame(held);
        machine.Advance(new PhaseTick(frame, held));
        int retraces = 0, sceneWaits = 0, pictures = 0;
        var distinct = new HashSet<ulong>();
        while (machine.Status == PhaseStatus.Waiting)
        {
            Assert.True(frame < MaxFrames, $"0535:{script.Entry:X4} did not end within {MaxFrames} frames: placing {core.U8(X.Placing)}, " +
                $"modes {string.Join(",", Enumerable.Range(0, 4).Select(p => core.U8(A.Mode + p)))}");
            Assert.True(run.RunToRetraceOrReturn(), $"port waits frame {frame}, the original returned (retrace {retraces})");
            run.CheckControls();
            string where = $"0535:{script.Entry:X4} week {script.Week} retrace {retraces} (port frame {frame})";
            run.Compare(core, random.Calls, where);
            sceneWaits++;
            Assert.True(output.Retraces.Frames.Count == sceneWaits && output.Retraces.Frames[^1] == frame,
                $"{where}: the core waits its retrace {sceneWaits - 1}, the scene made {output.Retraces.Frames.Count} waits (last in frame {(output.Retraces.Frames.Count > 0 ? output.Retraces.Frames[^1] : -1)})");
            ComparePicture(o, output, where);
            pictures++;
            distinct.Add(PictureHash(o));
            retraces++;
            if (!keys.Give(core, frame, where)) run.RunToRetraceEnd();
            frame++;
            output.Retraces.CurrentFrame = frame;
            held = run.Held();
            output.Scene.NextFrame(held);
            machine.Advance(new PhaseTick(frame, held));
        }
        Assert.Equal(0, step.Polls);
        Assert.False(run.RunToRetraceOrReturn(), $"the port returned after {retraces} retraces, the original waits another");
        run.CheckControls();
        Assert.True(machine.Status == PhaseStatus.Blocked && machine.NextStep == 19, $"phase machine {machine.Status} at {machine.NextStep}");
        string end = $"return of 0535:{script.Entry:X4} week {script.Week} after {retraces} retraces";
        run.Compare(core, random.Calls, end);
        Assert.False(output.Scene.Presenting, $"{end}: the scene still presents");
        Assert.Equal(sceneWaits, output.Retraces.Frames.Count);
        ComparePicture(o, output, end);
        pictures++;
        Assert.Equal(retraces, step.Retraces);
        return new Result(retraces, pictures, distinct.Count, output.Cells, keys.Changes);
    }

    /// <summary>
    /// The keys of the human players, chosen from the port's state at the entry of a retrace wait: random keys in the first
    /// <see cref="Script.Wander"/> frames, then to the start cell and fire (back to the menu), right to "done" and fire.
    /// Changes of the held keys go to the original as make and break codes at once, and the original runs inside the wait until
    /// its keyboard handler has put them into the key table, before the retrace's end (where the port's next frame reads it);
    /// where the wait holds interrupts off, after its end but before the next retrace wait or control read. Returns true in
    /// the second case (the original stands past the retrace's end).
    /// </summary>
    private sealed class HumanKeys(Script script, OriginalProgram o)
    {
        private readonly Random _r = new(script.Seed);
        private HashSet<byte> _held = [];

        public int Changes { get; private set; }

        public bool Give(Dgroup d, long frame, string where)
        {
            if (script.Humans.Length == 0) return false;
            var want = new HashSet<byte>();
            if ((frame & 3) < 2) // keys held for two frames, released for two (a control read per pass of two frames)
                foreach (var (p, control) in script.Humans)
                {
                    bool letters = control == 3;
                    byte right = letters ? (byte)0x2D : (byte)0x4D, left = letters ? (byte)0x2C : (byte)0x4B,
                        up = letters ? (byte)0x10 : (byte)0x48, down = letters ? (byte)0x1E : (byte)0x50, fire = letters ? (byte)0x39 : (byte)0x52;
                    if (frame < script.Wander)
                    {
                        if (_r.Next(3) == 0) continue;
                        byte[] pool = [right, left, up, down, fire, fire];
                        want.Add(pool[_r.Next(pool.Length)]);
                        continue;
                    }
                    byte mode = d.U8(A.Mode + p);
                    if (mode == X.ModeMenu)
                        want.Add(d.U8(X.Option + p) < X.OptionDone ? right : fire);
                    else if (mode == X.ModePlacing)
                    {
                        int px = d.S16(A.PointerX + 2 * p), py = d.S16(A.PointerY + 2 * p);
                        int sx = d.U8(A.StartX + p), sy = d.U8(A.StartY + p);
                        want.Add(px < sx ? right : px > sx ? left : py < sy ? down : py > sy ? up : fire);
                    }
                }
            if (want.SetEquals(_held)) return false;
            double t = o.Machine.Seconds, tick = 1.0 / Traders.RefEmu.Hardware.Pit.ClockHz;
            foreach (byte k in _held.Except(want))
                o.Machine.ScheduleScancode(t += tick, (byte)(k | 0x80));
            foreach (byte k in want.Except(_held))
                o.Machine.ScheduleScancode(t += tick, k);
            Changes++;
            var touched = _held.Union(want).ToArray();
            _held = want;
            bool Delivered(PcMachine mm) =>
                touched.All(k => (mm.Mem.Read8(o.Dgroup, (ushort)(L.KeyState + k)) != 0) == want.Contains(k));
            ushort retrace = o.Segment(SegRetrace), controls = o.Segment(0x0E9E);
            var m = o.Machine;
            m.Run(4_000_000, mm => Delivered(mm) || (mm.Cpu.Cs == retrace && mm.Cpu.IP == 0x00F7));
            if (Delivered(m)) return false;
            // interrupts held off in this wait: after its end, before the next retrace wait or control read
            Assert.True(m.Cpu.Cs == retrace && m.Cpu.IP == 0x00F7, $"{where}: retrace wait did not end");
            m.Run(1);
            m.Run(200_000, mm => Delivered(mm) || (mm.Cpu.Cs == retrace && mm.Cpu.IP == 0x00D3)
                || (mm.Cpu.Cs == controls && mm.Cpu.IP == 0x000E));
            Assert.True(Delivered(m),
                $"{where}: keys {string.Join(",", want)} not in the original's key table before its next retrace or control read");
            return true;
        }
    }

    /// <summary>The original side: run to retraces and the return, compare, controls read.</summary>
    private sealed class OriginalRun
    {
        private readonly OriginalProgram _o;
        private readonly ushort _retCs, _retIp, _retraceCs;
        private readonly List<(int Index, byte[] Keys)> _controlReads = [];
        private byte[] _keysGiven = [];
        private int _retraceIndex = -1;

        public OriginalRun(OriginalProgram o, ushort retCs, ushort retIp)
        {
            _o = o;
            _retCs = retCs;
            _retIp = retIp;
            _retraceCs = o.Segment(SegRetrace);
            o.Machine.AddCodeHook(o.Segment(Seg21FD), 0x01BA, _ => RandomCalls++);
            o.Machine.AddCodeHook(o.Segment(0x0E9E), 0x037A, _ => _controlReads.Add((_retraceIndex, Keys())));
        }

        public long RandomCalls { get; private set; }

        private byte[] Keys() => _o.Machine.Mem.ReadBlock(_o.Dgroup, L.KeyState, KeyTable.Length);

        private bool At(ushort cs, ushort ip) => _o.Machine.Cpu.Cs == cs && _o.Machine.Cpu.IP == ip;

        /// <summary>Held keys for the next port frame: the original's key table now.</summary>
        public IReadOnlyCollection<byte> Held()
        {
            _keysGiven = Keys();
            return [.. Enumerable.Range(0, KeyTable.Length).Where(sc => _keysGiven[sc] != 0).Select(sc => (byte)sc)];
        }

        /// <summary>Runs the original to the next retrace entry (true) or the return of the routine (false).</summary>
        public bool RunToRetraceOrReturn()
        {
            var m = _o.Machine;
            m.Run(1);
            m.Run(4_000_000_000, mm => (mm.Cpu.Cs == _retCs && mm.Cpu.IP == _retIp) || (mm.Cpu.Cs == _retraceCs && mm.Cpu.IP == 0x00D3));
            Assert.False(m.Exited, "original exited");
            if (At(_retraceCs, 0x00D3))
            {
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
            foreach (var (offset, length, _) in PlantingFrameHarness.Owned) Array.Copy(core.Bytes, offset, expected, offset, length);
            if (!expected.AsSpan().SequenceEqual(core.Bytes))
            {
                var diffs = Enumerable.Range(0, expected.Length).Where(i => expected[i] != core.Bytes[i]).ToList();
                int first = diffs[0];
                Assert.Fail($"{where}: DS:{first:X4} original {expected[first]:X2}, port {core.Bytes[first]:X2}; " +
                            $"differing {string.Join(" ", diffs.Take(40).Select(i => $"{i:X4}={expected[i]:X2}/{core.Bytes[i]:X2}"))}");
            }
            Assert.True(RandomCalls == portRandomCalls, $"{where}: original drew {RandomCalls} times, port {portRandomCalls}");
        }
    }
}
