using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Field;
using Traders.Tests.Input;
using Traders.Tests.Phases;

namespace Traders.Tests.Robots.Lineup;

/// <summary>
/// The original's side of the differential tests of the lineup 0535 (finding docs/routines/0535_000A_aufstellung.md): the
/// program in the RefEmu (LoadOnly, or a data segment of a real game written into it), its drawing routines, the output layers,
/// sound, palette and pause replaced by a far return and recorded with their arguments. The lineup AI 12C8, the control reader
/// 0E9E:000E (keys from a script: the held make codes are written into the key table at its entry), the battle field helpers
/// 1E7E:083F/0870/088D (their 0A96:0311 and 0A96:0525 are recorded) and the object routines 21AF:0412, 045E and 0472 run in the
/// original; 21AF:0412 is also recorded.
/// </summary>
internal sealed class LineupHarness
{
    public const ushort Seg = 0x0535;

    /// <summary>Calls replaced by retf (name = event kind or host method).</summary>
    private static readonly (ushort Seg, ushort Off, int Args, string Name)[] Stubs =
    [
        (0x0A96, 0x04D7, 5, nameof(LineupEventKind.FillRect)),
        (0x0A96, 0x0481, 5, nameof(LineupEventKind.Frame)),
        (0x0A96, 0x0030, 6, nameof(LineupEventKind.Blit)),
        (0x0A96, 0x01AA, 7, nameof(LineupEventKind.ColourBlit)),
        (0x0A96, 0x02D6, 5, nameof(LineupEventKind.Icon)),
        (0x0A69, 0x0090, 7, nameof(LineupEventKind.Text)),
        (0x0A96, 0x057A, 7, nameof(LineupEventKind.Number)),
        (0x0A96, 0x0311, 5, nameof(LineupEventKind.CellTile)),
        (0x0A96, 0x0525, 6, nameof(LineupEventKind.CellText)),
        (0x21A7, 0x0054, 2, nameof(FieldEventKind.Sound)),
        (0x21AF, 0x022B, 5, nameof(FieldEventKind.ObjectBuffers)),
        (0x21AF, 0x00CA, 6, nameof(FieldEventKind.ObjectImage)),
        (0x21FD, 0x026C, 1, nameof(FieldEventKind.BasePalette)),
        (0x21FD, 0x02C9, 2, nameof(FieldEventKind.PaletteColour)),
        (0x21FD, 0x0329, 0, nameof(FieldEventKind.FadeIn)),
        (0x0A96, 0x001B, 0, nameof(FieldEventKind.ClearList)),
        (0x0A96, 0x06A8, 0, nameof(FieldEventKind.RunList)),
        (0x21FD, 0x060D, 0, nameof(FieldEventKind.ListOnBothPages)),
        (0x21FD, 0x051F, 0, nameof(FieldEventKind.FlipPages)),
        (0x23CD, 0x071C, 0, nameof(FieldEventKind.RestoreObjects)),
        (0x23CD, 0x06E9, 0, nameof(FieldEventKind.DrawObjects)),
        (0x21FD, 0x0665, 0, nameof(FieldEventKind.LastFrame)),
        (0x21FD, 0x0245, 0, "PauseCheck"),
    ];

    /// <summary>Calls that run in the original and are only recorded.</summary>
    private static readonly (ushort Seg, ushort Off, int Args, string Name)[] Traced =
    [
        (0x21AF, 0x0412, 2, nameof(FieldEventKind.ShowObject)),
        (0x0E9E, 0x000E, 0, "ReadControls"),
    ];

    /// <summary>Bytes the original writes that belong to the output layers (object pointers and restore records of 21AF).</summary>
    public static readonly (int Offset, int Length, string Owner)[] OutputOwned = PlantingDifferentialTests.OutputOwned;

    public OriginalProgram Program { get; }
    public byte[] Initial { get; }
    public List<string> Calls { get; } = [];

    /// <summary>Make codes held at control read n (written into the key table at the entry of 0E9E:000E); none if null.</summary>
    public Func<int, byte[]>? Keys { get; set; }

    public int ControlReads { get; set; }

