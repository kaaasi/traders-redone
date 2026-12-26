using Microsoft.Xna.Framework.Input;
using Traders.App.Rendering;

namespace Traders.App.BugReport;

/// <summary>What the user wants after an update of the window.</summary>
public enum ReportAction
{
    None,
    Save,
    Close,
}

/// <summary>
/// The bug report window (#486) without the host's window: takes the keys held and the characters typed, holds the text and draws itself on
/// a <see cref="Canvas"/> for a window of any size. Ctrl+Enter saves, Esc closes; after saving it shows the ZIP file until a key is pressed.
/// </summary>
/// <param name="picture">The held picture (320 × 200, window pixels).</param>
/// <param name="place">Week and phase for the title.</param>
/// <param name="clipboard">The text of the clipboard.</param>
/// <param name="held">Keys already held: they count once they are pressed again.</param>
public sealed class ReportWindow(uint[] picture, string place, Func<string> clipboard, IEnumerable<Keys> held)
{
    public const string Hint = "Strg+Enter speichern · Esc abbrechen";

    /// <summary>Time a key is held before it repeats, time between two repeats.</summary>
    public static readonly TimeSpan RepeatDelay = TimeSpan.FromSeconds(0.4), RepeatEvery = TimeSpan.FromSeconds(0.035);

    /// <summary>
    /// Time after the keyboard has come back (<see cref="Return"/>) in which no key closes the window: a key held meanwhile may be reported only with its
    /// next repeat (Windows), and closing cannot be undone.
    /// </summary>
    // [APPROX] Host choice: the usual delay of Windows before the first repeat; a key held since before that repeats every few hundredths of a second.
    public static readonly TimeSpan ReturnTime = TimeSpan.FromSeconds(0.5);

    private static readonly uint Shade = 0xA0000000, Panel = Canvas.Rgb(24, 28, 40), Border = Canvas.Rgb(120, 140, 190), Paper = Canvas.Rgb(10, 12, 18),
        Ink = Canvas.Rgb(235, 235, 235), Quiet = Canvas.Rgb(165, 175, 200), Title = Canvas.Rgb(255, 214, 110), Warning = Canvas.Rgb(255, 130, 110),
        Good = Canvas.Rgb(140, 225, 150);

    private readonly HashSet<Keys> _held = [.. held];
    private Keys? _repeating;
    private TimeSpan _untilRepeat, _blink, _sinceReturn = ReturnTime;
    private int _top;

    public TextField Field { get; } = new();

    /// <summary>Why the report could not be saved; the text is still there.</summary>
    public string? Error { get; set; }

    /// <summary>ZIP file of the saved report, null while the text is written.</summary>
    public string? SavedTo { get; set; }

    /// <summary>A character typed (<c>Window.TextInput</c>); control characters come as keys.</summary>
    public void Type(char c)
    {
        if (SavedTo is not null || char.IsControl(c)) return;
        Field.Insert(c.ToString());
        _blink = TimeSpan.Zero;
    }

    /// <summary>The window has the keyboard again: the keys held now count once they are pressed again.</summary>
    public void Return(IReadOnlyCollection<Keys> keys)
    {
        _held.Clear();
        _held.UnionWith(keys);
        _repeating = null;
        _sinceReturn = TimeSpan.Zero;
    }

