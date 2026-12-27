using Traders.App.Deviations;
using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.Presentation.Robots.Combat;
using Traders.RefEmu;
using Traders.Tests.Field;
using Traders.Tests.Presentation;
using Traders.Vga;
using Traders.Vga.Layers;
using H = Traders.Tests.Robots.Phase.RobotPhaseFrameHarness;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Frames;

/// <summary>
/// The battle 0EDE:0009 and its follow-up 0535:06CE of call 18 in lockstep with the RefEmu, frame by frame, with the random call
/// sites the original reached (lane kampfbild, #360; finding docs/routines/0EDE_0009_kampf.md). The original starts at the entry
/// of 0EDE:0009 of a running default game (<see cref="H.BattleEntry"/>); bytes of a <see cref="Case"/> are set there on both
/// sides (seats made human, robots, oracle states), then the port runs <see cref="BattleStep"/> as call 18 of a
/// <see cref="PhaseMachine"/>, one <see cref="PhaseTick"/> per frame of the original (a retrace wait, entry into 0D73:00D3). At
/// every retrace the port must wait its frame; there the data segment outside <see cref="H.Owned"/>, the random state DS:10D2,
/// the number of random() calls and the frame counter of the step are compared, and with <see cref="Case.Picture"/> the picture
/// of <see cref="CombatScene"/> (four VRAM planes, DAC, CRTC start) on output layers taken from the original at the entry. The
/// run ends at the return of the far call 0535:06CE (1C68:0069), where the port's step must finish in the same frame. Keys come
/// from <see cref="Pilot"/>s that read the original's data segment at the end of a retrace (the port's is the same) and are
/// written into the original's key table there; the port gets the same keys for its next frame. Expected values come only from
/// the RefEmu; nothing derived from T.EXE is written to disk (AGENTS.md 2.1).
/// </summary>
internal static class BattleFrameHarness
{
    private const ushort Seg0EDE = 0x0EDE, Seg1C68 = 0x1C68, Seg21FD = 0x21FD, SegRetrace = 0x0D73;
    private const int KeyTableLength = 0x80;
    private const int MaxFrames = 20_000;
    private const ushort PauseKey = (ushort)(L.KeyState + 0x19);

    /// <summary>The 14 random() call sites of the R11 battle routines (review R11 Gesamt, #360), segment:offset of the far call.</summary>
    public static readonly string[] Sites =
    [
        "150F:00CC", "150F:00DA", "150F:0D27", "150F:1242", "150F:1250", "150F:184C", "150F:198C", // AI 004C, 0C7E, 11E9, 1774, 18F1
        "0EDE:1712", // move 16D2
        "0EDE:2006", "0EDE:2058", "1E7E:0E29", // helpers 1FC3 (two), 1E7E:0E21
        "0EDE:1B99", "0EDE:1BF3", "0EDE:1C0B", // explosion 1B83
    ];

    /// <summary>Keys of a human seat for the next frame: from the original's data segment at the end of the frame and its number.</summary>
    public interface IPilot
    {
        IEnumerable<byte> Keys(Dgroup d, int battleFrame);
    }

    /// <summary>
    /// Counter-tests: the original's two draws at 0EDE:1BF3 and 1C0B used the other way round (oracle side), or a port whose
    /// pause 21FD:0245 does nothing (host of the port).
    /// </summary>
    public enum Mutation { None, SwapExplosionDraws, NoPause }

    /// <summary>
    /// A battle: game and week (the original at the entry of 0EDE:0009), seats made human with their control type, bytes set at
    /// the entry (both sides), the human pilots, oracle states given to both sides at the end of a frame, Esc from a frame on,
    /// the picture comparison, a counter-test and code addresses of the original whose entries are counted (diagnostics).
    /// <c>EndKey</c> (#517): the port gets K for that many frames from <c>EscAt</c> on, through the host's <see cref="EndBattleKey"/>, where the original
    /// gets Esc; the key table DS:3D47 is then not compared. <c>AtEnd</c> gets the original's data segment at the entry and at the return.
    /// </summary>
    public sealed record Case(H.Game Game, int Week, (int Seat, byte Control)[] Humans, (int Offset, byte[] Bytes)[] Set,
        IPilot[] Pilots, (int Frame, int Offset, byte[] Bytes)[]? Inject = null, int? EscAt = null, bool Picture = true,
        Mutation Mutate = Mutation.None, string[]? Watch = null, int EndKey = 0,
        Action<Dgroup, Dgroup>? AtEnd = null);

