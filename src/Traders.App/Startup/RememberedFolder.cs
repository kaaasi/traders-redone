using System.Text;

namespace Traders.App.Startup;

/// <summary>
/// The folder of the original files the program last started with (#503), one line of text in the user's settings. Whatever is wrong with the file – missing,
/// damaged, not readable or not writable – there is just no remembered folder. The path is never written into the program's messages, so no bug report has it.
/// </summary>
/// <param name="file">The settings file, null for none.</param>
public sealed class RememberedFolder(string? file)
{
    public const string FileName = "originalordner.txt";

    /// <summary>Longest file that is read: a path is far shorter.</summary>
    private const int MostBytes = 32 * 1024;

    /// <summary>%LOCALAPPDATA%\TradersRedone\originalordner.txt.</summary>
    public static RememberedFolder ForUser()
    {
        // not verified: a folder that is not there yet is made when there is something to remember
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new(folder.Length == 0 ? null : Path.Combine(folder, "TradersRedone", FileName));
    }

    public string? Load()
    {
        try
        {
            if (file is null || !File.Exists(file) || new FileInfo(file).Length > MostBytes) return null;
            string path = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(File.ReadAllBytes(file)).Trim('\uFEFF', '\r', '\n', ' ');
            return path.Any(char.IsControl) || !Path.IsPathFullyQualified(path) ? null : path;
        }
        catch (Exception e) when (Harmless(e))
        {
            return null;
        }
    }

    /// <summary>Keeps <paramref name="folder"/>; a file that already says so is not touched.</summary>
    public void Save(string folder)
    {
        if (file is null || Load() == folder) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            // the old line stays whole if writing breaks off
            string next = file + ".neu";
            File.WriteAllText(next, folder + "\n", new UTF8Encoding(false));
            File.Move(next, file, overwrite: true);
        }
        catch (Exception e) when (Harmless(e))
        {
        }
    }

    private static bool Harmless(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;
}
