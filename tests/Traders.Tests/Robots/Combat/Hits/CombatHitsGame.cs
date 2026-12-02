using Traders.Core.State;
using Traders.RefEmu;

namespace Traders.Tests.Robots.Combat.Hits;

/// <summary>
/// One recorded game for the multi-round probe of lane treffer (finding docs/routines/0EDE_0BEF_treffer.md). The default game
/// (four computer players, RETURN after 0.5 s) runs in the RefEmu with the robot battle switched on (DS:411A = 1 at every entry
/// of 1C68:000B) and the robot cycle DS:08EC set to 2 in even and 1 in odd weeks (as <c>RobotLineupGame</c>), battle after
/// battle (0EDE:0009 to 0535:06CE) until <see cref="Battles"/> battles with shots in both cycles have ended, at most until week
/// <see cref="MaxWeek"/> (in the default game the battles of weeks 1..3 end after one pass without a shot). Recorded is the
/// data segment with the stack arguments at the entries of the hit routines called by 0EDE:00F1 (0BEF, 0FA1, 1D26, 189C) and of
/// the inner ones 11DA, 12E8, 136C, 141A and 1B83 – a seeded reservoir sample of at most <see cref="PerWeek"/> per routine and
/// week. Shared by the tests so that the game runs once.
/// </summary>
internal static class CombatHitsGame
{
    public const int Battles = 4, MaxWeek = 12;
    private const int PerWeek = 60;

    /// <summary>Entries in segment 0EDE with their number of word arguments.</summary>
    public static readonly (ushort Entry, int Args)[] Entries =
        [(0x0BEF, 0), (0x0FA1, 0), (0x1D26, 0), (0x189C, 0), (0x11DA, 2), (0x12E8, 2), (0x136C, 2), (0x141A, 1), (0x1B83, 1)];

    public sealed record Capture(ushort Entry, int Week, int Cycle, int Player, ushort[] Args, byte[] Data);

    public static readonly Lazy<List<Capture>> Recorded = new(Record);

    private static List<Capture> Record()
    {
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        var byKey = new Dictionary<(ushort, int), List<Capture>>();
        var seen = new Dictionary<(ushort, int), int>();
        var sample = new Random(0x0BEF);
        var shots = new HashSet<(int Week, int Cycle)>();
        p.Machine.AddCodeHook(p.Segment(CombatHitsHarness.Seg), 0x0BEF, _ => shots.Add((p.Week, p.ReadByte(DgroupLayout.RobotCycle))));
        p.Machine.AddCodeHook(p.Segment(0x1C68), 0x000B, _ =>
        {
            p.WriteByte(DgroupLayout.RobotBattle, 1);
            p.WriteByte(DgroupLayout.RobotCycle, (byte)(p.Week % 2 == 0 ? 2 : 1));
        });
        foreach (var (entry, args) in Entries)
            p.Machine.AddCodeHook(p.Segment(CombatHitsHarness.Seg), entry, _ =>
            {
                var key = (entry, p.Week);
                int n = seen[key] = seen.GetValueOrDefault(key) + 1;
                if (!byKey.TryGetValue(key, out var list)) byKey[key] = list = [];
                int slot = n <= PerWeek ? list.Count : sample.Next(n); // reservoir sample per key
                if (slot >= PerWeek) return;
                var c = new Capture(entry, p.Week, p.ReadByte(DgroupLayout.RobotCycle), (sbyte)p.ReadByte(DgroupLayout.ActivePlayer),
                    [.. Enumerable.Range(0, args).Select(p.StackArgument)], p.Machine.Mem.ReadBlock(p.Dgroup, 0, 0x10000));
                if (slot == list.Count) list.Add(c); else list[slot] = c;
            });
        while (true)
        {
            Assert.True(p.RunToRoutine(0x0EDE, 0x0009, 1200),
                $"battle after week {p.Week} not reached ({p.Machine.Seconds:F0} s emulated, {byKey.Values.Sum(l => l.Count)} captures)");
            Assert.True(p.RunToRoutine(0x0535, 0x06CE, 3600),
                $"end of the battle of week {p.Week} not reached ({p.Machine.Seconds:F0} s emulated)");
            if (shots.Count >= Battles && shots.Select(s => s.Cycle).Distinct().Count() == 2 || p.Week >= MaxWeek) break;
        }
        return [.. byKey.Values.SelectMany(l => l)];
    }
}
