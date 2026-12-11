using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.RefEmu.Machine;
using Traders.Tests.Robots.Phase;

namespace Traders.Tests.Robots.Combat;

/// <summary>
/// The flow routines of the battle (finding docs/routines/0EDE_0009_kampf.md) one by one against the original: the machine is
/// the default game (four computers, cycle 2) stopped at the entry of 0EDE:0009 in week 2 (<see cref="RobotPhaseFrameHarness"/>),
/// so field, robots and panels are those of a real battle. Every case restores that data segment, lets <c>arrange</c> change
/// it (both sides get the same bytes), calls the original routine with <see cref="OriginalProgram.Call"/> and the port on a copy.
/// Compared are the data segment up to <see cref="DgroupLayout.Size"/> outside the output layers' bytes
/// (<see cref="RobotPhaseFrameHarness.Owned"/>), the random state DS:10D2 and the number of draws, the retraces waited
/// (0D73:00D3) and the arguments of the output calls the original makes (code hooks at their entries) against the port's
/// requests: sound 21A7:0054, palette 21FD:026C/02C9/03EB, objects 21AF:022B/00CA, cell blits 0A96:0311, fades 21FD:03B4/0353,
/// page flips 21FD:051F. Expected values come only from the RefEmu; nothing derived from T.EXE is written to disk.
/// </summary>
internal sealed class BattleHarness
{
    private static readonly Lazy<MachineSnapshot> Entry = new(() => RobotPhaseFrameHarness.BattleEntry(RobotPhaseFrameHarness.Cycle2, 2));

    private readonly byte[] _initial;
    private readonly List<string> _calls = [];
    private int _draws, _retraces;
    private readonly bool _blits;

    public OriginalProgram Original { get; }

    public byte[] Port { get; private set; } = [];
    public Dgroup D { get; private set; } = null!;
    public OriginalRandom Random { get; private set; } = null!;
    public Recorder Output { get; } = new();

    /// <param name="blits">Hook the cell blits 0A96:0311 (only where no other drawing routine uses them, as 1C68:0E87 does).</param>
    public BattleHarness(bool blits = false)
    {
        _blits = blits;
        Original = OriginalProgram.Resume(TestGameData.DosDir, Entry.Value);
        var m = Original.Machine;
        m.AddCodeHook(Original.Segment(0x21FD), 0x01BA, _ => _draws++);
        m.AddCodeHook(Original.Segment(0x0D73), 0x00D3, _ => _retraces++);
        Hook(0x21A7, 0x0054, "Sound", 2);
        Hook(0x21FD, 0x026C, "BasePalette", 1);
        Hook(0x21FD, 0x02C9, "PaletteColour", 2);
        Hook(0x21FD, 0x03EB, "PaletteStep", 2);
        Hook(0x21FD, 0x03B4, "FadeOut", 1);
        Hook(0x21FD, 0x0353, "FadeIn", 0);
        Hook(0x21FD, 0x051F, "Flip", 0);
        Hook(0x21AF, 0x022B, "ObjectBuffers", 5);
        Hook(0x21AF, 0x00CA, "ObjectImage", 6);
        if (blits) Hook(0x0A96, 0x0311, "Blit8", 5);
        _initial = Original.DataSegment();
    }

    private void Hook(ushort seg, ushort off, string name, int args) =>
        Original.Machine.AddCodeHook(Original.Segment(seg), off,
            _ => _calls.Add($"{name}({string.Join(", ", Enumerable.Range(0, args).Select(i => (short)Original.StackArgument(i)))})"));

