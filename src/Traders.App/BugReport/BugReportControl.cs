using Traders.App.Input;

namespace Traders.App.BugReport;

/// <summary>
/// F12 (#486): stands between the keyboard and the game. The game gets the keys until F12 opens the bug report window; then the game is held
/// (<see cref="HostLoop.Hold"/>) and gets nothing. After the window has closed a key only reaches the game again once it was released, and the
/// keys held before the window opened count as released.
/// </summary>
// [APPROX] bewusste Erweiterung, Nutzer 24.12.2026 (#486): not in the original. Without F12 the game runs as before.
/// <param name="surroundings">Program and computer, asked for when F12 is pressed.</param>
/// <param name="clipboard">The text of the clipboard.</param>
/// <param name="now">Date and time of a report.</param>
public sealed class BugReportControl(HostLoop loop, ProgramHost? program, BugReportRecorder recorder, Func<ReportSurroundings> surroundings,
    ReportStore store, Func<string> clipboard, Func<DateTime> now)
{
    public const KeyPosition OpenKey = KeyPosition.F12;

    private readonly HashSet<KeyPosition> _blocked = [];
    private Report? _report;
    private bool _openKeyHeld, _wasActive;

    /// <summary>The open window, or null.</summary>
    public ReportWindow? Window { get; private set; }

    /// <summary>A character typed.</summary>
    public void Type(char c) => Window?.Type(c);

    /// <summary>One update of the host.</summary>
    /// <param name="active">The host's window has the keyboard.</param>
    /// <param name="pressed">Keys held now: the window gets their labels, the game their places (#490).</param>
    /// <param name="elapsed">Time since the update before.</param>
    /// <param name="game">Runs the game's update with the keys it gets; not called while the window is open.</param>
    public void Update(bool active, HeldKeys pressed, TimeSpan elapsed, Action<IReadOnlyCollection<KeyPosition>> game)
    {
        if (!active) pressed = HeldKeys.None;
        bool openKey = pressed.Positions.Contains(OpenKey);
        if (Window is { } window)
        {
            if (active && !_wasActive) window.Return(pressed.Labels);
            switch (window.Update(pressed.Labels, elapsed))
            {
                case ReportAction.Save: Save(window); break;
                case ReportAction.Close: Close(pressed.Positions); break;
            }
        }
        else
        {
            _blocked.IntersectWith(pressed.Positions);
            game([.. pressed.Positions.Where(k => k != OpenKey && !_blocked.Contains(k))]);
            // a key already held when the window gets the keyboard is no press
            if (openKey && !_openKeyHeld && _wasActive)
            {
                Open(pressed.Labels);
                game([]); // the held game does nothing; its keys are released
            }
        }
        _openKeyHeld = openKey;
        _wasActive = active;
    }

    private void Open(IReadOnlyCollection<Microsoft.Xna.Framework.Input.Keys> pressed)
    {
        loop.Hold();
        _report = Report.Take(loop, program, recorder, surroundings(), now());
        Window = new ReportWindow(_report.Picture.Rgba(), _report.Place, clipboard, pressed);
    }

    private void Save(ReportWindow window)
    {
        StoredReport stored;
        try
        {
            stored = store.Save(_report!.FolderName, _report.Files(window.Field.Text));
        }
        catch (Exception e) // whatever goes wrong here must not take the game and the text with it
        {
            stored = new StoredReport(null, $"{e.GetType().Name}: {e.Message}");
        }
        window.Error = stored.Error;
        window.SavedTo = stored.Folder;
        recorder.Messages.WriteLine(stored.Folder is null ? $"Fehlerbericht nicht gespeichert: {stored.Error}" : $"Fehlerbericht gespeichert: {stored.Folder}");
    }

    private void Close(IReadOnlyCollection<KeyPosition> pressed)
    {
        _blocked.Clear();
        _blocked.UnionWith(pressed);
        Window = null;
        _report = null;
        loop.Release();
    }
}
