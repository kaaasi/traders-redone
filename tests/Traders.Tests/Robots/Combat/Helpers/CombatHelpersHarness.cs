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
/// random draws (code hook on 21FD:01BA) must match the port's.
/// </summary>
internal sealed class CombatHelpersHarness
{
    private const ushort Driver = 0x23CD, List = 0x0A96;

    public OriginalProgram Original { get; }
    public OriginalProgram Replay { get; }
    private readonly byte[] _initial;
    private int _draws;

    public byte[] Port { get; private set; } = [];
    public Dgroup D { get; private set; } = null!;
    public OriginalRandom Random { get; private set; } = null!;
    public List<CombatCommand> Commands { get; } = [];

    public CombatHelpersHarness()
    {
        Original = Prepare();
        Replay = Prepare();
        Original.Machine.AddCodeHook(Original.Segment(0x21FD), 0x01BA, _ => _draws++);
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
    }

    /// <summary>Port's data segment into <see cref="Replay"/>, its commands replayed there, then both machines compared.</summary>
    public void AssertSame(string label, int expectedDraws)
    {
        D.Set(DgroupLayout.RandomSeed, Random.Seed);
        Replay.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(Replay.Dgroup, 0), Port);
        foreach (var c in Commands) ReplayCommand(label, c);
        string commands = string.Join(", ", Commands);
        byte[] original = Original.DataSegment(), replayed = Replay.DataSegment();
        for (int i = 0; i < DgroupLayout.Size; i++)
            if (original[i] != replayed[i])
                Assert.Fail($"{label}: DS:{i:X4} original {original[i]:X2}, port {replayed[i]:X2}; commands {commands}");
        Assert.True(_draws == Random.Calls, $"{label}: original drew {_draws} random numbers, port {Random.Calls}");
        Assert.True(_draws == expectedDraws, $"{label}: {_draws} random draws, expected {expectedDraws}");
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
                Assert.True(Replay.Call(0x1C68, 0x0B02, c.C).Ax == c.D, $"{label}: level of {c} differs from 1C68:0B02");
                Replay.Call(0x1C68, 0x0E87, c.A, c.B, c.C);
                break;
            default:
                throw new InvalidOperationException($"{label}: unknown command {c}");
        }
    }

    /// <summary>Reads back how many pixels of colour 6 the last spark commands hit (on the replay machine's unchanged VRAM).</summary>
    public int SparkHits() => Commands.Count(c => c.Kind == CombatCommandKind.PixelIfColour
        && Replay.Call(Driver, 0x06DE, c.A, c.B).Ax == CombatHelpers.SparkGround);
}
