using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Phase;
using Traders.Core.State;
using Traders.Tests.Robots.Purchase;

namespace Traders.Tests.App;

/// <summary>
/// The host with the robot phase played (the default since R11, decision F1 = A; R10 lane roboter part 3, R11 lane kampf part
/// 3): call 18 runs in the core (<see cref="RobotPhaseStep"/> with the battle <see cref="BattleStep"/>) with the scenes of the
/// shop, the battle field, the lineup and the battle, against the original.
/// </summary>
public class HostRobotPhaseDifferentialTests
{
    /// <summary>
    /// [DIFFERENTIAL] 1C68:000B – the whole host run without a window (start, main menu, new game with four computers) with the
    /// robot battle switched on at the start of week 0 (DS:411A = 1, cycle DS:08EC = 1; on the original's side at the call site
    /// of call 1 of week 0, no reader before call 18): in week 0 the computers buy without a battle; in week 1 they buy parts,
    /// the battle field, the lineup and the battle 0EDE:0009 with the follow-up 0535:06CE follow, and the week runs on. After the
    /// end check of week 0 the target DS:08F4 is set to 0 on both sides, so the end check of week 1 ends the game; the end
    /// screens run up to the any-key wait, RETURN, teardown 1777:018C (menu switch off). There the data segment (outside the
    /// bytes of the output layers, the interrupt handlers and the picture cache) and the picture shown equal the original's.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009
    [GameDataFact]
    public void Host_plays_the_robot_phase_with_the_battle_like_the_original()
    {
        bool set = false;
        var host = ProgramHostTests.PlayToHalt(skipRobotPhase: false, (h, _) =>
        {
            if (set || h.Machine.WeekMachine is not { Week: 0 }) return;
            h.Core.Set(DgroupLayout.RobotBattle, (byte)1);
            h.Core.Set(DgroupLayout.RobotCycle, (byte)1);
            set = true;
        }, returnToMenu: false, originalRobots: true, endInWeek1: true);
        var week = host.Machine.WeekMachine!;
        Assert.Equal(1, week.Week);
        Assert.True(host.GameOver);
        Assert.Null(host.Halt);
        var robots = host.Robots!;
        Assert.False(robots.Halted);
        Assert.Equal(2, robots.Played);
        Assert.Equal(true, robots.Fights);
        Assert.Equal(RobotPhasePart.Battle, robots.Parts[^1].Part);
        Assert.Null(host.RobotSkip);
        Assert.Null(host.Deviation);
        Assert.False(host.Combat.Presenting);

        // the end screens up to the key wait, a key, the teardown
        var ending = Assert.IsType<Traders.Core.Ending.EndingStep>(host.Screens.Ending!.Current);
        long f = host.LastFrame + 1;
        for (long until = f + 60_000; f < until && ending.Polls == 0; f++) host.Frame(f, []);
        Assert.True(ending.Polls > 0, "the end screens did not reach the key wait");
        for (int i = 0; i < 6; i++) host.Frame(f++, [MenuKeys.Enter]);
        for (long until = f + 100; f < until && host.Machine.Status != ProgramStatus.Ended; f++) host.Frame(f, []);
        Assert.Equal(ProgramStatus.Ended, host.Machine.Status);
        Assert.Equal(0, host.Machine.ExitCode);

        var (p, loaded) = ProgramHostTests.StartOriginal();
        var m = p.Machine;
        ushort loop = p.Segment(WeekLoop.Segment), call1 = WeekLoop.Step(1).Site, call20 = WeekLoop.Step(WeekSteps.EndCall + 1).Site,
            battle = p.Segment(0x0EDE);
        int battles = 0;
        m.AddCodeHook(battle, 0x0009, _ => battles++);
        m.AddCodeHook(p.Segment(0x27C6), 0x00D2, mm => mm.ScheduleKey(mm.Seconds + 0.1, MenuKeys.Enter, 6 / 70.0));
        void RunTo(ushort site, string what)
        {
            m.Run(80_000_000_000, mm => mm.Cpu.Cs == loop && mm.Cpu.IP == site);
            Assert.True(m.Cpu.Cs == loop && m.Cpu.IP == site, $"original did not reach {what} (week {p.Week})");
        }
        RunTo(call1, "call 1");
        Assert.Equal(0, p.Week);
        p.WriteByte(DgroupLayout.RobotBattle, 1);
        p.WriteByte(DgroupLayout.RobotCycle, 1);
        RunTo(call20, "call 20 of week 0");
        Assert.Equal(0, p.Week);
        m.Mem.Write16(p.Dgroup, DgroupLayout.Target, (ushort)ProgramHostTests.EndTarget);
        m.Mem.Write16(p.Dgroup, DgroupLayout.Target + 2, (ushort)(ProgramHostTests.EndTarget >> 16));
        RunTo(ProgramLoop.TeardownSite, "the teardown");
        Assert.Equal(1, battles);
        Assert.Equal(2, p.Week); // 20B3:0071 counts the week of the end once more
        ProgramHostTests.AssertSame(host, p, loaded, [.. RobotShopFrameHarness.Owned.Select(r => (r.Offset, r.Length))]);
    }
}
