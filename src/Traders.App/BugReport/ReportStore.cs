using System.IO.Compression;

namespace Traders.App.BugReport;

/// <summary>Where a report went: its ZIP file, or what went wrong in every place tried.</summary>
public sealed record StoredReport(string? File, string? Error);

/// <summary>
/// Puts bug reports into ZIP files (#486, #512), one per report: next to the program, and where that cannot be written, in the user's folder, as the save game
/// (<see cref="SaveFileHost"/>). A report gets its name once it is written completely; until then its name ends in <see cref="Unfinished"/>.
/// </summary>
/// <param name="folders">Folders to try, in order.</param>
/// <param name="write">Writes a file (tests); default <see cref="WriteThrough"/>.</param>
public sealed class ReportStore(IReadOnlyList<string> folders, Action<string, byte[]>? write = null)
{
    public const string FolderName = "fehlerberichte", Extension = ".zip", Unfinished = ".unvollstaendig";

    private readonly Action<string, byte[]> _write = write ?? WriteThrough;

    public static ReportStore ForPackage() => new(
    [
        Path.Combine(AppContext.BaseDirectory, FolderName),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TradersRedone", FolderName),
    ]);

    /// <summary>Writes a report into a new file <paramref name="name"/>.zip (with a number behind the name if there is one already).</summary>
    public StoredReport Save(string name, IReadOnlyList<ReportFile> files)
    {
        var errors = new List<string>();
        foreach (string place in folders)
        {
            string? unfinished = null;
            try
            {
                Directory.CreateDirectory(place);
                string free = name;
                for (int n = 2; Taken(Path.Combine(place, free)); n++) free = $"{name}_{n}";
                string file = Path.Combine(place, free + Extension);
                byte[] zip = Zip(free, files);
                unfinished = file + Unfinished;
                _write(unfinished, zip);
                File.Move(unfinished, file);
                return new StoredReport(file, null);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException or ArgumentException)
            {
                errors.Add(e.Message);
                if (unfinished is not null) Remove(unfinished);
            }
        }
        return new StoredReport(null, errors.Count == 0 ? "kein Ordner" : string.Join(" / ", errors));
    }

    /// <summary>True where a report of this name is: its file, a rest of it, or its folder (unpacked, or written before #512).</summary>
    private static bool Taken(string path) =>
        new[] { path, path + Extension, path + Extension + Unfinished }.Any(p => File.Exists(p) || Directory.Exists(p));

    /// <summary>The files in a folder <paramref name="folder"/>, so that unpacking makes one folder per report. Names with "/", as the format wants them.</summary>
    internal static byte[] Zip(string folder, IReadOnlyList<ReportFile> files)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create))
            foreach (var file in files)
            {
                using var entry = zip.CreateEntry($"{folder}/{file.Name}").Open();
                entry.Write(file.Content);
            }
        return memory.ToArray();
    }

    /// <summary>Writes the file and waits until the disk has it: a full disk shows here, and the name that follows never stands for less than the file.</summary>
    private static void WriteThrough(string path, byte[] content)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        file.Write(content);
        file.Flush(flushToDisk: true);
    }

    /// <summary>Removes the rest of a report that could not be finished; where that fails too, its name says what it is.</summary>
    private static void Remove(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
