using Traders.Core.Input;
using Traders.Core.Robots.Combat.Moves;
using Traders.Core.Robots.Field;
using Traders.RefEmu;
using Traders.Tests.Robots.Combat.Helpers;
using L = Traders.Core.State.DgroupLayout;
using M = Traders.Core.Robots.Combat.Moves.CombatMovesLayout;

namespace Traders.Tests.Robots.Combat.Moves;

/// <summary>
/// Differential tests of the moves 0EDE:016D/0224/16D2/0623/06B0/073E/091F/1CD1/0548/0A37/09EA/1F78/225F/2346 and 1E7E:09FD
/// (finding docs/routines/0EDE_016D_zug.md) against the RefEmu: the same data segment and arguments go into the original
/// (direct far call) and the port; <see cref="CombatHelpersHarness"/> replays the port's drawing, sound and object requests
/// with the original routines and compares the data segments (incl. command list and random state DS:10D2) and the number of
/// random draws. Each case has its own seed (<c>new Random(seed + n)</c>). States are random around every field the moves read;
/// players −4..7 cover negative bytes and the leftover 4 of a player loop (Robot37A6[4] is DS:37AA). Branch counters show that
/// every branch of the finding was reached. Oracle states of real battles: <see cref="CombatMovesGameDifferentialTests"/>.
/// </summary>
public class CombatMovesDifferentialTests
{
    internal const ushort Seg = 0x0EDE;

    /// <summary>Instruction budget of one call (a move takes a few thousand; 1E7E:09FD loops only over the 8 × 8 plan).</summary>
    internal const long Budget = 5_000_000;

    private static short Word(Random r) => (short)(r.Next(6) switch
    {
        0 => r.Next(0x10000),
        1 => r.Next(-12, 12),
        2 => 0x7FF0 + r.Next(32),
        _ => r.Next(0, 3300),
    });

    private static void Bytes(OriginalProgram p, Random r, int table, Func<Random, int> value, int count = 12, int first = -4)
    {
        for (int i = first; i < first + count; i++) p.WriteByte((ushort)(table + i), (byte)value(r));
    }

    private static void Words(OriginalProgram p, Random r, int table, Func<Random, int> value, int count = 12, int first = -4,
        int stride = 2)
    {
        for (int i = first; i < first + count; i++) p.WriteWord((ushort)(table + stride * i), (ushort)value(r));
    }

    /// <summary>Segment of a short text for 0224's 0A69:0090 (64 KB above DS, written into both machines).</summary>
    private static ushort TextSegment(CombatHelpersHarness h) => (ushort)(h.Original.Dgroup + 0x1000);