    /// <summary>
    /// What a run saw: retraces and busy-loop frames, random calls in all and by call site of the original with the first frame
    /// of each, pictures compared (distinct), the loop condition last to become zero (or Esc) and the counted entries.
    /// </summary>
    public sealed record Result(int Retraces, int Polls, long Draws, Dictionary<string, int> BySite, Dictionary<string, int> FirstFrame,
        int Pictures, int Distinct, string EndedBy, Dictionary<string, int> Watched);

    public static Result Run(Case c)
    {
        var o = OriginalProgram.Resume(TestGameData.DosDir, H.BattleEntry(c.Game, c.Week));
        var m = o.Machine;
        Assert.True(o.IsAt(Seg0EDE, 0x0009), "snapshot not at 0EDE:0009");
        foreach (var (seat, control) in c.Humans)
        {
            o.WriteByte((ushort)(ControlReader.IsComputer + seat), 0);
            o.WriteByte((ushort)(ControlReader.ControlType + seat), control);
        }
        foreach (var (at, bytes) in c.Set)
            for (int i = 0; i < bytes.Length; i++) o.WriteByte((ushort)(at + i), bytes[i]);

        ushort retraceCs = o.Segment(SegRetrace), endCs = o.Segment(Seg1C68), baseSeg = o.Segment(0);
        long draws = 0;
        var bySite = new Dictionary<string, int>();
        var firstAt = new Dictionary<string, int>();
        int retraces = -1, polls = 0;
        m.AddCodeHook(o.Segment(Seg21FD), 0x01BA, mm =>
        {
            draws++;
            ushort ip = mm.Mem.Read16(mm.Cpu.Ss, mm.Cpu.Sp), cs = mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 2));
            string site = $"{cs - baseSeg:X4}:{ip - 5:X4}";
            bySite[site] = bySite.GetValueOrDefault(site) + 1;
            firstAt.TryAdd(site, retraces + 1 + polls);
        });
        var watched = new Dictionary<string, int>();
        foreach (string w in c.Watch ?? [])
        {
            ushort seg = Convert.ToUInt16(w[..4], 16), off = Convert.ToUInt16(w[5..], 16);
            watched[w] = 0;
            m.AddCodeHook(o.Segment(seg), off, _ => watched[w]++);
        }
        if (c.Mutate == Mutation.SwapExplosionDraws)
        {
            // the y draw (1BF3) is already added to the pushed y when the x draw (1C0B) returns: exchange both uses
            short first = 0;
            ushort seg = o.Segment(Seg0EDE);
            m.AddCodeHook(seg, 0x1BF8, mm => first = (short)mm.Cpu.Ax);
            m.AddCodeHook(seg, 0x1C10, mm =>
            {
                short second = (short)mm.Cpu.Ax;
                ushort at = (ushort)(mm.Cpu.Sp + 2);
                mm.Mem.Write16(mm.Cpu.Ss, at, (ushort)(mm.Mem.Read16(mm.Cpu.Ss, at) - first + second));
                mm.Cpu.Ax = (ushort)first;
            });
        }

        bool At(ushort cs, ushort ip) => m.Cpu.Cs == cs && m.Cpu.IP == ip;
        bool AtEnd() => At(endCs, 0x0069);
        // the original to its next frame (true): a retrace entry, or a pass of a busy loop of the pause 21FD:0245 that loops
        // again (P as it is now); or to the return of 0535:06CE (false)
        ushort pauseCs = o.Segment(Seg21FD);
        bool inPoll = false;
        bool PollLoops(Traders.RefEmu.Machine.PcMachine mm) => mm.Cpu.Cs == pauseCs && mm.Cpu.IP switch
        {
            0x0251 or 0x0263 => mm.Mem.Read8(o.Dgroup, PauseKey) != 0,
            0x025A => mm.Mem.Read8(o.Dgroup, PauseKey) == 0,
            _ => false,
        };
        bool RunOriginal()
        {
            m.Run(1);
            m.Run(4_000_000_000, mm => (mm.Cpu.Cs == retraceCs && mm.Cpu.IP == 0x00D3) || (mm.Cpu.Cs == endCs && mm.Cpu.IP == 0x0069)
                                      || PollLoops(mm));
            Assert.False(m.Exited, "original exited");
            inPoll = false;
            if (At(retraceCs, 0x00D3))
            {
                retraces++;
                return true;
            }
            if (PollLoops(m))
            {
                polls++;
                inPoll = true;
                return true;
            }
            Assert.True(AtEnd(), $"original stopped at {m.Cpu.Cs - baseSeg:X4}:{m.Cpu.IP:X4}");
            return false;
        }
        void RunToRetraceEnd()
        {
            m.Run(4_000_000, mm => mm.Cpu.Cs == retraceCs && mm.Cpu.IP == 0x00F7);
            Assert.True(At(retraceCs, 0x00F7), "retrace wait did not end");
        }

        var core = new Dgroup(o.DataSegment()[..L.Size]);
        var entry = new Dgroup(o.DataSegment()[..L.Size]);
        var random = new OriginalRandom(new RecordedClock([]), core.U32(L.RandomSeed));
        void Compare(string where)
        {
            var expected = o.DataSegment()[..L.Size];
            foreach (var (offset, length, _) in H.Owned) Array.Copy(core.Bytes, offset, expected, offset, length);
            if (c.EndKey > 0) Array.Copy(core.Bytes, L.KeyState, expected, L.KeyState, KeyTableLength);
            if (!expected.AsSpan().SequenceEqual(core.Bytes))
            {
                var diffs = Enumerable.Range(0, expected.Length).Where(i => expected[i] != core.Bytes[i]).ToList();
                int first = diffs[0];
                Assert.Fail($"{where}: DS:{first:X4} original {expected[first]:X2}, port {core.Bytes[first]:X2}; " +
                            $"differing {string.Join(" ", diffs.Take(40).Select(i => i.ToString("X4")))}");
            }
            Assert.True(random.Seed == BitConverter.ToUInt32(o.DataSegment(), L.RandomSeed), $"{where}: random state differs");
            Assert.True(draws == random.Calls, $"{where}: original drew {draws} times, port {random.Calls}");
        }

        var picture = c.Picture ? new Picture(o, core) : null;
        var end = c.EndKey > 0 ? new EndBattleKey() : null;
        var host = new Host(picture, c.Mutate == Mutation.NoPause, end);
        var step = new BattleStep(host);
        var machine = new PhaseMachine(core, random, new Dictionary<int, IWeekStepHandler> { [WeekSteps.RobotCall] = step },
            nextStep: WeekSteps.RobotCall);

        long frame = 0;
        IReadOnlyCollection<byte> held = [];
        var lastNonZero = new Dictionary<string, long>(); // loop conditions of 0EDE:0009 (and Esc): last frame not zero
        void Advance()
        {
            if (picture is not null)
            {
                picture.Retraces.CurrentFrame = frame;
                if (frame > 0) picture.Scene.NextFrame(held);
            }
            machine.Advance(new PhaseTick(frame, held));
            end?.Done(core, machine.Status == PhaseStatus.Waiting);
            if (core.U8(L.BattleAlive) != 0) lastNonZero["3488"] = frame;
            if (core.U8(L.BattleFlags) != 0) lastNonZero["37C7"] = frame;
            if (core.U8(L.RocketsInFlight) != 0) lastNonZero["2C3E"] = frame;
            if (core.U8(L.BattleEscKey) != 0) lastNonZero.TryAdd("3D48", frame);
        }

        bool waits = RunOriginal();
        Advance();
        while (machine.Status == PhaseStatus.Waiting)
        {
            Assert.True(frame < MaxFrames, $"the battle did not end within {MaxFrames} frames");
            string where = $"retrace {retraces}, poll {polls} (port frame {frame})";
            Assert.True(waits, $"{where}: the port waits a frame, the original returned from 0535:06CE");
            Assert.True(step.Retraces == retraces + 1 && step.Polls == polls,
                $"{where}: the port waited {step.Retraces} retraces and {step.Polls} polls, the original {retraces + 1} and {polls}");
            Compare(where);
            picture?.Compare(o, where, retraces + 1, poll: inPoll);
            if (!inPoll) RunToRetraceEnd();
            var ds = new Dgroup(o.DataSegment()[..L.Size]);
            int battleFrame = (int)frame;
            var keys = c.Pilots.SelectMany(p => p.Keys(ds, battleFrame)).ToHashSet();
            if (c.EscAt is int esc && battleFrame >= esc) keys.Add(0x01);
            for (int sc = 0; sc < KeyTableLength; sc++) o.WriteByte((ushort)(L.KeyState + sc), (byte)(keys.Contains((byte)sc) ? 1 : 0));
            foreach (var (at, offset, bytes) in c.Inject ?? [])
                if (at == battleFrame)
                    for (int i = 0; i < bytes.Length; i++)
                    {
                        o.WriteByte((ushort)(offset + i), bytes[i]);
                        core.Set(offset + i, bytes[i]);
                    }
            if (end is not null)
            {
                keys.Remove(0x01);
                if (c.EscAt is int from && battleFrame >= from && battleFrame < from + c.EndKey) keys.Add(EndBattleKey.Key);
                end.See(keys);
                held = [.. end.Keys(keys)];
            }
            else held = [.. keys];
            frame++;
            waits = RunOriginal();
            Advance();
        }
        Assert.False(waits, $"end after {retraces + 1} retraces: the port finished, the original waits another frame");
        Assert.True(AtEnd(), "the port finished, the original did not return from 0535:06CE");
        Assert.Equal(PhaseStatus.Blocked, machine.Status); // call 19 has no handler here
        Compare($"return of 0535:06CE after {retraces + 1} retraces");
        Assert.True(step.Retraces == retraces + 1 && step.Polls == polls, "frames at the end");
        c.AtEnd?.Invoke(entry, new Dgroup(o.DataSegment()[..L.Size]));
        if (picture is not null)
        {
            Assert.False(picture.Scene.Presenting, "the scene still presents");
            picture.Compare(o, "return of 0535:06CE", retraces + 1, end: true);
        }
        string endedBy = lastNonZero.Count == 0 ? "-" : lastNonZero.ContainsKey("3D48") ? "3D48"
            : string.Join("+", lastNonZero.Where(k => k.Value == lastNonZero.Values.Max()).Select(k => k.Key).Order());
        return new Result(retraces + 1, polls, draws, bySite, firstAt, picture?.Pictures ?? 0, picture?.Distinct.Count ?? 0, endedBy,
            watched);
    }

    /// <summary>Host of the port's battle: the scene's requests, the controls, and the pause 21FD:0245 (or none, counter-test).</summary>
    private sealed class Host(Picture? picture, bool noPause, EndBattleKey? end) : ICombatHost
    {
        private readonly CombatHost _inner = new(e => picture?.Scene.Apply(e), e => picture?.Scene.Apply(e), e => picture?.Scene.Apply(e));

        public void Emit(CombatEvent e) => _inner.Emit(e);

        public void Emit(FieldEvent e)
        {
            if (e.Kind == FieldEventKind.LastFrame) end?.LoopEnded(); // as ProgramHost
            _inner.Emit(e);
        }

        public void Emit(LineupEvent e) => _inner.Emit(e);

        public void ComputerTurn(Dgroup d, short x, short y) => _inner.ComputerTurn(d, x, y);

        public void ReadControls(Dgroup d) => _inner.ReadControls(d);

        public IEnumerable<FieldWait> PauseCheck(Dgroup d) => noPause ? [] : _inner.PauseCheck(d);
    }

    /// <summary>
    /// The port's battle scene on graphics layers set up from the original's VRAM, DAC, data segment and memory at the entry of
    /// 0EDE:0009; compared at every retrace (the scene's last retrace wait must lie in the port's frame).
    /// </summary>
    private sealed class Picture
    {
        private readonly ModeXDriver _driver;
        private readonly VgaDac _dac = new();

        public Picture(OriginalProgram o, Dgroup core)
        {
            _driver = FieldSceneHarness.DriverFrom(o);
            o.Machine.Vga.Dac.CopyTo(_dac.Registers, 0);
            var memory = o.Machine.Mem.ReadBlock(0, 0, 0x100000);
            var layers = new GraphicsLayers(_driver, o.DataSegment(), _dac, Retraces)
                { DataSegment = o.Dgroup, OtherMemory = new LinearMemory(memory) };
            Scene = new CombatScene(layers, core);
        }

        public FrameRetraces Retraces { get; } = new();

        public CombatScene Scene { get; }

        public int Pictures { get; private set; }

        public HashSet<ulong> Distinct { get; } = [];

        public void Compare(OriginalProgram o, string where, int waits, bool end = false, bool poll = false)
        {
            // at a retrace the scene's last wait lies in the port's frame; at the return in the frame before; in a busy loop of the
            // pause earlier
            long last = end ? Retraces.CurrentFrame - 1 : Retraces.CurrentFrame;
            Assert.True(Retraces.Frames.Count == waits && (waits == 0 || poll || Retraces.Frames[^1] == last),
                $"{where}: the original waited {waits} retraces, the scene {Retraces.Frames.Count} " +
                $"(last in frame {(Retraces.Frames.Count > 0 ? Retraces.Frames[^1] : -1)})");
            var vga = o.Machine.Vga;
            Assert.True(vga.StartAddress == _driver.DisplayStart,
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
            int d = vga.Dac.AsSpan().CommonPrefixLength(_dac.Registers);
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
}