    /// <summary>One update with the keys held now.</summary>
    public ReportAction Update(IReadOnlyCollection<Keys> keys, TimeSpan elapsed)
    {
        _blink += elapsed;
        bool mayClose = _sinceReturn >= ReturnTime;
        if (!mayClose) _sinceReturn += elapsed;
        var pressed = keys.Where(k => !_held.Contains(k)).ToList();
        _held.Clear();
        _held.UnionWith(keys);
        if (SavedTo is not null) return pressed.Count > 0 && mayClose ? ReportAction.Close : ReportAction.None;
        // Alt Gr is Ctrl + Alt on Windows
        bool control = (_held.Contains(Keys.LeftControl) || _held.Contains(Keys.RightControl)) && !_held.Contains(Keys.LeftAlt) && !_held.Contains(Keys.RightAlt);
        foreach (var key in pressed)
        {
            if (key == Keys.Escape && mayClose) return ReportAction.Close;
            if (key == Keys.Enter && control) return ReportAction.Save;
            if (key == Keys.V && control) Field.Insert(clipboard());
            else if (!Edit(key)) continue;
            (_repeating, _untilRepeat, _blink) = (key, RepeatDelay, TimeSpan.Zero);
        }
        if (_repeating is not { } repeating) return ReportAction.None;
        if (!_held.Contains(repeating) || repeating == Keys.V)
        {
            _repeating = null;
            return ReportAction.None;
        }
        if (!pressed.Contains(repeating)) _untilRepeat -= elapsed;
        for (int i = 0; _untilRepeat <= TimeSpan.Zero; i++, _untilRepeat += RepeatEvery)
        {
            if (i < 8) Edit(repeating); // not a page of them after a stall
            _blink = TimeSpan.Zero;
        }
        return ReportAction.None;
    }

    private bool Edit(Keys key)
    {
        switch (key)
        {
            case Keys.Enter: Field.Insert("\n"); return true;
            case Keys.Back: Field.Backspace(); return true;
            case Keys.Delete: Field.Delete(); return true;
            case Keys.Left: Field.Move(CursorMove.Left); return true;
            case Keys.Right: Field.Move(CursorMove.Right); return true;
            case Keys.Up: Field.Move(CursorMove.Up); return true;
            case Keys.Down: Field.Move(CursorMove.Down); return true;
            case Keys.Home: Field.Move(CursorMove.LineStart); return true;
            case Keys.End: Field.Move(CursorMove.LineEnd); return true;
            default: return false;
        }
    }

    /// <summary>Window pixels per pixel of the canvas: the text grows with the window and is never smaller than its own pixels.</summary>
    public static int Scale(int width, int height) => Math.Max(1, Math.Min(width / 400, height / 250));

