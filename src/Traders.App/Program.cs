using Traders.App;
using Traders.App.Rendering;
using Traders.Assets;
using Traders.Vga;

// Usage: traders [path-to-gamedata/dos] [--scale n] [--aspect] [--frames n] [--ohne-roboter] [--original-roboter] [--original-ende] [--version]
// (HostArguments). With the original files the host runs the program (start, main menu, new game, week loop of the core);
// without them it shows colour bars. The host plays the robot phase (call 18: purchase, battle field, lineup, battle) unless
// --ohne-roboter is given, which skips it (decision F1 = A of R11; --original-roboter is the default's synonym), and goes
// back to the main menu after the end of a game unless --original-ende is given (decision F3 = B of R9).
var arguments = HostArguments.Parse(args);
if (arguments.ShowVersion)
{
    Console.WriteLine($"Traders Redone {HostArguments.VersionText}");
    return 0;
}

NativeLibraries.Preload();

string? dir = arguments.Directory ?? AssetLibrary.FindOriginalDos() ?? AssetLibrary.FindOriginalDos(Environment.CurrentDirectory);

if (dir is not null)
{
    using var program = new HostGame(arguments.Options, arguments.CreateProgram(dir, Traders.App.Timing.BorlandClock.Host, SaveFileHost.ForPackage(dir)));
    program.Run();
    return 0;
}

var vram = new ModeXMemory();
var dac = DemoPicture.ColourBars(vram);
using var game = new HostGame(arguments.Options, vram, dac);
game.Run();
return 0;

/// <summary>
/// Single-file package (R12A-3, way A): the program unpacks its native libraries into a folder of the user on the first start.
/// MonoGame loads SDL2 with its own search (next to the program, then by plain name) and does not look into that folder, so
/// the library is loaded here first; the later search by name finds the module that is already in the process. The OpenAL
/// entries go with the OpenAL audio output (fix/ton-sdl2); a name without a file in the folders is skipped.
/// </summary>
internal static class NativeLibraries
{
    public static void Preload()
    {
        // NATIVE_DLL_SEARCH_DIRECTORIES: the folders of the host, among them the unpacking folder of a single-file program
        var folders = (AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") as string ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        string[] names = OperatingSystem.IsWindows() ? ["SDL2.dll", "soft_oal.dll"] : ["libSDL2-2.0.so.0", "libopenal.so.1"];
        foreach (var name in names)
        foreach (var folder in folders)
        {
            var file = Path.Combine(folder, name);
            try
            {
                if (File.Exists(file) && System.Runtime.InteropServices.NativeLibrary.TryLoad(file, out _)) break;
            }
            catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
