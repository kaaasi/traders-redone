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
