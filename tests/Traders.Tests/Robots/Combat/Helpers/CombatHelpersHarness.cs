using Traders.Core;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.State;
using Traders.RefEmu;

namespace Traders.Tests.Robots.Combat.Helpers;

/// <summary>
/// Two reference machines for the battle helpers (finding docs/routines/0EDE_1D67_kampfhilfen.md): <see cref="Original"/>
/// runs the original routine; the port runs on a copy of the same data segment, and its drawing requests are replayed on
/// <see cref="Replay"/> – a second machine that holds the port's data segment and the same VRAM – by calling the original
/// drawing routines (0A96:04D7/013B/0311/03FB, 23CD:06DE, 1C68:0E87) with the command's arguments. Afterwards the data
/// segments (0..DgroupLayout.Size: game state, command list, random state DS:10D2) must be equal, and the number of
/// random draws (code hook on 21FD:01BA) and the sound effects 21A7:0054 (code hook, arguments) must match the port's.
/// </summary>
internal sealed class CombatHelpersHarness
{
    private const ushort Driver = 0x23CD, List = 0x0A96;

    public OriginalProgram Original { get; }
    public OriginalProgram Replay { get; }
    private readonly byte[] _initial;
    private int _draws;
    private readonly List<(ushort A, ushort Effect)> _sounds = [];

    public byte[] Port { get; private set; } = [];
    public Dgroup D { get; private set; } = null!;
    public OriginalRandom Random { get; private set; } = null!;
    public List<CombatCommand> Commands { get; } = [];

    public CombatHelpersHarness()
    {
        Original = Prepare();
        Replay = Prepare();
        Original.Machine.AddCodeHook(Original.Segment(0x21FD), 0x01BA, _ => _draws++);
        Original.Machine.AddCodeHook(Original.Segment(0x21A7), 0x0054,
            _ => _sounds.Add((Original.StackArgument(0), Original.StackArgument(1))));
        _initial = Original.DataSegment();
    }

