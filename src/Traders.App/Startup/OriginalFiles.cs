using Traders.Assets;

namespace Traders.App.Startup;

/// <summary>A folder and what it lacks of the original files the program cannot start without.</summary>
/// <param name="Path">Full path.</param>
/// <param name="Missing">Names of the missing files, <see cref="OriginalFiles.Needed"/> in full where there is nothing.</param>
public sealed record OriginalFolder(string Path, IReadOnlyList<string> Missing)
{
    public bool Complete => Missing.Count == 0;

    /// <summary>True when it is a folder of the original at all: some of the files are there.</summary>
    public bool IsOriginal => Missing.Count < OriginalFiles.Needed.Count;
}

/// <summary>A place the original files were looked for in.</summary>
/// <param name="What">What place it is, for the user.</param>
/// <param name="Path">The folder named to the user.</param>
/// <param name="Found">The folder of the original found there, or null.</param>
public sealed record SearchedPlace(string What, string Path, OriginalFolder? Found);

/// <summary>Result of the search at the start: the first complete folder, or null, and every place looked at up to it.</summary>
public sealed record FolderSearch(OriginalFolder? Folder, IReadOnlyList<SearchedPlace> Places);

/// <summary>
/// Finds the folder with the original files (#503). Names only: a damaged file shows when it is read. None of this throws for a path that does not exist,
/// is no path at all or may not be read.
/// </summary>
public static class OriginalFiles
{
    /// <summary>Files the program needs. Without the music's (<see cref="Music"/>) it runs silent but for the effects, as the original without TRADERS.BAT.</summary>
    public static IReadOnlyList<string> Needed { get; } =
        [ResourceTable.Executable, ResourceTable.EnglishText, ResourceTable.Fonts, ResourceTable.Masks, .. ResourceTable.Pictures.Select(p => p.Vga)];

    /// <summary>The music driver and its pieces.</summary>
    public static IReadOnlyList<string> Music { get; } = ["FXDRIVER.EXE", .. ResourceTable.Music];

    /// <summary>How deep below a dropped folder is searched, and how many folders at most (a drive may have been dropped).</summary>
    // [APPROX] Host choice (#503): enough for "Spiele/Traders/gamedata/dos".
    public const int Depth = 3, MostFolders = 2000;

    public static OriginalFolder Look(string folder) => new(FullPath(folder), Missing(folder, Needed));

    /// <summary>Those of <paramref name="names"/> that are not in <paramref name="folder"/>.</summary>
    public static IReadOnlyList<string> Missing(string folder, IReadOnlyList<string> names) => [.. names.Where(n => !File.Exists(Path.Combine(folder, n)))];

    private static string FullPath(string path)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException or System.Security.SecurityException)
        {
            return path;
        }
    }

    /// <summary>
    /// The folder of the original at <paramref name="path"/>: the folder itself, the one of a file in it, or one below. Of several the first complete one,
    /// else the one that lacks least. Null when there is none of the files.
    /// </summary>
    public static OriginalFolder? Near(string path)
    {
        string full = FullPath(path);
        if (File.Exists(full)) full = Path.GetDirectoryName(full) ?? full;
        if (!Directory.Exists(full)) return null;
        OriginalFolder? best = null;
        var folders = new Queue<(string Folder, int Depth)>([(full, 0)]);
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        for (int looked = 0; looked < MostFolders && folders.TryDequeue(out var next); looked++)
        {
            var found = Look(next.Folder);
            if (found.Complete) return found;
            if (found.IsOriginal && (best is null || found.Missing.Count < best.Missing.Count)) best = found;
            if (next.Depth == Depth) continue;
            try
            {
                foreach (string below in Directory.EnumerateDirectories(next.Folder, "*", options).Order(StringComparer.OrdinalIgnoreCase)) folders.Enqueue((below, next.Depth + 1));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
            }
        }
        return best;
    }

    /// <summary>
    /// The search at the start. A folder given on the command line is the only one looked at: another one behind its back would hide the mistake. Otherwise gamedata/dos
    /// at the program and above, at the working folder and above, then the folder used last; an incomplete one does not stop the search.
    /// </summary>
    public static FolderSearch Find(string? given, string programFolder, string workingFolder, string? remembered)
    {
        var places = new List<SearchedPlace>();
        OriginalFolder? Look(SearchedPlace place)
        {
            places.Add(place);
            return place.Found is { Complete: true } folder ? folder : null;
        }
        if (given is not null) return new(Look(new("Angabe beim Start", FullPath(given), Near(given))), places);

        SearchedPlace Data(string what, string start)
        {
            string here = Path.Combine(FullPath(start), "gamedata", "dos");
            var folder = OriginalFiles.Look(AssetLibrary.FindOriginalDos(start) ?? here);
            return new(what, folder.IsOriginal ? folder.Path : here, folder.IsOriginal ? folder : null);
        }
        var found = Look(Data("beim Programm und in den Ordnern darüber", programFolder));
        if (found is null && FullPath(workingFolder) != FullPath(programFolder)) found = Look(Data("im Arbeitsordner und in den Ordnern darüber", workingFolder));
        if (found is null && remembered is not null)
        {
            var last = OriginalFiles.Look(remembered);
            found = Look(new("zuletzt benutzter Ordner", last.Path, last.IsOriginal ? last : null));
        }
        return new(found, places);
    }
}