    public LineupHarness(OriginalProgram? program = null)
    {
        Program = program ?? OriginalProgram.LoadOnly(TestGameData.DosDir);
        Initial = Program.DataSegment();
        var m = Program.Machine;
        foreach (var (seg, off, args, name) in Stubs)
        {
            ushort s = Program.Segment(seg);
            m.AddCodeHook(s, off, _ =>
                Calls.Add($"{name}({string.Join(", ", Enumerable.Range(0, args).Select(i => (short)Program.StackArgument(i)))})"));
            m.Mem.Write8(s, off, 0xCB); // retf: the caller removes the arguments
        }
        foreach (var (seg, off, args, name) in Traced)
            m.AddCodeHook(Program.Segment(seg), off, _ =>
            {
                Calls.Add($"{name}({string.Join(", ", Enumerable.Range(0, args).Select(i => (short)Program.StackArgument(i)))})");
                if (name == "ReadControls") WriteKeys(Program, Keys?.Invoke(ControlReads++) ?? []);
            });
    }

    /// <summary>Key table DS:3D47: the given make codes held, all others released.</summary>
    public static void WriteKeys(OriginalProgram p, byte[] held)
    {
        for (int k = 0; k < 0x80; k++) p.WriteByte((ushort)(ControlReader.KeyTable + k), 0);
        foreach (var k in held) p.WriteByte((ushort)(ControlReader.KeyTable + k), 1);
    }

    /// <summary>Key table DS:3D47 of the port: the given make codes held, all others released.</summary>
    public static void WriteKeys(Dgroup d, byte[] held)
    {
        for (int k = 0; k < 0x80; k++) d.Set(ControlReader.KeyTable + k, (byte)0);
        foreach (var k in held) d.Set(ControlReader.KeyTable + k, (byte)1);
    }

    /// <summary>Writes a whole data segment (of a real game) into the RefEmu.</summary>
    public void Load(byte[] data) => Program.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(Program.Dgroup, 0), data);

    /// <summary>The data segment of the original against the port's (outside the output's and the interrupts' bytes).</summary>
    public static void Compare(string label, byte[] original, Dgroup port)
    {
        var o = (byte[])original.Clone();
        foreach (var (off, len, _) in OutputOwned) Array.Copy(port.Bytes, off, o, off, len);
        foreach (var (off, len) in RefEmuWeekOracle.InterruptOwned) Array.Copy(port.Bytes, off, o, off, len);
        ControlHarness.AssertSameData(label, o, port.Bytes);
    }

    /// <summary>Clears the recorded calls and control reads before a run of the original.</summary>
    public void Reset()
    {
        Calls.Clear();
        ControlReads = 0;
    }

    /// <summary>Recorded calls of the last run that went to a stub (a far return of one instruction instead of the routine).</summary>
    public int StubCalls => Calls.Count(c => Stubs.Any(x => c.StartsWith(x.Name + "(", StringComparison.Ordinal)));

    public void AssertSameCalls(string label, LineupRecorder rec) =>
        Assert.True(Calls.SequenceEqual(rec.Calls), $"{label}: calls original [{string.Join("; ", Calls)}], port [{string.Join("; ", rec.Calls)}]");
}

/// <summary>
/// The port's side: records the same calls as <see cref="LineupHarness"/>; the controls are read by
/// <see cref="ControlReader.ReadAll"/> with the keys of <see cref="Keys"/> (keyboard only), the keys of every read are kept in
/// <see cref="Pressed"/> for the original's run.
/// </summary>
internal sealed class LineupRecorder : ILineupHost
{
    public List<string> Calls { get; } = [];

    /// <summary>Keys held at control read n, from the port's state at that read (default: none).</summary>
    public Func<int, Dgroup, byte[]>? Keys { get; init; }

    /// <summary>The keys of every control read so far.</summary>
    public List<byte[]> Pressed { get; } = [];

    public void Emit(LineupEvent e) => Calls.Add(e.ToString());

    public void Emit(FieldEvent e) => Calls.Add(e.ToString());

    /// <summary>Computing time of the lineup logic (#429), or null.</summary>
    public Traders.Core.Phases.LogicCost? Cost { get; init; }

    public void ComputerTurn(Dgroup d, short x, short y) => throw new InvalidOperationException("no computer turn in 0535");

    public void ReadControls(Dgroup d)
    {
        Calls.Add("ReadControls()");
        var keys = Keys?.Invoke(Pressed.Count, d) ?? [];
        Pressed.Add(keys);
        LineupHarness.WriteKeys(d, keys);
        ControlReader.ReadAll(d, KeyboardOnlyDevices.Instance);
    }

    public IEnumerable<FieldWait> PauseCheck(Dgroup d)
    {
        Calls.Add("PauseCheck()");
        return [];
    }
}