    /// <summary>New case: the entry state, <paramref name="arrange"/> on the original, a random state, then the port's copy.</summary>
    public void Begin(Random r, Action<OriginalProgram, Random> arrange)
    {
        Original.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(Original.Dgroup, 0), _initial);
        arrange(Original, r);
        Original.WriteDword(OriginalProgram.RandomStateOffset, (uint)r.Next());
        Port = Original.DataSegment();
        D = new Dgroup(Port);
        Random = new OriginalRandom(new RecordedClock([]), D.U32(DgroupLayout.RandomSeed));
        Output.Clear();
        _calls.Clear();
        _draws = _retraces = 0;
    }

    /// <summary>Runs the original routine (image address, word arguments).</summary>
    public void CallOriginal(ushort seg, ushort off, params ushort[] args) => Original.Call(seg, off, args);

    /// <summary>
    /// Compares both sides after a case: data segment (outside the output bytes), random state and draws, retraces
    /// (<paramref name="portFrames"/> = frames the port yielded) and the output calls.
    /// </summary>
    public void AssertSame(string label, int portFrames = 0)
    {
        D.Set(DgroupLayout.RandomSeed, Random.Seed);
        byte[] original = Original.DataSegment()[..DgroupLayout.Size];
        byte[] port = Port[..DgroupLayout.Size];
        foreach (var (offset, length, _) in RobotPhaseFrameHarness.Owned) Array.Copy(port, offset, original, offset, length);
        for (int i = 0; i < DgroupLayout.Size; i++)
            if (original[i] != port[i])
                Assert.Fail($"{label}: DS:{i:X4} original {original[i]:X2}, port {port[i]:X2}");
        Assert.True(_draws == Random.Calls, $"{label}: original drew {_draws} random numbers, port {Random.Calls}");
        Assert.True(_retraces == portFrames, $"{label}: original waited {_retraces} retraces, port {portFrames}");
        string expected = string.Join("; ", _calls);
        string actual = string.Join("; ", Output.Calls.Where(c => _blits || !c.StartsWith("Blit8", StringComparison.Ordinal)));
        Assert.True(expected == actual, $"{label}: output calls\n original {expected}\n port     {actual}");
    }

    /// <summary>
    /// Records the port's requests as the original's call names (only the kinds the harness hooks; list and page requests other
    /// than the flip are the output layers' and not hooked).
    /// </summary>
    internal sealed class Recorder : ICombatHost
    {
        public List<string> Calls { get; } = [];
        public List<object> Events { get; } = [];

        /// <summary>Computing time charged by the port (cost tests), or null.</summary>
        public Traders.Core.Phases.LogicCost? Cost { get; set; }

        public void Clear()
        {
            Calls.Clear();
            Events.Clear();
        }

        private void Add(string name, IEnumerable<short> args) => Calls.Add($"{name}({string.Join(", ", args)})");

        public void Emit(CombatEvent e)
        {
            Events.Add(e);
            switch (e.Kind)
            {
                case CombatEventKind.FadeOut:
                    Add("FadeOut", e.Args);
                    break;
                case CombatEventKind.FadeIn:
                    Add("FadeIn", []);
                    break;
                case CombatEventKind.PaletteStep:
                    Add("PaletteStep", e.Args);
                    break;
                case CombatEventKind.Cells:
                    foreach (var c in e.Cells!) Add("Blit8", [(short)c.A, (short)c.B, (short)c.C, (short)c.D, (short)c.E]);
                    break;
                case CombatEventKind.Commands:
                    foreach (var c in e.Commands!)
                        if (c.Kind == Traders.Core.Robots.Combat.Helpers.CombatCommandKind.Sound) Add("Sound", [(short)c.A, (short)c.B]);
                        else if (c.Kind == Traders.Core.Robots.Combat.Helpers.CombatCommandKind.Blit8)
                            Add("Blit8", [(short)c.A, (short)c.B, (short)c.C, (short)c.D, (short)c.E]);
                    break;
                case CombatEventKind.Hits:
                    foreach (var c in e.Hits!)
                        if (c.Kind == Traders.Core.Robots.Combat.Hits.HitCommandKind.Sound) Add("Sound", [(short)c.A, (short)c.B]);
                        else if (c.Kind == Traders.Core.Robots.Combat.Hits.HitCommandKind.Blit8)
                            Add("Blit8", [(short)c.A, (short)c.B, (short)c.C, (short)c.D, (short)c.E]);
                    break;
            }
        }

        public void Emit(FieldEvent e)
        {
            Events.Add(e);
            switch (e.Kind)
            {
                case FieldEventKind.Sound:
                case FieldEventKind.BasePalette:
                case FieldEventKind.PaletteColour:
                case FieldEventKind.ObjectBuffers:
                case FieldEventKind.ObjectImage:
                    Add(e.Kind.ToString(), e.Args);
                    break;
                case FieldEventKind.FlipPages:
                case FieldEventKind.ListOnBothPages:
                case FieldEventKind.LastFrame:
                    Add("Flip", []);
                    break;
            }
        }

        public void Emit(LineupEvent e) => Events.Add(e);

        public void ComputerTurn(Dgroup d, short x, short y) => throw new InvalidOperationException();

        public void ReadControls(Dgroup d) => Traders.Core.Input.ControlReader.ReadAll(d, Traders.Core.Input.KeyboardOnlyDevices.Instance);

        public IEnumerable<FieldWait> PauseCheck(Dgroup d) => Planting.Pause(d);
    }
}
