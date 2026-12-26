using Traders.App;
using Traders.App.Deviations;
using Traders.App.Startup;

// Usage: traders [path-to-gamedata/dos] [--scale n] [--aspect] [--frames n] [--ohne-roboter] [--original-roboter] [--original-ende] [--original-tasten] [--original-musik] [--original-laufen] [--version]
// (HostArguments). With the original files the host runs the program (start, main menu, new game, week loop of the core);
// without them it says what is missing and starts once their folder is dropped on the window (#503). The host plays the robot phase (call 18: purchase, battle field, lineup, battle) unless
// --ohne-roboter is given, which skips it (decision F1 = A of R11; --original-roboter is the default's synonym), and goes
// back to the main menu after the end of a game unless --original-ende is given (decision F3 = B of R9); --original-tasten: HostArguments.
var arguments = HostArguments.Parse(args);
if (arguments.ShowVersion)
{
    Console.WriteLine($"Traders Redone {HostArguments.VersionText}");
    return 0;
}

NativeLibraries.Preload();
var options = arguments.Options with { CommandLine = string.Join(' ', args.Select(a => a.Contains(' ') ? $"\"{a}\"" : a)) };

var remembered = RememberedFolder.ForUser();
var search = OriginalFiles.Find(arguments.Directory, AppContext.BaseDirectory, Environment.CurrentDirectory, arguments.Directory is null ? remembered.Load() : null);
var start = new OriginalFilesStart(search, folder => arguments.CreateProgram(folder, Traders.App.Timing.BorlandClock.Host, SaveFileHost.ForPackage(folder)), remembered,
    AppContext.BaseDirectory);
using var game = new HostGame(options, start);
game.Run();
return 0;

/// <summary>
/// Single-file package (R12A-3, way A): the program unpacks its native libraries into a folder of the user on the first start.
/// MonoGame loads SDL2 with its own search (next to the program, then by plain name) and does not look into that folder, so
/// the library is loaded here first; the later search by name finds the module that is already in the process. OpenAL is not
/// part of the package (the sound goes over SDL2, fix ton-sdl2). If SDL2 cannot be preloaded, a message goes to stderr and the
/// start continues: MonoGame's own search may still find the library.
/// </summary>
internal static class NativeLibraries
{
    public static void Preload()
    {
        // NATIVE_DLL_SEARCH_DIRECTORIES: the folders of the host, among them the unpacking folder of a single-file program
        var folders = (AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") as string ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var name = OperatingSystem.IsWindows() ? "SDL2.dll" : "libSDL2-2.0.so.0";
        foreach (var folder in folders)
        {
            var file = Path.Combine(folder, name);
            try
            {
                if (File.Exists(file) && System.Runtime.InteropServices.NativeLibrary.TryLoad(file, out _)) return;
            }
            catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
            {
            }
        }

        Console.Error.WriteLine($"Hinweis: {name} konnte nicht vorab geladen werden (gesucht in {folders.Length} Ordnern); der Start geht trotzdem weiter.");
    }
}
