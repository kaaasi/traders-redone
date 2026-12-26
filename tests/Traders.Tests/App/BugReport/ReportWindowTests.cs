using Microsoft.Xna.Framework.Input;
using Traders.App;
using Traders.App.BugReport;
using Traders.App.Rendering;
using Traders.Vga;

namespace Traders.Tests.App.BugReport;

/// <summary>A probe that only runs when an environment variable is set.</summary>
public sealed class ReportProbeFactAttribute : FactAttribute
{
    public ReportProbeFactAttribute(string variable)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable))) Skip = $"Probe, nur mit {variable}";
    }
}

/// <summary>Font, text field and window of the bug report (#486); no original routine involved, all pictures are test pictures.</summary>
public class ReportWindowTests
{
    private static TextField Field(string text, int columns = 10)
    {
        var f = new TextField { Columns = columns };
        f.Insert(text);
        return f;
    }

    private static string[] Shown(TextField f) => [.. f.Lines.Select(l => f.Text.Substring(l.Start, l.Length))];

    [Fact]
    public void The_font_has_the_characters_of_a_german_report()
    {
        string all = string.Concat(Enumerable.Range(0x20, 0x5F).Select(i => (char)i)) + "ÄÖÜäöüß§°€„“”–—…‚‘’·éÉèàµ×";
        foreach (char c in all) Assert.True(PixelFont.Has(c), $"no glyph for {c}");
        Assert.False(PixelFont.Has('漢'));
        // no two characters look the same (apart from the spaces), none leaves the cell, none but the space is empty
        var seen = new Dictionary<string, char>();
        foreach (char c in all)
        {
            var rows = PixelFont.Rows(c);
            Assert.Equal(PixelFont.GlyphHeight, rows.Length);
            foreach (byte row in rows) Assert.InRange(row, 0, 0x1F);
            Assert.Equal(c == ' ', rows.IndexOfAnyExcept((byte)0) < 0);
            Assert.True(seen.TryAdd(Convert.ToHexString(rows), c), $"{c} looks like {seen.GetValueOrDefault(Convert.ToHexString(rows))}");
        }
        Assert.True(PixelFont.Rows('漢').IndexOfAnyExcept((byte)0) >= 0);
    }

    [Fact]
    public void Text_is_put_in_and_taken_out_at_the_cursor()
    {
        var f = Field("Grüße");
        f.Move(CursorMove.Left);
        f.Move(CursorMove.Left);
        f.Insert("ß\r\nÄ\tb\u0007\r");
        Assert.Equal("Grüß\nÄ b\nße", f.Text);
        f.Backspace();
        f.Delete();
        Assert.Equal("Grüß\nÄ be", f.Text);
        f.Move(CursorMove.LineStart);
        f.Backspace();
        Assert.Equal("GrüßÄ be", f.Text);
        Assert.Equal(4, f.Cursor);
        for (int i = 0; i < 20; i++) f.Backspace();
        Assert.Equal((0, "Ä be"), (f.Cursor, f.Text));
        for (int i = 0; i < 20; i++) f.Delete();
        Assert.Equal("", f.Text);
        // characters of two units stay whole
        f.Insert("a😀b");
        f.Move(CursorMove.Left);
        f.Move(CursorMove.Left);
        Assert.Equal(1, f.Cursor);
        f.Delete();
        Assert.Equal("ab", f.Text);
        f.Insert(new string('x', TextField.MostCharacters - 3) + "😀");
        Assert.Equal(TextField.MostCharacters - 1, f.Text.Length);
        Assert.DoesNotContain(f.Text, char.IsSurrogate);
    }

    [Fact]
    public void Lines_break_at_spaces_and_long_words_are_cut()
    {
        Assert.Equal([""], Shown(Field("")));
        Assert.Equal(["Der Handel", "bleibt", "stehen"], Shown(Field("Der Handel bleibt stehen")));
        Assert.Equal(["a", "", "Raketentre", "ibstoffpre", "is"], Shown(Field("a\n\nRaketentreibstoffpreis")));
        Assert.Equal(["ende", ""], Shown(Field("ende\n")));
        var f = Field("Der Handel bleibt stehen");
        f.Columns = 100;
        Assert.Single(f.Lines);
        // every character but the spaces and line ends at the breaks is in exactly one line
        var random = new Random(486);
        for (int run = 0; run < 200; run++)
        {
            string text = string.Concat(Enumerable.Range(0, random.Next(60)).Select(_ => "ab  c\nd"[random.Next(7)]));
            var field = Field(text, random.Next(1, 9));
            int at = 0;
            foreach (var (start, length) in field.Lines)
            {
                Assert.InRange(start, at, at + 1);
                if (start > at) Assert.Contains(text[at], " \n");
                Assert.InRange(length, 0, field.Columns);
                at = start + length;
            }
            Assert.Equal(text.Length, at);
        }
    }

