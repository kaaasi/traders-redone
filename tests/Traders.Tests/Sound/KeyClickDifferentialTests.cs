using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.Startup;
using Traders.Core.State;
using Traders.Core.Stations;
using Traders.RefEmu;
using Traders.RefEmu.Machine;
using Traders.Tests.App;
using Traders.Tests.Harvest;
using Traders.Tests.Phases;
using Traders.Tests.Startup;
using Traders.Tests.Stations;
using Xunit.Abstractions;

namespace Traders.Tests.Sound;

/// <summary>
/// The key click 21A7:0054(1, 16h) of the typewriter 0A69:01AD as an event of the core (#262) in the stations phase 1B03:0009
/// (call 11) and in the notice of the second field round 0609:0204, retrace by retrace against the original in a running game
/// (default game, four computers). The original runs the routine with its live output and a test driver behind int 64h that
/// answers function 12h (218B:013A) with a chosen state; every call of 21A7:0054 is recorded with the number of retrace waits
/// 0D73:00D3 before it, and at every retrace the data segment and the sound commands issued so far. The port runs the same
/// routine on the original's data segment, its sound events on the program's sound control (<see cref="SoundRequests"/>,
/// <see cref="ProgramSound"/>) as in the program. Equal are: number, order, arguments and frame of the calls, the commands
/// (int 64h, effect machine, PC speaker, timer callback) and the data segment at every retrace, DS:10A5 (music flag) and
/// DS:10D2 (random state) included. Every call has exactly one point in the computing time (<see cref="LogicCost.SoundIssued"/>),
/// marked before its event.
/// </summary>
public sealed class KeyClickDifferentialTests(ITestOutputHelper output)
{
    /// <summary>Segment of the test driver: free address space of the emulated machine (option ROM area, not used by the game).</summary>
    private const ushort DriverSegment = 0xD800;

    private const int ContestWeek = 2;

    /// <summary>The sound state at the entry, on both sides: DS:10A7, DS:0910, DS:10A5, and BL of function 12h.</summary>
    /// <param name="On">DS:10A7: sound on.</param>
    /// <param name="Device">DS:0910: 1 AdLib, else the PC speaker.</param>
    /// <param name="Music">DS:10A5: music started and not stopped yet.</param>
    /// <param name="Playing">What the driver answers.</param>
    /// <param name="AtText">
    /// DS:10A5 is not set at the entry but at the first typed text, so that a key click is the first sound that meets the music
    /// (in the stations phase other effects come before the first click).
    /// </param>
    private sealed record SoundState(ushort On, ushort Device, ushort Music, byte Playing, bool AtText = false);

    /// <summary>A call of 21A7:0054: retrace waits of the routine before it, its arguments.</summary>
    private sealed record Call(int Retrace, short A, short B)
    {
        public bool Click => (A, B) == (1, 0x16);
    }

    /// <summary>One side: the calls, and per retrace wait (the last entry: the return) the data segment and the number of commands.</summary>
    private sealed record Side(List<Call> Calls, List<(byte[] Ds, int Commands)> States, List<SoundCommand> Commands);

    private static readonly Lazy<(MachineSnapshot[] Stations, MachineSnapshot Notice)> Entries = new(() =>
    {
        var p = OriginalProgram.Resume(TestGameData.DosDir, Field.FieldSceneHarness.AtWeek.Value);
        var stations = new MachineSnapshot[2];
        for (int week = 0; week < stations.Length; week++)
        {
            Assert.True(p.RunToRoutine(0x1B03, 0x0009, 600), $"1B03:0009 not reached in week {week}");
            Assert.Equal(week, p.Week);
            stations[week] = p.Snapshot();
            p.Machine.Run(1);
        }
        while (p.Week < ContestWeek)
        {
            p.Machine.Run(1);
            Assert.True(p.RunToRoutine(0x1F63, 0x0B03, 900), "1F63:0B03 not reached");
        }
        // the field prize for player 1 (as FatMikeFrameDifferentialTests): the contest goes on with the second field round 0609:0080
        for (int q = 0; q < 4; q++)
        {
            p.WriteWord((ushort)(DgroupLayout.Stock + 6 + 8 * q), (ushort)(q == 1 ? 200 : 30 + q));
            p.WriteByte((ushort)(DgroupLayout.FatMikeFlag + q), 0);
        }
        Assert.True(p.RunToRoutine(0x0609, 0x0204, 300), "0609:0204 of the second round not reached");
        Assert.Equal(1, p.ReadByte(Planting.NoTime));
        return (stations, p.Snapshot());
    });