    /// <summary>The window drawn for a host window of this size, <see cref="Scale"/> times smaller.</summary>
    public Canvas Draw(int width, int height)
    {
        const int cell = PixelFont.CellWidth, row = PixelFont.CellHeight;
        int scale = Scale(width, height);
        var canvas = new Canvas(Math.Max(1, (width + scale - 1) / scale), Math.Max(1, (height + scale - 1) / scale));
        canvas.Fill(0, 0, canvas.Width, canvas.Height, Shade);
        int margin = Math.Clamp(Math.Min(canvas.Width, canvas.Height) / 25, 0, 12), pad = Math.Clamp(margin, 2, 6);
        int left = margin + pad, right = canvas.Width - margin - pad, columns = Math.Max(1, (right - left) / cell);

        int Paragraph(string text, int x, int y, int width, uint colour, bool draw = true)
        {
            var lines = Wrap(text, Math.Max(1, width / cell));
            if (draw)
                for (int i = 0; i < lines.Count; i++) canvas.Text(x, y + i * row, lines[i], colour);
            return lines.Count * row;
        }

        if (SavedTo is not null)
        {
            string path = SavedTo;
            const string saved = "Bericht als ZIP-Datei gespeichert:", next = "Weiter mit einer beliebigen Taste. Das Spiel läuft dann an derselben Stelle weiter.";
            int inner = right - left, high = 2 * pad + 2 * row + Paragraph(path, 0, 0, inner, 0, draw: false) + Paragraph(next, 0, 0, inner, 0, draw: false);
            int y = Math.Max(0, (canvas.Height - high) / 2);
            Box(canvas, margin, y, canvas.Width - 2 * margin, high, Panel);
            y += pad;
            y += Paragraph(saved, left, y, inner, Good);
            y += Paragraph(path, left, y, inner, Ink) + row;
            Paragraph(next, left, y, inner, Quiet);
            return canvas;
        }

        Box(canvas, margin, margin, canvas.Width - 2 * margin, canvas.Height - 2 * margin, Panel);
        int top = margin + pad, bottom = canvas.Height - margin - pad;
        bottom -= Paragraph(Hint, 0, 0, right - left, 0, draw: false);
        Paragraph(Hint, left, bottom, right - left, Title);
        if (Error is not null)
        {
            string error = $"Nicht gespeichert, der Text bleibt erhalten: {Error}";
            // at most a third of the window: a long path must not push the text out
            var lines = Wrap(error, columns).Take(Math.Max(1, canvas.Height / 3 / row)).ToList();
            bottom -= lines.Count * row + 2;
            for (int i = 0; i < lines.Count; i++) canvas.Text(left, bottom + i * row, lines[i], Warning);
        }
        bottom -= pad;
        // small windows: first the picture goes, then the title
        const int leastField = 3 * row + 4;
        if (bottom - top - row - 2 >= leastField)
        {
            string title = $"Fehler melden: {place}";
            canvas.Text(left, top, title.AsSpan(0, Math.Min(title.Length, columns)), Title);
            top += row + 2;
        }
        int pictureHeight = Math.Min((bottom - top) * 2 / 5, 120), pictureWidth = pictureHeight * FramePresenter.Width / FramePresenter.Height;
        if (pictureHeight >= 30 && bottom - top - pictureHeight - pad >= leastField && pictureWidth < right - left)
        {
            canvas.Picture(left, top, pictureWidth, pictureHeight, picture, FramePresenter.Width, FramePresenter.Height);
            canvas.Frame(left - 1, top - 1, pictureWidth + 2, pictureHeight + 2, Border);
            int x = left + pictureWidth + 8, y = top, beside = right - x;
            foreach (string text in new[]
                     {
                         "Das Spiel ist angehalten.", "Was ist passiert? Was hätte das Original getan?",
                         "Bild, Spielzustand, Tasten und Ton-Log werden mitgespeichert.",
                     })
            {
                int high = Paragraph(text, x, y, beside, Quiet, draw: false);
                if (beside < 12 * cell || y + high > top + pictureHeight) break;
                Paragraph(text, x, y, beside, Quiet);
                y += high + 3;
            }
            top += pictureHeight + pad;
        }

        Box(canvas, left, top, right - left, bottom - top, Paper);
        // one cell on the right for the cursor behind a full line
        Field.Columns = Math.Max(1, (right - left - 6) / cell - 1);
        int rows = Math.Max(1, (bottom - top - 4) / row);
        var (line, column) = Field.CursorPlace;
        _top = Math.Clamp(_top, Math.Max(0, line - rows + 1), line);
        _top = Math.Min(_top, Math.Max(0, Field.Lines.Count - rows));
        string all = Field.Text;
        for (int i = 0; i < rows && _top + i < Field.Lines.Count; i++)
        {
            var (start, length) = Field.Lines[_top + i];
            canvas.Text(left + 3, top + 3 + i * row, all.AsSpan(start, length), Ink);
        }
        if (_blink.TotalSeconds % 1 < 0.6) canvas.Fill(left + 2 + column * cell, top + 2 + (line - _top) * row, 1, row - 1, Title);
        return canvas;
    }

    private static void Box(Canvas canvas, int x, int y, int width, int height, uint colour)
    {
        canvas.Fill(x, y, width, height, colour);
        canvas.Frame(x, y, width, height, Border);
    }

    /// <summary><paramref name="text"/> in lines of at most so many characters, broken at spaces where there are any.</summary>
    internal static List<string> Wrap(string text, int columns)
    {
        var field = new TextField { Columns = columns };
        field.Insert(text);
        return [.. field.Lines.Select(l => text.Substring(l.Start, l.Length))];
    }
}