    [Fact]
    public void The_cursor_moves_over_the_lines_as_shown()
    {
        var f = Field("Der Handel bleibt stehen\nx\nweiter hier");
        // Der Handel | bleibt | stehen | x | weiter | hier
        Assert.Equal((5, 4), f.CursorPlace);
        f.Move(CursorMove.Up);
        f.Move(CursorMove.Up);
        Assert.Equal((3, 1), f.CursorPlace);
        f.Move(CursorMove.Up);
        Assert.Equal((2, 4), f.CursorPlace); // the column over a shorter line is kept
        f.Move(CursorMove.LineStart);
        Assert.Equal((2, 0), f.CursorPlace);
        f.Move(CursorMove.Left);
        Assert.Equal((1, 6), f.CursorPlace);
        f.Move(CursorMove.LineStart);
        f.Move(CursorMove.LineEnd);
        Assert.Equal((1, 6), f.CursorPlace);
        f.Move(CursorMove.Up);
        f.Move(CursorMove.Up);
        Assert.Equal(0, f.Cursor);
        for (int i = 0; i < 9; i++) f.Move(CursorMove.Down);
        Assert.Equal(f.Text.Length, f.Cursor);

        // a cut word: the end of its first line is before the last character, so End does not jump to the next line
        var cut = Field("abcdefghij", 4);
        for (int i = 0; i < 9; i++) cut.Move(CursorMove.Up);
        cut.Move(CursorMove.LineEnd);
        Assert.Equal((0, 3), cut.CursorPlace);
        cut.Move(CursorMove.Right);
        Assert.Equal((1, 0), cut.CursorPlace);
    }

    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(10);

    private static ReportWindow Window(params Keys[] held) => new(TestPicture(), "Woche 5, Handel", () => "aus der\r\nZwischenablage", held);

    private static ReportAction Press(ReportWindow w, params Keys[] keys)
    {
        var action = w.Update(keys, Step);
        w.Update([], Step);
        return action;
    }

    [Fact]
    public void Keys_edit_the_text_and_save_or_close()
    {
        var w = Window(Keys.F12);
        foreach (char c in "Ton hört auf\r\b\u001b") w.Type(c); // the control characters come as keys
        Assert.Equal("Ton hört auf", w.Field.Text);
        Press(w, Keys.Enter);
        w.Type('x');
        Assert.Equal("Ton hört auf\nx", w.Field.Text);
        Press(w, Keys.Up);
        Press(w, Keys.Home);
        Press(w, Keys.Delete);
        Press(w, Keys.End);
        Press(w, Keys.Back);
        Assert.Equal("on hört au\nx", w.Field.Text);
        Assert.Equal(ReportAction.None, Press(w, Keys.LeftControl, Keys.V));
        Assert.Equal("on hört auaus der\nZwischenablage\nx", w.Field.Text);
        // Alt Gr + Enter is no Ctrl + Enter
        Assert.Equal(ReportAction.None, Press(w, Keys.LeftControl, Keys.RightAlt, Keys.Enter));
        Assert.Equal(ReportAction.None, Press(w, Keys.F12));
        Assert.Equal(ReportAction.Save, Press(w, Keys.RightControl, Keys.Enter));
        Assert.Equal(ReportAction.Close, Press(w, Keys.Escape));
    }

    [Fact]
    public void A_key_held_repeats_and_one_held_before_the_window_opened_does_nothing()
    {
        var w = Window(Keys.Escape, Keys.Back);
        foreach (char c in "0123456789") w.Type(c);
        for (int i = 0; i < 100; i++) Assert.Equal(ReportAction.None, w.Update([Keys.Escape, Keys.Back], Step));
        Assert.Equal(10, w.Field.Text.Length);
        w.Update([], Step);
        w.Update([Keys.Back], Step);
        Assert.Equal(9, w.Field.Text.Length);
        for (int i = 0; i < 39; i++) w.Update([Keys.Back], Step);
        Assert.Equal(9, w.Field.Text.Length);
        for (int i = 0; i < 11; i++) w.Update([Keys.Back], Step);
        Assert.InRange(w.Field.Text.Length, 5, 6);
        w.Update([], Step);
        int left = w.Field.Text.Length;
        for (int i = 0; i < 100; i++) w.Update([], Step);
        Assert.Equal(left, w.Field.Text.Length);
    }