    private static OriginalProgram Prepare(MachineSnapshot at, SoundState s)
    {
        var p = OriginalProgram.Resume(TestGameData.DosDir, at);
        var m = p.Machine;
        // cmp ax,12h / jnz +2 / mov bl,state / iret
        m.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(DriverSegment, 0), [0x3D, 0x12, 0x00, 0x75, 0x02, 0xB3, s.Playing, 0xCF]);
        m.Mem.Write16(0, 0x64 * 4, 0);
        m.Mem.Write16(0, 0x64 * 4 + 2, DriverSegment);
        m.AddCodeHook(DriverSegment, 0, mm => // as the RefEmu's own driver stub logs it, for OriginalSoundRecorder
            mm.LogEvent(EventKind.Sound, $"int 64 AX={mm.Cpu.Ax:X4} BX={mm.Cpu.Bx:X4} CX={mm.Cpu.Cx:X4} DX={mm.Cpu.Dx:X4}"));
        p.WriteWord(SoundControl.SoundOn, s.On);
        p.WriteWord(SoundControl.SoundDevice, s.Device);
        p.WriteWord(SoundControl.MusicPlaying, s.AtText ? (ushort)0 : s.Music);
        if (s.AtText)
        {
            bool set = false;
            foreach (ushort entry in new ushort[] { 0x0243, 0x0288 })
                m.AddCodeHook(p.Segment(0x0A69), entry, _ =>
                {
                    if (!set) p.WriteWord(SoundControl.MusicPlaying, s.Music);
                    set = true;
                });
        }
        p.WriteWord(SoundControl.DriverReady, 1);
        return p;
    }

    /// <summary>Runs the original from the routine's entry to its return; <paramref name="clock"/> gets what random(0) read.</summary>
    private static Side Original(OriginalProgram p, List<int> clock)
    {
        var m = p.Machine;
        int logged = m.Log.Events.Count(e => e.Kind == EventKind.Sound); // of the game before the snapshot, if it keeps them
        var recorder = new OriginalSoundRecorder(p);
        ushort retIp = m.Mem.Read16(m.Cpu.Ss, m.Cpu.Sp), retCs = m.Mem.Read16(m.Cpu.Ss, (ushort)(m.Cpu.Sp + 2));
        ushort retrace = p.Segment(0x0D73);
        var calls = new List<Call>();
        var states = new List<(byte[], int)>();
        m.AddCodeHook(p.Segment(0x21A7), 0x0054, _ => calls.Add(new Call(states.Count, (short)p.StackArgument(0), (short)p.StackArgument(1))));
        m.AddCodeHook(p.Segment(0x21FD), 0x01CE, mm => clock.Add(mm.Cpu.Ax | (mm.Cpu.Dx << 16)));
        while (true)
        {
            m.Run(1);
            m.Run(4_000_000_000, mm => (mm.Cpu.Cs == retrace && mm.Cpu.IP == 0x00D3) || (mm.Cpu.Cs == retCs && mm.Cpu.IP == retIp));
            Assert.False(m.Exited, "original exited");
            states.Add((p.DataSegment()[..DgroupLayout.Size], recorder.Commands().Count - logged));
            if (m.Cpu.Cs != retrace) return new Side(calls, states, recorder.Commands()[logged..]);
        }
    }

    /// <summary>The port's side while it runs: sound events with their frame, commands, points in the computing time.</summary>
    private sealed class PortSide
    {
        private int _points;

        public PortSide(OriginalProgram p, SoundState s)
        {
            Core = new Dgroup(p.DataSegment()[..DgroupLayout.Size]);
            Host = new StubSoundHost { Playing = s.Playing };
            Sound = new ProgramSound(Core, Host);
            Cost = new LogicCost { SoundIssued = () => _points++ };
        }

        public Dgroup Core { get; }

        public StubSoundHost Host { get; }

        public ProgramSound Sound { get; }

        public LogicCost Cost { get; }

        public List<Call> Calls { get; } = [];

        public List<(byte[] Ds, int Commands)> States { get; } = [];

        /// <summary>A sound event of the core: its point in the computing time has just been marked, one per event.</summary>
        public void Request(short a, short b)
        {
            Calls.Add(new Call(States.Count, a, b));
            Assert.True(_points == Calls.Count, $"sound call {Calls.Count - 1} in frame {States.Count}: {_points} points in the computing time");
        }

        /// <summary>The end of a frame (a retrace wait or the return).</summary>
        public void EndFrame()
        {
            Sound.Flush();
            States.Add(((byte[])Core.Bytes.Clone(), Host.Executed.Count));
        }

        public Side Result() => new(Calls, States, Host.Executed);

        public void AssertPoints() => Assert.True(_points == Calls.Count, $"{_points} points in the computing time for {Calls.Count} sound calls");
    }

    /// <summary>Bytes of the output layers and of the interrupt handlers (not the core's).</summary>
    private static readonly bool[] Owned = OwnedBytes();

    private static bool[] OwnedBytes()
    {
        var owned = new bool[DgroupLayout.Size];
        var ranges = StationsLockstep.OutputOwned.Concat(HarvestFrameHarness.Owned).Select(r => (r.Offset, r.Length))
            .Concat(RefEmuWeekOracle.InterruptOwned);
        foreach (var (offset, length) in ranges) Array.Fill(owned, true, offset, length);
        foreach (int at in new[] { SoundControl.MusicPlaying, SoundControl.SoundOn, SoundControl.DriverReady, DgroupLayout.RandomSeed })
            Assert.False(owned[at], $"DS:{at:X4} is not compared");
        return owned;
    }

    private void AssertSame(string what, Side original, Side port)
    {
        output.WriteLine($"{what}: {original.States.Count - 1} retraces, {original.Calls.Count} calls of 21A7:0054, " +
            $"{original.Calls.Count(c => c.Click)} key clicks, {original.Commands.Count} commands, " +
            $"DS:10A5 {BitConverter.ToUInt16(original.States[^1].Ds, SoundControl.MusicPlaying)} at the end");
        for (int i = 0; i < Math.Max(original.Calls.Count, port.Calls.Count); i++)
        {
            var (a, b) = (original.Calls.ElementAtOrDefault(i), port.Calls.ElementAtOrDefault(i));
            Assert.True(a == b, $"{what}: call {i} of 21A7:0054: original {a}, port {b}");
        }
        Assert.Equal(original.States.Count, port.States.Count);
        for (int k = 0; k < original.States.Count; k++)
        {
            var (a, b) = (original.States[k], port.States[k]);
            Assert.True(a.Commands == b.Commands, $"{what}: retrace {k}: {a.Commands} sound commands in the original, {b.Commands} in the port");
            for (int i = 0; i < DgroupLayout.Size; i++)
                if (a.Ds[i] != b.Ds[i] && !Owned[i]) Assert.Fail($"{what}: retrace {k}: DS:{i:X4} original {a.Ds[i]:X2}, port {b.Ds[i]:X2}");
        }
        Assert.Equal(original.Commands, port.Commands);
    }

    /// <summary>What the scenario must show, read from the original: clicks, and with music the stop before the first effect.</summary>
    private static void AssertScenario(Side original, SoundState s, int clicks)
    {
        Assert.True(original.Calls.Count(c => c.Click) >= clicks, $"only {original.Calls.Count(c => c.Click)} key clicks");
        Assert.Equal(s is { Music: 1, Playing: 0 } ? 1 : 0, BitConverter.ToUInt16(original.States[^1].Ds, SoundControl.MusicPlaying));
        Assert.Equal(s is { Music: 1, Playing: 1 } ? 1 : 0, original.Commands.Count(c => c is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Stop }));
        var kind = s.Device == 1 ? SoundCommandKind.Effect : SoundCommandKind.SpeakerEffect;
        Assert.Equal(s.On == 1 ? original.Calls.Count : 0, original.Commands.Count(c => c.Kind == kind));
    }

    /// <summary>
    /// The stations phase from the week loop's call in weeks 0 and 1. The scene is left out: which characters of a number text are
    /// blank (2295:0001) the core knows itself. Counter-checks (local, both tests): no event for the click, a click for blanks
    /// too, a click one retrace later → all red; the numbers not kept by the core → the stations red (call 40, 7 retraces early).
    /// </summary>
    // [DIFFERENTIAL] 0A69:01AD – key clicks of the typed texts in the stations phase
    // [DIFFERENTIAL] 21A7:0054 – calls of the stations phase by frame, with music playing, sound off and PC speaker
    [GameDataTheory]
    [InlineData(0, 1, 1, 0, 0)]
    [InlineData(1, 1, 1, 0, 0)]
    [InlineData(0, 0, 1, 0, 0)]
    [InlineData(0, 1, 2, 0, 0)]
    [InlineData(0, 1, 1, 1, 1)]
    [InlineData(0, 1, 1, 1, 0)]
    [InlineData(0, 0, 1, 1, 1)]
    [InlineData(0, 1, 1, 1, 1, true)]
    public void Stations_click_in_the_frames_of_the_original(int week, int on, int device, int music, int playing, bool atText = false)
    {
        var s = new SoundState((ushort)on, (ushort)device, (ushort)music, (byte)playing, atText);
        var p = Prepare(Entries.Value.Stations[week], s);
        var side = new PortSide(p, s);
        var m = p.Machine;
        ushort textOffset = p.ReadWord(MenuTextBuffer), textSegment = p.ReadWord(MenuTextBuffer + 2);
        var texts = new TextFile(m.Mem.ReadBlock(textSegment, textOffset, 0x8000), textOffset, textSegment);
        var clock = new List<int>();
        var original = Original(p, clock);

        var inputs = new StationsInputs(StationsLockstep.Rakete.Value, StationsLockstep.Masks.Value, StationsLockstep.Font(0), texts);
        bool set = !atText;
        var step = new StationsStep(inputs, KeyboardOnlyDevices.Instance, SoundRequests.Stations(e =>
        {
            if (!set && e.Call is (StationCall.TypedText or StationCall.TypedLines))
            {
                side.Core.Set(SoundControl.MusicPlaying, s.Music);
                set = true;
            }
            if (e.Call == StationCall.Sound) side.Request(e.Args[0], e.Args[1]);
        }, side.Sound), ProgramStartDifferentialTests.Files, side.Cost);
        var random = new OriginalRandom(new RecordedClock(clock), side.Core.U32(DgroupLayout.RandomSeed));
        var machine = new PhaseMachine(side.Core, random, new Dictionary<int, IWeekStepHandler> { [WeekSteps.StationsCall] = step },
            nextStep: WeekSteps.StationsCall);
        long frame = 0;
        do
        {
            machine.Advance(new PhaseTick(frame++, []));
            side.EndFrame();
        }
        while (machine.Status == PhaseStatus.Waiting && frame < 50_000);
        AssertSame($"stations week {week}, {s}", original, side.Result());
        side.AssertPoints();
        AssertScenario(original, s, 20);
        if (atText)
        {
            int first = original.Calls.First(c => c.Click).Retrace;
            Assert.Equal(1, BitConverter.ToUInt16(original.States[first - 1].Ds, SoundControl.MusicPlaying));
            Assert.Equal(0, BitConverter.ToUInt16(original.States[first].Ds, SoundControl.MusicPlaying));
        }
    }

    /// <summary>DS:4884, far pointer of the text buffer.</summary>
    private const ushort MenuTextBuffer = Traders.Core.Menus.MenuLayout.TextBuffer;

    /// <summary>The notice of the second field round (two typed lines), its first sound is a click.</summary>
    // [DIFFERENTIAL] 0609:0204 – key clicks of the typed notice (second field round)
    // [DIFFERENTIAL] 21A7:0054 – calls of the notice by frame, with music playing, sound off and PC speaker
    [GameDataTheory]
    [InlineData(1, 1, 0, 0)]
    [InlineData(0, 1, 0, 0)]
    [InlineData(1, 2, 0, 0)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(1, 1, 1, 0)]
    [InlineData(0, 1, 1, 1)]
    public void Notice_of_the_second_field_round_clicks_in_the_frames_of_the_original(int on, int device, int music, int playing)
    {
        var s = new SoundState((ushort)on, (ushort)device, (ushort)music, (byte)playing);
        var p = Prepare(Entries.Value.Notice, s);
        var side = new PortSide(p, s);
        byte[] memory = p.Machine.Mem.ReadBlock(0, 0, 0x100000);
        var original = Original(p, []);
        var requests = SoundRequests.Field(e =>
        {
            if (e.Kind == FieldEventKind.Sound) side.Request(e.Args[0], e.Args[1]);
        }, side.Sound);
        foreach (var _ in Planting.StatusFrames(side.Core, new Output(requests, memory), side.Cost)) side.EndFrame();
        side.EndFrame();
        AssertSame($"notice, {s}", original, side.Result());
        side.AssertPoints();
        AssertScenario(original, s, 19);
        Assert.True(original.Calls.All(c => c.Click), "another sound than the key click in 0609:0204");
    }

    private sealed class Output(Action<FieldEvent> receiver, byte[] memory) : IFieldOutput, IFieldTexts
    {
        public void Emit(FieldEvent e) => receiver(e);

        public void ComputerTurn(Dgroup d, short x, short y) => throw new InvalidOperationException("no computer turn in 0609:0204");

        public byte[] FarString(ushort offset, ushort segment)
        {
            int at = (segment << 4) + offset;
            return memory[at..Array.IndexOf(memory, (byte)0, at)];
        }
    }
}