    /// <summary>Random battle state around every table the moves read or write; tables of initialised data are kept.</summary>
    internal static void Arrange(OriginalProgram p, Random r)
    {
        p.WriteByte(L.ActivePlayer, (byte)(r.Next(12) switch { 0 => r.Next(-4, 0), 1 => 4, 2 => r.Next(5, 8), _ => r.Next(4) }));
        foreach (int flag in (int[])[ControlReader.FlagRight, ControlReader.FlagLeft, ControlReader.FlagUp, ControlReader.FlagDown,
                     ControlReader.FlagFire])
            Bytes(p, r, flag, q => q.Next(3) == 0 ? 1 : q.Next(8) == 0 ? q.Next(256) : 0);
        Words(p, r, L.Robot2C26, q => q.Next(3) switch { 0 => 0, 1 => q.Next(1, 3), _ => Word(q) });
        Bytes(p, r, L.Robot37A6, q => q.Next(3) switch { 0 => 0, 1 => q.Next(1, 40), _ => q.Next(256) }, 4, 0);
        p.WriteWord(L.BattleCountdown, (ushort)(r.Next(2) == 0 ? 6 * r.Next(-5, 1700) : Word(r)));
        Bytes(p, r, L.HitFlash, q => q.Next(3) switch { 0 => 0, 1 => 1, _ => q.Next(256) });
        for (int i = -24; i < 6 * 8; i++)
            p.WriteByte((ushort)(L.RobotParts + i), (byte)(r.Next(5) switch { 0 => r.Next(256), 1 => r.Next(10), 2 => r.Next(10, 20), _ => r.Next(100) }));
        if (r.Next(4) == 0) // a robot without parts left
            for (int i = 0; i < 6; i++) p.WriteByte((ushort)(L.RobotParts + 6 * (sbyte)p.ReadByte(L.ActivePlayer) + i), (byte)r.Next(10));
        Words(p, r, M.TurnLeftTimer, q => q.Next(3) == 0 ? Word(q) : q.Next(1, 3), 4, 0);
        Words(p, r, M.TurnRightTimer, q => q.Next(3) == 0 ? Word(q) : q.Next(1, 3), 4, 0);
        Words(p, r, M.MoveTimer, q => q.Next(3) == 0 ? Word(q) : q.Next(1, 3), 4, 0);
        Words(p, r, L.RobotDirection, q => q.Next(5) == 0 ? q.Next(-8, 40) : q.Next(16));
        for (int i = -4; i < 8; i++)
        {
            int cx = r.Next(-2, 28), cy = r.Next(-2, 28);
            bool far = r.Next(6) == 0;
            p.WriteWord((ushort)(L.RobotCellX + 2 * i), (ushort)(far ? Word(r) : cx));
            p.WriteWord((ushort)(L.RobotCellY + 2 * i), (ushort)(far ? Word(r) : cy));
            p.WriteWord((ushort)(L.RobotX10 + 2 * i), (ushort)(far ? Word(r) : (8 * cx + 0x32) * 10 + r.Next(0, 80)));
            p.WriteWord((ushort)(L.RobotY10 + 2 * i), (ushort)(far ? Word(r) : (8 * cy - 9) * 10 + r.Next(0, 80)));
        }
        for (int i = 0; i < BattleFieldLayout.Size * BattleFieldLayout.Size; i++)
            p.WriteByte((ushort)(BattleFieldLayout.Grid + i), (byte)(r.Next(4) switch { 0 => r.Next(256), 1 => 0x18 + r.Next(8), _ => r.Next(16) }));
        for (int i = 0; i < 64; i++) p.WriteByte((ushort)(BattleFieldLayout.Plan + i), (byte)(r.Next(8) == 0 ? r.Next(256) : r.Next(4)));
        p.WriteWord(L.FieldAnimFrames, (ushort)(r.Next(3) == 0 ? Word(r) : 0));
        p.WriteByte(L.BattleFlags, (byte)r.Next(256));
        Bytes(p, r, L.Robot377C, q => q.Next(4) switch { 0 => 0, 1 => 1, 2 => 2, _ => q.Next(256) }, 4, 0);
        for (int i = -4; i < 8; i++)
        {
            uint held = r.Next(6) switch
            {
                0 => 0, 1 => (uint)r.Next(0x17, 0x1A), 2 => (uint)r.Next(0x30, 0x33), 3 => (uint)r.Next(1, 0x60),
                4 => (uint)r.Next() << 1, _ => (uint)r.Next(0x10000) << 16,
            };
            p.WriteDword((ushort)(L.Robot3C98 + 4 * i), held);
            p.WriteWord((ushort)(L.Robot376C + 4 * i), (ushort)(r.Next(3) == 0 ? 0 : r.Next(0x10000)));
            p.WriteWord((ushort)(L.Robot376C + 4 * i + 2), (ushort)(r.Next(3) == 0 ? 0 : r.Next(0x10000)));
            p.WriteDword((ushort)(L.FireDelay + 4 * i), (uint)r.Next());
        }
        if (r.Next(3) == 0)
        {
            Bytes(p, r, BattleFieldLayout.StartX, q => q.Next(256), 8, 0);
            Bytes(p, r, BattleFieldLayout.StartY, q => q.Next(256), 8, 0);
        }
        if (r.Next(2) == 0) // the robot on its start cell
        {
            int pl = (sbyte)p.ReadByte(L.ActivePlayer);
            p.WriteWord((ushort)(L.RobotCellX + 2 * pl), p.ReadByte((ushort)(BattleFieldLayout.StartX + pl)));
            p.WriteWord((ushort)(L.RobotCellY + 2 * pl), p.ReadByte((ushort)(BattleFieldLayout.StartY + pl)));
        }
        Words(p, r, L.ShotState, q => q.Next(3) == 0 ? q.Next(-1, 3) : 0);
        Words(p, r, L.LaserCooldown, q => q.Next(3) == 0 ? Word(q) : q.Next(-1, 2));
        Bytes(p, r, L.RobotPhaseMode, q => q.Next(3) switch { 0 => 0x0F, 1 => 0x10, _ => q.Next(256) });
        p.WriteByte(L.RocketsInFlight, (byte)r.Next(256));
        Bytes(p, r, L.IsComputer, q => q.Next(3) == 0 ? q.Next(256) : q.Next(2), 4, 0);
        Bytes(p, r, L.RobotFights, q => q.Next(4) == 0 ? q.Next(256) : q.Next(2), 4, 0);
        p.WriteByte(L.BattleAlive, (byte)r.Next(256));
        for (int i = 0; i < 8 * L.ObjectStride; i++) p.WriteByte((ushort)(L.ObjectRecords + i), (byte)r.Next(256));
    }