    [Fact]
    public void The_file_is_shown_until_a_key()
    {
        var w = Window();
        Assert.Equal(ReportAction.Save, w.Update([Keys.LeftControl, Keys.Enter], Step));
        w.SavedTo = "/x/fehlerberichte/y.zip";
        w.Type('a');
        Assert.Equal("", w.Field.Text);
        Assert.Equal(ReportAction.None, w.Update([Keys.LeftControl, Keys.Enter], Step)); // still held from saving
        // the game does not go on by itself (review F1), however long nobody presses anything
        for (int i = 0; i < 100; i++) Assert.Equal(ReportAction.None, w.Update([], TimeSpan.FromMinutes(1)));
        Assert.Equal(ReportAction.Close, w.Update([Keys.A], Step));
    }

    private static uint[] TestPicture()
    {
        var vram = new ModeXMemory();
        var dac = DemoPicture.ColourBars(vram);
        var pixels = new uint[FramePresenter.Width * FramePresenter.Height];
        FramePresenter.Present(vram, 0, dac, pixels);
        return pixels;
    }

    /// <summary>Where a line of text stands on the canvas (its pixels in one colour on another), or null.</summary>
    private static (int X, int Y)? Find(Canvas canvas, string text)
    {
        // a pixel of the first glyph and one beside it, to pass the plain areas by quickly
        var first = PixelFont.Rows(text[0]);
        int inkY = first.IndexOfAnyExcept((byte)0, (byte)0x1F), inkX = Enumerable.Range(0, 5).First(i => (PixelFont.Rows(text[0])[inkY] & 0x10 >> i) != 0);
        int groundX = Enumerable.Range(0, 5).First(i => (PixelFont.Rows(text[0])[inkY] & 0x10 >> i) == 0);
        for (int y = 0; y + PixelFont.GlyphHeight <= canvas.Height; y++)
            for (int x = 0; x + text.Length * PixelFont.CellWidth - 1 <= canvas.Width; x++)
            {
                if (canvas.Pixels[(y + inkY) * canvas.Width + x + inkX] == canvas.Pixels[(y + inkY) * canvas.Width + x + groundX]) continue;
                uint? ink = null, ground = null;
                bool same = true;
                for (int i = 0; same && i < text.Length; i++)
                {
                    var rows = PixelFont.Rows(text[i]);
                    for (int gy = 0; same && gy < PixelFont.GlyphHeight; gy++)
                        for (int gx = 0; same && gx < PixelFont.GlyphWidth; gx++)
                        {
                            uint p = canvas.Pixels[(y + gy) * canvas.Width + x + i * PixelFont.CellWidth + gx];
                            if ((rows[gy] & 0x10 >> gx) != 0) same = p == (ink ??= p);
                            else same = p == (ground ??= p);
                        }
                }
                if (same && ink != ground) return (x, y);
            }
        return null;
    }

