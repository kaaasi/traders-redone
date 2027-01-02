using Traders.App;
using Traders.Core;
using Traders.Core.Phases;

namespace Traders.Tests.App;

/// <summary>
/// The host's command line (<see cref="HostArguments"/>, P3 #194 of review r7-ende-host): the robot switch is off unless
/// <c>--ohne-roboter</c> is given (decision F1 = A of R11; <c>--original-roboter</c> is the default's synonym, the last of the
/// two counts), the menu switch on unless <c>--original-ende</c> is given (decision F3 = B of R9), and the program run made from
/// the arguments follows them.
/// </summary>
public class HostArgumentsTests
{
    /// <summary>Counter-check: the option ignored (switch always off) or the default on → red.</summary>
    [Theory]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--original-roboter" }, false)]
    [InlineData(new[] { "--ohne-roboter" }, true)]
    [InlineData(new[] { "dos", "--scale", "2", "--ohne-roboter", "--aspect" }, true)]
    [InlineData(new[] { "--ohne-roboter", "--original-roboter" }, false)]
    [InlineData(new[] { "--original-roboter", "--ohne-roboter" }, true)]
    [InlineData(new[] { "--scale", "2", "dos" }, false)]
    public void The_robot_switch_is_on_only_with_ohne_roboter(string[] args, bool skip)
    {
        var a = HostArguments.Parse(args);
        Assert.Equal(skip, a.SkipRobotPhase);
    }

    /// <summary>Counter-check: the option ignored (switch always on) or the default off → red.</summary>
    [Theory]
    [InlineData(new string[0], true, false)]
    [InlineData(new[] { "--original-ende" }, false, false)]
    [InlineData(new[] { "dos", "--original-ende", "--ohne-roboter" }, false, true)]
    [InlineData(new[] { "--ohne-roboter", "dos" }, true, true)]
    public void The_menu_switch_is_on_unless_original_end_is_given(string[] args, bool menu, bool skip)
    {
        var a = HostArguments.Parse(args);
        Assert.Equal(menu, a.ReturnToMenu);
        Assert.Equal(skip, a.SkipRobotPhase);
    }

    [Fact]
    public void The_other_options_and_the_directory_are_read()
    {
        var a = HostArguments.Parse(["--scale", "12", "--aspect", "--frames", "70", "--original-roboter", "gamedata/dos"]);
        Assert.Equal("gamedata/dos", a.Directory);
        Assert.Equal(8, a.Options.Scale);
        Assert.True(a.Options.AspectCorrection);
        Assert.Equal(70, a.Options.MaxFrames);
        Assert.False(a.SkipRobotPhase);
        var none = HostArguments.Parse([]);
        Assert.Null(none.Directory);
        Assert.Equal(new HostOptions(), none.Options);
    }

    /// <summary>
    /// The program run made from the arguments: by default (and with <c>--original-roboter</c>) call 18 is the core's
    /// <see cref="Traders.Core.Robots.Phase.RobotPhaseStep"/> with the battle (HostRobotPhaseDifferentialTests), with
    /// <c>--original-ende</c> no return to the menu, with both no deviation is noted; with <c>--ohne-roboter</c> call 18 is the
    /// host's <see cref="Traders.App.Deviations.RobotPhaseSkip"/>; without <c>--original-ende</c> the host has its
    /// <see cref="Traders.App.Deviations.MenuAfterGameOver"/>.
    /// </summary>
    [GameDataFact]
    public void The_program_run_follows_the_switches()
    {
        var off = HostArguments.Parse([HostArguments.OriginalRobots, HostArguments.OriginalEnd])
            .CreateProgram(TestGameData.DosDir, new RecordedClock([0]));
        Assert.Null(off.RobotSkip);
        Assert.Null(off.MenuReturn);
        Assert.Null(off.Deviation);
        Assert.IsType<Traders.Core.Robots.Phase.RobotPhaseStep>(off.Week.Handlers[WeekSteps.RobotCall]);
        Assert.Same(off.Robots, off.Week.Handlers[WeekSteps.RobotCall]);

        var robots = HostArguments.Parse([HostArguments.OriginalRobots]).CreateProgram(TestGameData.DosDir, new RecordedClock([0]));
        Assert.Null(robots.RobotSkip);
        Assert.NotNull(robots.Robots);
        Assert.NotNull(robots.MenuReturn);
        Assert.DoesNotContain("robot", robots.Deviation);

        var end = HostArguments.Parse([HostArguments.OriginalEnd]).CreateProgram(TestGameData.DosDir, new RecordedClock([0]));
        Assert.Null(end.MenuReturn);
        Assert.DoesNotContain("menu", end.Deviation);

        var played = HostArguments.Parse([]).CreateProgram(TestGameData.DosDir, new RecordedClock([0]));
        Assert.Null(played.RobotSkip);
        Assert.IsType<Traders.Core.Robots.Phase.RobotPhaseStep>(played.Week.Handlers[WeekSteps.RobotCall]);
        Assert.DoesNotContain("robot", played.Deviation);

        var on = HostArguments.Parse([HostArguments.WithoutRobots]).CreateProgram(TestGameData.DosDir, new RecordedClock([0]));
        Assert.Contains("robot", on.Deviation);
        Assert.Contains("menu", on.Deviation);
        Assert.Same(on.RobotSkip, on.Week.Handlers[WeekSteps.RobotCall]);
        Assert.NotNull(on.MenuReturn);
    }

    /// <summary>Counter-check: option ignored (flag always false) or default true → red.</summary>
    [Theory]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--version" }, true)]
    [InlineData(new[] { "dos", "--scale", "2", "--version" }, true)]
    public void The_version_switch_is_on_only_with_version(string[] args, bool show)
    {
        Assert.Equal(show, HostArguments.Parse(args).ShowVersion);
    }

    /// <summary>The version comes from the assembly version set in <c>Directory.Build.props</c> (release 0.92.0); title text is major.minor.</summary>
    [Fact]
    public void The_version_text_is_the_release_version()
    {
        Assert.Equal("0.92.0", HostArguments.VersionText);
        Assert.Equal("0.92", HostArguments.ShortVersionText);
    }

    /// <summary>
    /// #429: the computing time of the original is on unless <c>--ohne-rechenzeit</c> is given, and the program the window host
    /// runs then has it (<see cref="ProgramHost.Time"/>). Counter-check: option ignored or default false → red.
    /// </summary>
    [Theory]
    [InlineData(new string[0], true)]
    [InlineData(new[] { "--ohne-rechenzeit" }, false)]
    [InlineData(new[] { "dos", "--ohne-rechenzeit", "--aspect" }, false)]
    public void The_computing_time_is_on_unless_switched_off(string[] args, bool on)
    {
        Assert.Equal(on, HostArguments.Parse(args).ComputingTime);
    }

    [GameDataFact]
    public void The_window_host_runs_the_program_with_the_computing_time()
    {
        Assert.NotNull(HostArguments.Parse([]).CreateProgram(TestGameData.DosDir, new RecordedClock([0])).Time);
        Assert.Null(HostArguments.Parse([HostArguments.WithoutComputingTime]).CreateProgram(TestGameData.DosDir, new RecordedClock([0])).Time);
    }
}