    private static string Who(CombatHelpersHarness h) => $"player {h.D.S8(L.ActivePlayer)}";

    /// <summary>A new case with <see cref="Arrange"/> plus <paramref name="more"/>; the port's copy is taken afterwards.</summary>
    private static Random Begin(CombatHelpersHarness h, int seed, Action<OriginalProgram, Random>? more = null)
    {
        var r = new Random(seed);
        h.Begin(r, (p, q) =>
        {
            Arrange(p, q);
            more?.Invoke(p, q);
            byte[] text = [.. "RETREAT"u8.ToArray().Take(q.Next(1, 8)), 0];
            foreach (var m in (OriginalProgram[])[h.Original, h.Replay])
                m.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(TextSegment(h), 0x0100), text);
            p.WriteWord(M.LeaveText, 0x0100);
            p.WriteWord(M.LeaveText + 2, TextSegment(h));
        });
        return r;
    }

    private static void Count(Dictionary<string, int> counts, string key) => counts[key] = counts.GetValueOrDefault(key) + 1;

    private static void AssertReached(Dictionary<string, int> counts, params string[] keys)
    {
        foreach (string k in keys)
            Assert.True(counts.GetValueOrDefault(k) > 0, $"branch {k} not reached ({string.Join(", ", counts.Select(c => $"{c.Key}={c.Value}"))})");
    }

    // [DIFFERENTIAL] 0EDE:016D
    [GameDataFact]
    public void FieldMove_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 600; n++)
        {
            Begin(h, 0x016D + n);
            string who = Who(h);
            CombatMoves.FieldMove(h.D, h.Random, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, 0x016D);
            int draws = h.AssertSame($"016D case {n} {who}");
            Count(counts, $"draws{Math.Min(draws, 3)}");
            Count(counts, $"commands{Math.Min(h.Commands.Count, 4)}");
        }
        AssertReached(counts, "draws0", "draws1", "draws2", "draws3", "commands0", "commands4");
    }

    // [DIFFERENTIAL] 0EDE:0224
    [GameDataFact]
    public void WaitMove_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 600; n++)
        {
            Begin(h, 0x0224 + n, (p, r) =>
            {
                int pl = (sbyte)p.ReadByte(L.ActivePlayer);
                if (r.Next(2) == 0) p.WriteByte((ushort)(L.RobotFights + pl), 1);
                if (r.Next(3) == 0) p.WriteByte((ushort)(ControlReader.FlagFire + pl), 0);
            });
            string who = Who(h);
            int pl = h.D.S8(L.ActivePlayer);
            byte alive = h.D.U8(L.BattleAlive), mode = h.D.U8(L.RobotPhaseMode + pl);
            CombatMoves.WaitMove(h.D, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, 0x0224);
            h.AssertSame($"0224 case {n} {who}", 0);
            if (h.D.U8(L.RobotPhaseMode + pl) == 0x10 && mode != 0x10)
                Count(counts, h.D.U8(L.IsComputer + pl) == 0 ? "enter-human" : "enter-computer");
            else if (h.D.U8(L.BattleAlive) < alive) Count(counts, "leave");
            else if (h.D.U8(L.BattleAlive) > alive) Count(counts, "back");
            else Count(counts, "blink-only");
        }
        AssertReached(counts, "enter-human", "enter-computer", "leave", "back", "blink-only");
    }

    // [DIFFERENTIAL] 0EDE:16D2
    // [DIFFERENTIAL] 0EDE:1F78
    [GameDataFact]
    public void Damage_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 800; n++)
        {
            Begin(h, 0x16D2 + n, (p, r) =>
            {
                if (r.Next(4) != 0) p.WriteWord(L.BattleCountdown, (ushort)(6 * r.Next(-3, 1700)));
                int pl = (sbyte)p.ReadByte(L.ActivePlayer);
                if (r.Next(4) != 0 && pl != 4) p.WriteByte((ushort)(L.HitFlash + pl), 1);
                if (pl != 4) p.WriteByte((ushort)(L.Robot37A6 + pl), (byte)(r.Next(4) == 0 ? r.Next(256) : r.Next(1, 120)));
            });
            string who = Who(h);
            CombatMoves.Damage(h.D, h.Random, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, 0x16D2);
            int draws = h.AssertSame($"16D2 case {n} {who}");
            Count(counts, $"draws{draws}");
            if (h.Commands.Any(c => c.Kind == Traders.Core.Robots.Combat.Helpers.CombatCommandKind.MaskedBlit)) Count(counts, "wreck");
            if (h.Commands.Any(c => c.Kind == Traders.Core.Robots.Combat.Helpers.CombatCommandKind.PartBar)) Count(counts, "bar");
            if (h.Commands.Count(c => c.Kind == Traders.Core.Robots.Combat.Helpers.CombatCommandKind.FillRect) > 2) Count(counts, "marks");
        }
        AssertReached(counts, "draws0", "draws1", "wreck", "bar", "marks");
    }

    // [DIFFERENTIAL] 0EDE:0623
    // [DIFFERENTIAL] 0EDE:06B0
    [GameDataFact]
    public void Turns_match_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 600; n++)
        {
            Begin(h, 0x0623 + n);
            string who = Who(h);
            bool right = n % 2 == 1;
            if (right) CombatMoves.TurnRight(h.D, h.Random, h.Commands);
            else CombatMoves.TurnLeft(h.D, h.Random, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, right ? (ushort)0x06B0 : (ushort)0x0623);
            int draws = h.AssertSame($"{(right ? "06B0" : "0623")} case {n} {who}");
            Count(counts, $"{right}-{draws}");
        }
        AssertReached(counts, "False-0", "False-2", "True-0", "True-2");
    }

    // [DIFFERENTIAL] 0EDE:073E
    // [DIFFERENTIAL] 0EDE:091F
    [GameDataFact]
    public void Step_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 1000; n++)
        {
            var r = Begin(h, 0x073E + n, (p, q) =>
            {
                int pl = (sbyte)p.ReadByte(L.ActivePlayer);
                if (q.Next(4) != 0) p.WriteWord((ushort)(M.MoveTimer + 2 * pl), 1);
            });
            string who = Who(h);
            sbyte way = (sbyte)(r.Next(8) switch { 0 => r.Next(-128, 128), < 4 => -1, _ => 1 });
            int pl = h.D.S8(L.ActivePlayer);
            short cx = h.D.S16(L.RobotCellX + 2 * pl), x10 = h.D.S16(L.RobotX10 + 2 * pl);
            CombatMoves.Step(h.D, h.Random, way, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, 0x073E, (ushort)(byte)way);
            int draws = h.AssertSame($"073E({way}) case {n} {who}");
            string kind = draws == 0 ? (h.D.S16(L.RobotX10 + 2 * pl) == x10 && pl is >= 0 and < 4 ? "wait-or-refused" : "other")
                : h.D.S16(L.RobotCellX + 2 * pl) != cx ? "new-cell" : "same-cell";
            Count(counts, kind);
            if (h.Commands.Any(c => c.Kind == Traders.Core.Robots.Combat.Helpers.CombatCommandKind.Sound)) Count(counts, "mine");
        }
        AssertReached(counts, "wait-or-refused", "new-cell", "same-cell", "mine");
    }

    // [DIFFERENTIAL] 0EDE:091F
    [GameDataFact]
    public void Enter_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 600; n++)
        {
            var r = Begin(h, 0x091F + n);
            string who = Who(h);
            sbyte x = (sbyte)(r.Next(8) == 0 ? r.Next(-128, 128) : r.Next(-1, 27));
            sbyte y = (sbyte)(r.Next(8) == 0 ? r.Next(-128, 128) : r.Next(-1, 27));
            byte q = (byte)(r.Next(3) == 0 ? h.D.U8(L.ActivePlayer) : r.Next(5));
            bool port = CombatMoves.Enter(h.D, x, y, q, h.Commands);
            byte al = (byte)h.Original.CallWithBudget(Budget, Seg, 0x091F, (ushort)(byte)x, (ushort)(byte)y, q).Ax;
            Assert.True(al == (port ? 1 : 0), $"091F({x},{y},{q}) case {n} {who}: original {al}, port {port}");
            h.AssertSame($"091F case {n} {who}", 0);
            Count(counts, port ? h.Commands.Count > 0 ? "mine" : "free" : "blocked");
        }
        AssertReached(counts, "mine", "free", "blocked");
    }

    // [DIFFERENTIAL] 0EDE:1CD1
    // [DIFFERENTIAL] 0EDE:0548
    [GameDataFact]
    public void Fire_key_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 800; n++)
        {
            Begin(h, 0x0548 + n, (p, r) =>
            {
                int pl = (sbyte)p.ReadByte(L.ActivePlayer);
                if (r.Next(2) == 0) Words(p, r, L.ShotState, _ => 0);
                if (r.Next(2) == 0) Words(p, r, L.LaserCooldown, _ => 0);
                if (r.Next(2) == 0) p.WriteWord((ushort)(L.RobotDirection + 2 * pl), (ushort)(4 * r.Next(4)));
                if (r.Next(2) == 0) p.WriteWord(L.FieldAnimFrames, 0);
            });
            string who = Who(h);
            int pl = h.D.S8(L.ActivePlayer);
            uint held = h.D.U32(L.Robot3C98 + 4 * pl);
            if (n % 2 == 0)
            {
                CombatMoves.HoldFire(h.D);
                h.Original.CallWithBudget(Budget, Seg, 0x1CD1);
                h.AssertSame($"1CD1 case {n} {who}", 0);
                Count(counts, $"hold-{(held + 1 is 0x19 or 0x32 ? "pose" : "count")}");
            }
            else
            {
                byte mode = h.D.U8(L.RobotPhaseMode + pl);
                CombatMoves.ReleaseFire(h.D, h.Commands);
                h.Original.CallWithBudget(Budget, Seg, 0x0548);
                h.AssertSame($"0548 case {n} {who}", 0);
                Count(counts, held == 0 ? "none" : held < 0x19 ? "laser" : held < 0x32 ? "rocket"
                    : h.D.U8(L.RobotPhaseMode + pl) == 0x0F && mode != 0x0F ? "leave" : "action");
            }
        }
        AssertReached(counts, "hold-pose", "hold-count", "none", "laser", "rocket", "leave", "action");
    }

    // [DIFFERENTIAL] 0EDE:0A37
    // [DIFFERENTIAL] 0EDE:2346
    [GameDataFact]
    public void Fire_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 800; n++)
        {
            var r = Begin(h, 0x0A37 + n, (p, q) =>
            {
                if (q.Next(3) != 0) Words(p, q, L.ShotState, _ => 0);
                if (q.Next(3) != 0) Words(p, q, L.LaserCooldown, _ => 0);
                if (q.Next(2) == 0) // enemies on the field near the robot
                    for (int i = 0; i < 4; i++)
                    {
                        p.WriteByte((ushort)(L.RobotPhaseMode + i), 0x10);
                        p.WriteWord((ushort)(L.RobotCellX + 2 * i), (ushort)q.Next(0, 26));
                        p.WriteWord((ushort)(L.RobotCellY + 2 * i), (ushort)q.Next(0, 26));
                    }
            });
            string who = Who(h);
            sbyte weapon = (sbyte)(r.Next(8) == 0 ? r.Next(-128, 128) : r.Next(2));
            CombatMoves.Fire(h.D, weapon, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, 0x0A37, (ushort)(byte)weapon);
            h.AssertSame($"0A37({weapon}) case {n} {who}", 0);
            Count(counts, h.Commands.Count == 0 ? "refused" : weapon == 0 ? "laser" : "rocket");
            if (weapon != 0 && h.Commands.Count == 0 && h.D.U8(L.RocketTarget + h.D.S8(L.ActivePlayer)) == 0xFF) Count(counts, "no-target");
        }
        AssertReached(counts, "refused", "laser", "rocket", "no-target");
    }

    // [DIFFERENTIAL] 0EDE:09EA
    // [DIFFERENTIAL] 1E7E:09FD
    [GameDataFact]
    public void Field_action_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        var counts = new Dictionary<string, int>();
        for (int n = 0; n < 1500; n++)
        {
            Begin(h, 0x09EA + n, (p, r) =>
            {
                int pl = (sbyte)p.ReadByte(L.ActivePlayer);
                p.WriteWord((ushort)(L.RobotDirection + 2 * pl), (ushort)(r.Next(4) == 0 ? r.Next(16) : 4 * r.Next(4)));
                if (pl != 4) p.WriteByte((ushort)(L.Robot377C + pl), (byte)r.Next(3));
                if (r.Next(3) != 0) p.WriteWord(L.FieldAnimFrames, (ushort)(r.Next(4) == 0 ? -r.Next(3) : 0));
                p.WriteWord((ushort)(L.RobotCellX + 2 * pl), (ushort)r.Next(-3, 28));
                p.WriteWord((ushort)(L.RobotCellY + 2 * pl), (ushort)r.Next(-3, 28));
                for (int i = 0; i < 64; i++) p.WriteByte((ushort)(BattleFieldLayout.Plan + i), (byte)(r.Next(10) switch { < 5 => 0, < 7 => 1, < 9 => 2, _ => 3 }));
            });
            string who = Who(h);
            if (n % 2 == 0)
            {
                bool port = PortTimeLimit.Run(() => CombatMoves.StartFieldAnimation(h.D), "1E7E:09FD");
                byte al = (byte)h.Original.CallWithBudget(Budget, 0x1E7E, 0x09FD).Ax;
                Assert.True(al == (port ? 1 : 0), $"09FD case {n} {who}: original {al}, port {port}");
                h.AssertSame($"09FD case {n} {who}", 0);
                Count(counts, port ? $"start{Math.Min(h.D.S16(L.FieldAnimFrames) / 3, 3)}" : "refused");
            }
            else
            {
                PortTimeLimit.Run(() => CombatMoves.FieldAction(h.D, h.Commands), "0EDE:09EA");
                h.Original.CallWithBudget(Budget, Seg, 0x09EA);
                h.AssertSame($"09EA case {n} {who}", 0);
                Count(counts, h.Commands.Count switch { 0 => "nothing", 1 => "action", _ => "last-action" });
            }
        }
        AssertReached(counts, "refused", "start1", "start2", "start3", "nothing", "action", "last-action");
    }

    // [DIFFERENTIAL] 0EDE:225F
    [GameDataFact]
    public void ShowRobot_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 200; n++)
        {
            Begin(h, 0x225F + n);
            string who = Who(h);
            CombatMoves.ShowRobot(h.D, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, 0x225F);
            h.AssertSame($"225F case {n} {who}", 0);
        }
    }

    /// <summary>
    /// #354 (R11ZG-3): 21AF:0412 on the data segment for the players 0…3 of a real battle, with the restore records DS:33E4…3423
    /// filled (in a running battle they hold the saved backgrounds of the last frame; the random states above leave them 0):
    /// the core must clear both records of the object, so leaving out either clearing turns this test red for p = 0…3 too.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:225F
    // [DIFFERENTIAL] 0EDE:2346
    [GameDataFact]
    public void Show_objects_clear_the_restore_records_of_players_0_to_3()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 80; n++)
        {
            Begin(h, 0x0412 + n, (p, r) =>
            {
                p.WriteByte(L.ActivePlayer, (byte)(n % 4));
                for (int i = 0; i < 0x40; i++) p.WriteByte((ushort)(M.ObjectRestoreRecords + i), (byte)r.Next(1, 256));
            });
            string who = Who(h);
            bool robot = n % 8 < 4;
            if (robot) CombatMoves.ShowRobot(h.D, h.Commands);
            else CombatMoves.ShowShot(h.D, h.Commands);
            h.Original.CallWithBudget(Budget, Seg, robot ? (ushort)0x225F : (ushort)0x2346);
            h.AssertSame($"{(robot ? "225F" : "2346")} #354 case {n} {who}", 0);
            int obj = robot ? n % 4 + 4 : n % 4;
            for (int i = 0; i < 8; i++)
                Assert.Equal(0, h.D.U8(M.ObjectRestoreRecords + 8 * obj + i));
        }
    }
}
