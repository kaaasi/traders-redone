using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Phases;

namespace Traders.Tests.Ai;

/// <summary>
/// The default game (four computers) in the RefEmu with ROBOT BATTLE switched on (DS:411A = 1 at the start of week 0) through
/// <see cref="Weeks"/> robot weeks, with hooks on both entries of the purchase AI 16D6 (docs/routines/16D6_000E_roboterkauf_ki.md).
/// At every entry of 16D6:000E (called from 1C68:00CB) and 16D6:06F6 (from 1C68:0127, once per frame of the shop loop) the
/// port runs on a copy of the data segment and is compared with the original at the return address (1C68:00D0 resp.
/// 1C68:012C): the whole DGROUP except the bytes of the timer and keyboard handlers, including DS:10D2, and the number of
/// random() draws. Entry states are kept for the offline variants (<see cref="PlanEntries"/>, <see cref="ControlSamples"/>).
/// To keep the run short the battle part of call 18 is left out: when the purchase 1C68:00A5 returns (1C68:002C) the run
/// continues at 1C68:0069 (<c>pop bp; retf</c>), so later weeks are games without battle results; purchase and AI are the
/// original's. With <c>cycle</c> 2 (DS:08EC at the start of week 0) the robot weeks are the even weeks. Expected values come
/// only from the RefEmu; nothing derived from T.EXE is written to disk (AGENTS.md 2.1).
/// </summary>
internal sealed class RobotPurchaseGame
{
    public const int Weeks = 4;

    public sealed record Entry(int Week, byte[] Data)
    {
        public Dgroup Copy() => new((byte[])Data.Clone());
    }

    private sealed record Pending(string Label, ushort Ip, ushort Sp, byte[]? Expected, long DrawsAtEntry, long PortDraws);

    public static readonly Lazy<RobotPurchaseGame> Cycle1 = new(() => new RobotPurchaseGame(1, iq: null));

    /// <summary>Second game: robot weeks every second week and computer IQ 0 (DIM) instead of the default.</summary>
    public static readonly Lazy<RobotPurchaseGame> Cycle2Dim = new(() => new RobotPurchaseGame(2, iq: 0));

    /// <summary>Entry states of 16D6:000E, one per robot week.</summary>
    public List<Entry> PlanEntries { get; } = [];

    /// <summary>Every <see cref="SampleEvery"/>-th entry state of 16D6:06F6.</summary>
    public List<Entry> ControlSamples { get; } = [];

    public const int SampleEvery = 25;

    /// <summary>Data segment at the return of 16D6:000E per robot week (the state after the AI, for the multi-round probe).</summary>
    public List<byte[]> PlanExits { get; } = [];

    /// <summary>Weeks in which the robot phase ran.</summary>
    public List<int> RobotWeeks { get; } = [];

    /// <summary>Compared calls per entry.</summary>
    public int PlanCompared { get; private set; }

    public int ControlCompared { get; private set; }

    /// <summary>random() draws in the original during 16D6:000E per robot week.</summary>
    public List<long> PlanDraws { get; } = [];

    public List<string> Differences { get; } = [];

    private static bool InterruptOwned(int offset) =>
        RefEmuWeekOracle.InterruptOwned.Any(r => offset >= r.Offset && offset < r.Offset + r.Length);

    private RobotPurchaseGame(byte cycle, short? iq)
    {
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        Assert.True(p.RunToWeekStart(0, 600), "week 0 not reached");
        p.WriteByte(DgroupLayout.RobotBattle, 1);
        p.WriteByte(DgroupLayout.RobotCycle, cycle);
        if (iq is short v) p.WriteWord(DgroupLayout.ComputerIq, (ushort)v);

        var m = p.Machine;
        ushort ai = p.Segment(0x16D6), purchase = p.Segment(0x1C68);
        long draws = 0;
        m.AddCodeHook(p.Segment(0x21FD), 0x01BA, _ => draws++);
        var pending = new List<Pending>();
        int controls = 0;

        byte[] Data() => p.DataSegment().AsSpan(0, DgroupLayout.Size).ToArray();

        void Enter(bool plan)
        {
            var data = Data();
            int week = p.Week;
            ushort ip = m.Mem.Read16(m.Cpu.Ss, m.Cpu.Sp);
            if (plan)
            {
                PlanEntries.Add(new Entry(week, data));
                RobotWeeks.Add(week);
            }
            else if (controls++ % SampleEvery == 0) ControlSamples.Add(new Entry(week, data));
            string label = plan ? $"000E week {week}" : $"06F6 week {week} call {controls}";
            byte[]? expected = null;
            try
            {
                var d = new Dgroup((byte[])data.Clone());
                var random = new OriginalRandom(new RecordedClock([]), d.U32(DgroupLayout.RandomSeed));
                if (plan) RobotPurchase.Plan(d, random);
                else RobotPurchase.Control(d);
                d.Set(DgroupLayout.RandomSeed, random.Seed);
                expected = d.Bytes;
                pending.Add(new Pending(label, ip, (ushort)(m.Cpu.Sp + 4), expected, draws, random.Calls));
            }
            catch (Exception e)
            {
                Differences.Add($"{label}: port threw {e.GetType().Name}: {e.Message}");
                pending.Add(new Pending(label, ip, (ushort)(m.Cpu.Sp + 4), null, draws, 0));
            }
        }

        void Return(bool plan)
        {
            int i = pending.FindLastIndex(x => x.Ip == m.Cpu.IP && x.Sp == m.Cpu.Sp);
            if (i < 0) return;
            var c = pending[i];
            pending.RemoveAt(i);
            if (c.Expected is null) return;
            var original = Data();
            if (plan)
            {
                PlanExits.Add(original);
                PlanDraws.Add(draws - c.DrawsAtEntry);
            }
            var diff = Enumerable.Range(0, DgroupLayout.Size).Where(x => original[x] != c.Expected[x] && !InterruptOwned(x)).Take(6)
                .Select(x => $"DS:{x:X4} original {original[x]:X2} port {c.Expected[x]:X2}").ToList();
            if (diff.Count > 0) Differences.Add($"{c.Label}: " + string.Join(", ", diff));
            if (draws - c.DrawsAtEntry != c.PortDraws)
                Differences.Add($"{c.Label}: draws original {draws - c.DrawsAtEntry}, port {c.PortDraws}");
            if (plan) PlanCompared++;
            else ControlCompared++;
        }

        m.AddCodeHook(ai, 0x000E, _ => Enter(plan: true));
        m.AddCodeHook(ai, 0x06F6, _ => Enter(plan: false));
        m.AddCodeHook(purchase, 0x00D0, _ => Return(plan: true));
        m.AddCodeHook(purchase, 0x012C, _ => Return(plan: false));
        // after the purchase 1C68:00A5: skip the decision and the battle, continue at `pop bp; retf` of 1C68:000B
        m.AddCodeHook(purchase, 0x002C, mm => mm.Cpu.IP = 0x0069);

        int lastWeek = cycle * Weeks;
        for (int w = 1; w <= lastWeek; w++)
            Assert.True(p.RunToWeekStart(w, 1800), $"week {w} not reached (at week {p.Week}, {m.Seconds:F0} s emulated)");
        if (pending.Count > 0) Differences.Add($"{pending.Count} calls without return, first {pending[0].Label}");
    }
}
