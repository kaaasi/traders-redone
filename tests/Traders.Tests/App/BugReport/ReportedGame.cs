using System.Reflection;
using System.Text.Json;
using Traders.App;
using Traders.App.BugReport;
using Traders.Core;
using Traders.Core.Phases;
using Traders.Core.State;

namespace Traders.Tests.App.BugReport;

/// <summary>
/// Goes on with the game of a bug report (#486, docs/prozess/fehlerbericht-auswerten.md): a fresh host with the report's data segment, the
/// week loop at the call that ran when F12 was pressed. The call starts again, so what it had changed already counts twice; up to
/// the week report (call 3) the week starts from its first call, as the original goes on with a saved game, and nothing does.
/// </summary>
internal static class ReportedGame
{
    /// <summary>The data segment of the report in <paramref name="folder"/> (unpacked, #512).</summary>
    public static byte[] DataSegment(string folder) => File.ReadAllBytes(Path.Combine(folder, Report.SegmentFile));

    /// <summary>A host that goes on with the report in <paramref name="folder"/>; its next frame is <see cref="ProgramHost.LastFrame"/> + 1.</summary>
    /// <param name="clock">For a random(0) later on.</param>
    public static ProgramHost Load(string folder, IClockInput clock)
    {
        using var state = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, Report.StateFile)));
        int step = state.RootElement.TryGetProperty("weekStep", out var number) ? number.GetInt32()
            : throw new InvalidOperationException("The report was not taken in a week.");
        if (step <= WeekSteps.ReportCall) step = 1;
        var host = HostArguments.Parse([HostArguments.WithoutComputingTime]).CreateProgram(TestGameData.DosDir, new RecordedClock([1]));
        // the program start sets up texts, fonts and pages; then the menu of this other game is left
        while (host.Machine.NextStep < ProgramLoop.MainMenu) host.Frame(host.LastFrame + 1, []);
        DataSegment(folder).CopyTo(host.Core.Bytes, 0);
        GoOn(host, clock, step);
        return host;
    }

    /// <summary>Puts the program into the week loop, at the start of call <paramref name="step"/> with the data segment as it is.</summary>
    public static void GoOn(ProgramHost host, IClockInput clock, int step)
    {
        var random = new OriginalRandom(clock);
        var machine = new ProgramMachine(host.Core, random, ProgramSteps.All(ProgramInitialisation.AdLib, host.Start, host.Menu, host.Sound),
            host.Week.Handlers, ProgramLoop.WeekLoopStep, host.LastFrame, host.Sound);
        // the core has no way into the middle of a week, and gets none for this
        Set(machine, nameof(ProgramMachine.Status), ProgramStatus.InWeek);
        Set(machine, nameof(ProgramMachine.WeekMachine), new PhaseMachine(host.Core, random, host.Week.Handlers, step, host.LastFrame));
        Set(host, nameof(ProgramHost.Machine), machine);
    }

    private static void Set(object target, string property, object value) =>
        target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public)!.GetSetMethod(nonPublic: true)!.Invoke(target, [value]);
}
