namespace Traders.App.BugReport;

/// <summary>Where a report went: its folder, or what went wrong in every place tried.</summary>
public sealed record StoredReport(string? Folder, string? Error);

/// <summary>
/// Puts bug reports into folders (#486): next to the program, and where that cannot be written, in the user's folder, as the save game
/// (<see cref="SaveFileHost"/>). A report is unfinished as long as its folder holds <see cref="UnfinishedFile"/>, which is written first and
/// deleted last.
/// </summary>
/// <param name="folders">Folders to try, in order.</param>
/// <param name="write">Writes a file (tests); default <see cref="File.WriteAllBytes(string, byte[])"/>.</param>
public sealed class ReportStore(IReadOnlyList<string> folders, Action<string, byte[]>? write = null)
{
    public const string FolderName = "fehlerberichte", UnfinishedFile = "UNVOLLSTAENDIG.txt";

    private readonly Action<string, byte[]> _write = write ?? File.WriteAllBytes;

    public static ReportStore ForPackage() => new(
    [
        Path.Combine(AppContext.BaseDirectory, FolderName),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TradersRedone", FolderName),
    ]);

    /// <summary>Writes a report into a new folder <paramref name="name"/> (with a number behind it if there is one already).</summary>
    public StoredReport Save(string name, IReadOnlyList<ReportFile> files)
    {
        var errors = new List<string>();
        foreach (string place in folders)
        {
            string? folder = null;
            try
            {
                Directory.CreateDirectory(place);
                folder = Path.Combine(place, name);
                for (int n = 2; Directory.Exists(folder) || File.Exists(folder); n++) folder = Path.Combine(place, $"{name}_{n}");
                Directory.CreateDirectory(folder);
                string unfinished = Path.Combine(folder, UnfinishedFile);
                _write(unfinished, "Dieser Bericht ist unvollständig: Das Schreiben wurde abgebrochen.\n"u8.ToArray());
                foreach (var file in files)
                {
                    string path = Path.Combine(folder, file.Name.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    _write(path, file.Content);
                }
                File.Delete(unfinished);
                return new StoredReport(folder, null);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException or ArgumentException)
            {
                errors.Add(e.Message);
                if (folder is not null) Remove(folder);
            }
        }
        return new StoredReport(null, errors.Count == 0 ? "kein Ordner" : string.Join(" / ", errors));
    }

    /// <summary>Removes the folder of a report that could not be finished; where that fails too, the mark in it stays.</summary>
    private static void Remove(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
