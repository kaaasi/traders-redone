using Traders.Core.Phases;
using Traders.Core.Robots.Phase;
using Traders.Core.State;
using Traders.Tests.Robots.Purchase;

namespace Traders.Tests.App;

/// <summary>
/// The host with <c>--original-roboter</c> (R10 lane roboter part 3, decision F1 = A): call 18 runs in the core
/// (<see cref="RobotPhaseStep"/>) with the scenes of the shop, the battle field and the lineup, and the host halts before the
/// battle 0EDE:0009 (R11), against the original.
/// </summary>
public class HostRobotPhaseDifferentialTests
{
    /// <summary>
    /// [DIFFERENTIAL] 1C68:000B – the whole host run without a window (start, main menu, new game with four computers) with the
    /// robot battle switched on at the start of week 0 (DS:411A = 1, cycle DS:08EC = 1; on the original's side at the call site
    /// of call 1 of week 0, no reader before call 18): in week 0 the computers buy without a battle and the week runs on through
    /// the end check, trade, Fat Mike, purchase and contest; in week 1 they buy parts, the battle field and the lineup follow, and
    /// the host halts at the entry of 0EDE:0009 with its notice. There the data segment (outside the bytes of the output layers,
    /// the interrupt handlers and the picture cache) and the picture shown equal the original's at the entry of 0EDE:0009.
    /// </summary>
    [GameDataFact]
    public void Host_with_the_original_robots_halts_before_the_battle_like_the_original()
    {
        bool set = false;
        var host = ProgramHostTests.PlayToHalt(skipRobotPhase: false, (h, _) =>
        {
            if (set || h.Machine.WeekMachine is not { Week: 0 }) return;
            h.Core.Set(DgroupLayout.RobotBattle, (byte)1);
            h.Core.Set(DgroupLayout.RobotCycle, (byte)1);
            set = true;
        }, originalRobots: true);
        var week = host.Machine.WeekMachine!;
        Assert.Equal(1, week.Week);
        Assert.Equal(WeekSteps.RobotCall, week.NextStep);
        var robots = host.Robots!;
        Assert.True(robots.Halted);
        Assert.Equal(2, robots.Played);
        Assert.Equal(true, robots.Fights);
        Assert.Equal(RobotPhasePart.Battle, robots.Parts[^1].Part);
        Assert.Contains("before the battle", host.Halt);
        Assert.Null(host.RobotSkip);
        Assert.DoesNotContain("robot", host.Deviation);

        var (p, loaded) = ProgramHostTests.StartOriginal();
        var m = p.Machine;
        ushort loop = p.Segment(WeekLoop.Segment), call1 = WeekLoop.Step(1).Site, battle = p.Segment(0x0EDE);
        m.Run(80_000_000_000, mm => mm.Cpu.Cs == loop && mm.Cpu.IP == call1);
        Assert.True(m.Cpu.Cs == loop && m.Cpu.IP == call1 && p.Week == 0, "original did not reach call 1 of week 0");
        p.WriteByte(DgroupLayout.RobotBattle, 1);
        p.WriteByte(DgroupLayout.RobotCycle, 1);
        m.Run(80_000_000_000, mm => mm.Cpu.Cs == battle && mm.Cpu.IP == 0x0009);
        Assert.True(m.Cpu.Cs == battle && m.Cpu.IP == 0x0009, $"original did not reach 0EDE:0009 (week {p.Week})");
        Assert.Equal(1, p.Week);
        ProgramHostTests.AssertSame(host, p, loaded, [.. RobotShopFrameHarness.Owned.Select(r => (r.Offset, r.Length))]);
    }
}
