using System.Text.Json;
using Traders.App;
using Traders.App.BugReport;
using Traders.App.Rendering;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Tests.Audio;

namespace Traders.Tests.App.BugReport;

/// <summary>
/// The bug report over two games in one program run (#529): the end check keeps "game over" until its next call, so only the running end screens
/// may be reported as such.
/// </summary>
public sealed class ReportSessionTests
{
    /// <summary>
    /// The first game ends, the second is a new one or a loaded one. Window title (<see cref="Report.Place"/>), heading, name of the file and
    /// <c>gameOver</c> name the running phase: in the end screens "Endbild", in the menu and in the next game before its first end check not.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_the_end_of_a_game_the_report_names_the_running_phase(bool load)
    {
        var s = new HostSession();
        var recorder = new BugReportRecorder(() => new ShownPicture(s.Host.ShownVram, s.Host.ShownDisplayStart, s.Host.ShownDac), new RecentLines(1));
        using var loop = new HostLoop(s.Host, new AudioThreadProbe.ManualTime(), () => null, TextWriter.Null) { Recorder = recorder };

        void Check(string place, string slug, bool gameOver)
        {
            var report = Report.Take(loop, s.Host, recorder, new("0.9.0", "abc", "", "Linux", "Fenster", "Ton", Privacy.Here()), new DateTime(2026, 12, 24));
            var files = report.Files("");
            string text = System.Text.Encoding.UTF8.GetString(files[0].Content);
            using var state = JsonDocument.Parse(files.Single(f => f.Name == Report.StateFile).Content);
            Assert.Equal((place, $"2026-12-24_00-00-00_{slug}", gameOver),
                (report.Place, report.FolderName, state.RootElement.GetProperty("gameOver").GetBoolean()));
            Assert.StartsWith($"# Testbefund: {place}\n", text);
        }

        s.ToMenu(1);
        s.Start(0x12345678, dialogLast: false, MenuKeys.Enter);
        for (long until = s.Next + 200_000; s.Ending is null; s.Frame(s.GameKeys(endWeek: 0)))
            Assert.True(s.Next < until, "the game did not end");
        Check("Woche 0, Endbild", "woche-0-endbild", gameOver: true);
        s.PlayToEnd(endWeek: 0);

        // the frame between the end screens and the menu: main stands at its loop start, which belongs to the menu and not to the program start
        Assert.Equal(ProgramLoop.LoopStart, s.Host.Machine.NextStep);
        Check("Hauptmenü", "hauptmenue", gameOver: false);
        byte[]? save = GameSnapshot.Of(s.Host).Save().File;
        Assert.NotNull(save);
        s.Frame();
        Assert.Equal(ProgramLoop.MainMenu, s.Host.Machine.NextStep);
        Assert.Equal(GameSnapshot.Of(s.Host).Save().File, save);
        s.ToMenu(2);
        Check("Hauptmenü", "hauptmenue", gameOver: false);
        if (load)
        {
            s.Keys(MenuKeys.F8, MenuKeys.S, MenuKeys.Enter);
            Assert.NotNull(s.SaveFile);
            s.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter);
            s.Start(0x5EED0006, dialogLast: true, MenuKeys.Enter, MenuKeys.A);
        }
        else s.Start(0x5EED0006, dialogLast: true, MenuKeys.Enter, MenuKeys.N);

        Assert.True(s.Host.Machine.WeekMachine!.NextStep < WeekSteps.EndCall);
        int week = s.Host.Machine.WeekMachine.Week;
        var (name, slug) = GameSnapshot.OfWeek(s.Host.Machine.WeekMachine.NextStep);
        Check($"Woche {week}, {name}", $"woche-{week}-{slug}", gameOver: false);
    }

    /// <summary>With <c>--original-ende</c> the program ends with the game: the report still says so.</summary>
    [GameDataFact]
    public void The_ended_program_is_reported_as_game_over()
    {
        var s = new HostSession(returnToMenu: false);
        s.ToMenu(1);
        s.Start(0x12345678, dialogLast: false, MenuKeys.Enter);
        s.PlayToEnd(endWeek: 0);
        for (long until = s.Next + 1000; s.Host.Machine.Status != ProgramStatus.Ended; s.Frame())
            Assert.True(s.Next < until, "the program did not end");
        var json = GameSnapshot.Of(s.Host).ToJson((0, 0, 0), "0.9.0", "abc");
        using var state = JsonDocument.Parse(json);
        Assert.True(state.RootElement.GetProperty("gameOver").GetBoolean());
        Assert.Equal("programmende", GameSnapshot.Of(s.Host).Phase.Slug);
    }

    /// <summary>A program left in the menu after the end of a game ended with the menu, not with the game.</summary>
    [GameDataFact]
    public void The_program_left_in_the_menu_after_a_game_is_not_reported_as_game_over()
    {
        var s = new HostSession();
        s.ToMenu(1);
        s.Start(0x12345678, dialogLast: false, MenuKeys.Enter);
        s.PlayToEnd(endWeek: 0);
        s.ToMenu(2);
        s.Keys(MenuKeys.Q);
        Assert.Equal((ProgramStatus.Ended, true), (s.Host.Machine.Status, s.Host.GameOver));
        var snapshot = GameSnapshot.Of(s.Host);
        Assert.Equal((false, "programmende"), (snapshot.GameOver, snapshot.Phase.Slug));
    }
}