    /// <summary>
    /// At every size of the window the text and the hint can be read, the cursor's line is in sight, and nothing is drawn outside. The game's
    /// own window sizes (--scale 1 to 8, --aspect) and some odd ones.
    /// </summary>
    [Fact]
    public void The_window_can_be_read_at_every_size()
    {
        var sizes = Enumerable.Range(1, 8).SelectMany(s => new[] { (320 * s, 200 * s), (320 * s, 240 * s) })
            .Concat([(260, 150), (400, 900), (1500, 260), (1366, 768), (1920, 1080), (3840, 2160)]);
        foreach (var (width, height) in sizes)
        {
            var w = Window();
            for (int i = 0; i < 40; i++) w.Field.Insert($"Zeile {i}\n");
            w.Field.Insert("Größe ß");
            var canvas = w.Draw(width, height);
            int scale = ReportWindow.Scale(width, height);
            string where = $"{width}x{height}";
            Assert.True(canvas.Width * scale >= width && canvas.Height * scale >= height, where);
            Assert.True(Find(canvas, "Größe ß") is not null, $"{where}: last line not shown");
            Assert.True(Find(canvas, "Strg+Enter speichern") is not null, $"{where}: no hint");
            Assert.True(Find(canvas, "Esc abbrechen") is not null, $"{where}: no hint");
            if (height != 900) Assert.Null(Find(canvas, "Zeile 0")); // 400 × 900 shows them all
            for (int i = 0; i < 60; i++) w.Field.Move(CursorMove.Up);
            Assert.True(Find(w.Draw(width, height), "Zeile 0") is not null, $"{where}: first line not shown");
            w.Error = "Kein Platz auf dem Datenträger";
            var failed = w.Draw(width, height);
            Assert.True(Find(failed, "Nicht gespeichert") is not null, $"{where}: no error");
            Assert.True(Find(failed, "Zeile 0") is not null, $"{where}: text gone with the error");
            w.SavedTo = @"C:\Spiele\Traders\fehlerberichte\2026-12-24_18-30-00_woche-5-handel.zip";
            Assert.True(Find(w.Draw(width, height), "Bericht als ZIP-Datei gespeichert:") is not null, $"{where}: file not named");
        }
        // sizes nobody can use must not fail either
        foreach (var (width, height) in new[] { (1, 1), (30, 20), (120, 40), (40, 600) })
        {
            var w = Window();
            w.Field.Insert("abc def");
            w.Draw(width, height);
            w.Error = "x";
            w.Draw(width, height);
            w.SavedTo = "x";
            w.Draw(width, height);
        }
    }

    [Fact]
    public void The_window_shows_the_picture_made_smaller()
    {
        var one = new uint[320 * 200];
        Array.Fill(one, Canvas.Rgb(10, 200, 30));
        var canvas = new ReportWindow(one, "Hauptmenü", () => "", []).Draw(960, 600);
        int pixels = canvas.Pixels.Count(p => p == Canvas.Rgb(10, 200, 30));
        Assert.InRange(pixels, 80 * 50, 200 * 125);
        Assert.NotNull(Find(canvas, "Fehler melden: Hauptmenü"));
        Assert.NotNull(Find(canvas, "Das Spiel ist angehalten."));
    }

    /// <summary>Writes pictures of the window over the colour bars (PPM) into the folder FEHLERBERICHT_BILD; for a look, not a check.</summary>
    [ReportProbeFact("FEHLERBERICHT_BILD")]
    public void Pictures_of_the_window_for_a_look()
    {
        string folder = Environment.GetEnvironmentVariable("FEHLERBERICHT_BILD")!;
        var w = Window();
        w.Field.Insert("Beim Handel in Woche 5 bleibt der Zähler für Öl stehen, obwohl ich „+“ gedrückt halte.\n\nErwartet: Er läuft bis 40 weiter.\nZeichen: ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz 0123456789 ÄÖÜ äöü ß !\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~ §°€„“”–—…‚‘’·éÉèàµ×");
        Write("eingabe-960x600", w, 960, 600);
        Write("eingabe-320x200", w, 320, 200);
        Write("eingabe-1920x1080", w, 1920, 1080);
        w.Error = "Es steht nicht genug Speicherplatz auf dem Datenträger zur Verfügung.";
        Write("fehler-960x600", w, 960, 600);
        w.SavedTo = @"C:\Spiele\Traders Redone\fehlerberichte\2026-12-24_18-30-00_woche-5-handel.zip";
        Write("gespeichert-960x600", w, 960, 600);

        void Write(string name, ReportWindow window, int width, int height)
        {
            var back = TestPicture();
            var canvas = window.Draw(width, height);
            var view = HostGame.Viewport(width, height, false);
            int scale = ReportWindow.Scale(width, height);
            using var file = File.Create(Path.Combine(folder, name + ".ppm"));
            file.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {width} {height} 255\n"));
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    uint under = view.Contains(x, y) ? back[(y - view.Y) * 200 / view.Height * 320 + (x - view.X) * 320 / view.Width] : 0;
                    uint over = canvas.Pixels[y / scale * canvas.Width + x / scale];
                    for (int shift = 0; shift < 24; shift += 8) file.WriteByte((byte)((over >> shift & 0xFF) + (under >> shift & 0xFF) * (255 - (over >> 24)) / 255));
                }
        }
    }
}