    private static OriginalProgram Prepare()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Call(Driver, 0x04F6, 1);          // VGA driver (Mode X), as DriverHarness
        p.Call(Driver, 0x0570, 0, 0xA000);  // draw page for the pixel reads 23CD:06DE
        p.Call(List, 0x001B);               // empty command list
        return p;
    }

    /// <summary>
    /// New case: initial data segment, <paramref name="arrange"/> on the original, VRAM pixels with colour 6 about every
    /// second byte (the spark test of 1FC3), then the port's copy and generator.
    /// </summary>
    public void Begin(Random r, Action<OriginalProgram, Random> arrange)
    {
        Original.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(Original.Dgroup, 0), _initial);
        arrange(Original, r);
        Original.WriteDword(OriginalProgram.RandomStateOffset, (uint)r.Next());
        for (int plane = 0; plane < 4; plane++)
        {
            byte[] bytes = Original.Machine.Vga.Planes[plane];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = r.Next(2) == 0 ? (byte)6 : (byte)r.Next(256);
            bytes.CopyTo(Replay.Machine.Vga.Planes[plane], 0);
        }
        Port = Original.DataSegment();
        D = new Dgroup(Port);
        Random = new OriginalRandom(new RecordedClock([]), D.U32(DgroupLayout.RandomSeed));
        Commands.Clear();
        _draws = 0;
        _sounds.Clear();
    }

    /// <summary>Port's data segment into <see cref="Replay"/>, its commands replayed there, then both machines compared.</summary>
    public int AssertSame(string label, int? expectedDraws = null)
    {
        D.Set(DgroupLayout.RandomSeed, Random.Seed);
        Replay.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(Replay.Dgroup, 0), Port);
        foreach (var c in Commands) ReplayCommand(label, c);
        string commands = string.Join(", ", Commands);
        byte[] original = Original.DataSegment(), replayed = Replay.DataSegment();
        for (int i = 0; i < DgroupLayout.Size; i++)
            if (original[i] != replayed[i])
                Assert.Fail($"{label}: DS:{i:X4} original {original[i]:X2}, port {replayed[i]:X2}; commands {commands}");
        // 21A7:0054 changes the data segment only with music playing; the calls themselves are compared here.
        string sounds = string.Join(", ", _sounds), ported = string.Join(", ",
            Commands.Where(c => c.Kind == CombatCommandKind.Sound).Select(c => (c.A, c.B)));
        Assert.True(sounds == ported, $"{label}: original sounds {sounds}, port {ported}");
        Assert.True(_draws == Random.Calls, $"{label}: original drew {_draws} random numbers, port {Random.Calls}");
        if (expectedDraws is int expected) Assert.True(_draws == expected, $"{label}: {_draws} random draws, expected {expected}");
        return _draws;
    }

    private void ReplayCommand(string label, CombatCommand c)
    {
        switch (c.Kind)
        {
            case CombatCommandKind.FillRect:
                Replay.Call(List, 0x04D7, c.A, c.B, c.C, c.D, c.E);
                break;
            case CombatCommandKind.MaskedBlit:
                Replay.Call(List, 0x013B, c.A, c.B, c.C, c.D, c.E, c.F, c.G, c.H);
                break;
            case CombatCommandKind.Blit8:
                Replay.Call(List, 0x0311, c.A, c.B, c.C, c.D, c.E);
                break;
            case CombatCommandKind.PixelIfColour:
                if (Replay.Call(Driver, 0x06DE, c.A, c.B).Ax == c.C) Replay.Call(List, 0x03FB, c.A, c.B, c.D);
                break;
            case CombatCommandKind.PartBar:
                ReplayPartBar(c);
                break;
            case CombatCommandKind.Frame:
                Replay.Call(List, 0x0481, c.A, c.B, c.C, c.D, c.E);
                break;
            case CombatCommandKind.Number:
                Replay.Call(List, 0x057A, c.A, c.B, c.C, c.D, c.E, c.F, c.G);
                break;
            case CombatCommandKind.Text:
                Replay.Call(0x0A69, 0x0090, c.A, c.B, c.C, c.D, c.E, c.F, c.G);
                break;
            case CombatCommandKind.Sound:
                Replay.Call(0x21A7, 0x0054, c.A, c.B);
                break;
            case CombatCommandKind.ShowObject: // 21AF:0412 works on the data segment only; the port has done it there
                break;
            default:
                throw new InvalidOperationException($"{label}: unknown command {c}");
        }
    }

    /// <summary>
    /// 1C68:0E87 draws from the level 1C68:0B02(pair) of the player DS:37AA at the call; the port's command carries that level
    /// (D). A routine may change the parts after the bar (0EDE:16D2 draws a bar per changed part), so the replay sets both
    /// parts of the pair of the current player to D·10 for the call and restores them: what 0E87 adds to the command list
    /// then depends on D alone, and the comparison of the data segments checks D against the original's drawing.
    /// </summary>
    private void ReplayPartBar(CombatCommand c)
    {
        int p = (sbyte)Replay.ReadByte(DgroupLayout.ActivePlayer);
        ushort first = (ushort)(DgroupLayout.RobotParts + (short)(p * 6) + 2 * (short)c.C);
        byte a = Replay.ReadByte(first), b = Replay.ReadByte((ushort)(first + 1));
        Replay.WriteByte(first, (byte)(c.D * 10));
        Replay.WriteByte((ushort)(first + 1), (byte)(c.D * 10));
        Replay.Call(0x1C68, 0x0E87, c.A, c.B, c.C);
        Replay.WriteByte(first, a);
        Replay.WriteByte((ushort)(first + 1), b);
    }

    /// <summary>Reads back how many pixels of colour 6 the last spark commands hit (on the replay machine's unchanged VRAM).</summary>
    public int SparkHits() => Commands.Count(c => c.Kind == CombatCommandKind.PixelIfColour
        && Replay.Call(Driver, 0x06DE, c.A, c.B).Ax == CombatHelpers.SparkGround);
}
