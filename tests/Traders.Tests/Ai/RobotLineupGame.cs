using Traders.Core.State;
using Traders.RefEmu;

namespace Traders.Tests.Ai;

/// <summary>
/// One recorded game for the multi-round probes of lane aufstellung (finding docs/routines/12C8_000B_aufstellung_ki.md and
/// docs/routines/0535_000A_aufstellung.md). The default game (four computer players, RETURN after 0.5 s) runs in the RefEmu
/// with the robot battle switched on (DS:411A = 1 at every entry of 1C68:000B) and the robot cycle DS:08EC set to 2 in even and
/// 1 in odd weeks, so that weeks 0..4 all have a robot phase with both cycles; week 0 has no battle (1C68:006B), weeks 1..4
/// reach the lineup. Recorded is the data segment at every entry of the lineup AI 12C8:000B, 003B, 005A, 030B, 06D6, 0539, 0621
/// and 08EA (0539, 0621 and 06D6: a seeded sample of at most <see cref="PerWeek"/> per week) and of the lineup 0535:078A, 08ED
/// and 000A. Shared by the test classes so that the game (≈ 9 min) runs once.
/// </summary>
internal static class RobotLineupGame
{
    public const int LastWeek = 4;
    private const int PerWeek = 300;

    private static readonly (ushort Segment, ushort Entry)[] Entries =
    [
        (0x12C8, 0x000B), (0x12C8, 0x003B), (0x12C8, 0x005A), (0x12C8, 0x030B), (0x12C8, 0x06D6), (0x12C8, 0x0539),
        (0x12C8, 0x0621), (0x12C8, 0x08EA), (0x0535, 0x078A), (0x0535, 0x08ED), (0x0535, 0x000A),
    ];

    private static readonly HashSet<ushort> Sampled = [0x0539, 0x0621, 0x06D6];

    public sealed record Capture(ushort Segment, ushort Entry, int Week, int Cycle, int Player, byte[] Data);

    public static readonly Lazy<List<Capture>> Recorded = new(RecordGame);

    private static List<Capture> RecordGame()
    {
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        var byKey = new Dictionary<(ushort, ushort, int), List<Capture>>();
        var seen = new Dictionary<(ushort, ushort, int), int>();
        var sample = new Random(0x12C8);
        p.Machine.AddCodeHook(p.Segment(0x1C68), 0x000B, _ =>
        {
            p.WriteByte(DgroupLayout.RobotBattle, 1);
            p.WriteByte(DgroupLayout.RobotCycle, (byte)(p.Week % 2 == 0 ? 2 : 1));
        });
        foreach (var (segment, entry) in Entries)
            p.Machine.AddCodeHook(p.Segment(segment), entry, _ =>
            {
                var key = (segment, entry, p.Week);
                bool sampled = segment == 0x12C8 && Sampled.Contains(entry);
                int n = seen[key] = seen.GetValueOrDefault(key) + 1;
                if (!byKey.TryGetValue(key, out var list)) byKey[key] = list = [];
                int slot = !sampled || n <= PerWeek ? list.Count : sample.Next(n); // reservoir sample per key
                if (slot >= PerWeek && sampled) return;
                var c = new Capture(segment, entry, p.Week, p.ReadByte(DgroupLayout.RobotCycle),
                    (sbyte)p.ReadByte(DgroupLayout.ActivePlayer), p.Machine.Mem.ReadBlock(p.Dgroup, 0, DgroupLayout.Size));
                if (slot == list.Count) list.Add(c); else list[slot] = c;
            });
        while (true)
        {
            Assert.True(p.RunToRoutine(0x0EDE, 0x0009, 1200),
                $"battle of week {LastWeek} not reached (at week {p.Week}, {p.Machine.Seconds:F0} s emulated, {byKey.Values.Sum(l => l.Count)} captures)");
            if (p.Week >= LastWeek) break;
        }
        return [.. byKey.Values.SelectMany(l => l)];
    }
}
