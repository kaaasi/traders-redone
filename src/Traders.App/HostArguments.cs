using Traders.Core;
using Traders.Core.Menus;

namespace Traders.App;

/// <summary>
/// The host's command line: <c>traders [path-to-gamedata/dos] [--scale n] [--aspect] [--frames n] [--original-roboter]
/// [--original-ende]</c>. The host skips the robot phase (call 18) unless <c>--original-roboter</c> is given (decision F3 = A of
/// R7; with it the core plays purchase, battle field and lineup and the host halts before the battle, F1 = A of R10) and goes back to the main menu after the end of a game unless <c>--original-ende</c> is given (decision F3 = B of R9).
/// </summary>
/// <param name="Directory">Directory of the original files as given (null: searched by the caller).</param>
/// <param name="Options">Window options.</param>
/// <param name="SkipRobotPhase">Robot switch: true unless <c>--original-roboter</c> was given.</param>
/// <param name="ReturnToMenu">Menu switch: true unless <c>--original-ende</c> was given.</param>
public sealed record HostArguments(string? Directory, HostOptions Options, bool SkipRobotPhase, bool ReturnToMenu = true)
{
    /// <summary>
    /// Option that turns the robot switch off: call 18 runs in the core (purchase, battle field, lineup) and the week halts
    /// before the battle 0EDE:0009, which is not ported yet (F1 = A of R10).
    /// </summary>
    public const string OriginalRobots = "--original-roboter";

    /// <summary>Option that turns the menu switch off: the program ends after the end of a game as in the original.</summary>
    public const string OriginalEnd = "--original-ende";

    /// <summary>Reads the arguments in order; a later directory replaces an earlier one, an unknown option counts as one.</summary>
    public static HostArguments Parse(IReadOnlyList<string> args)
    {
        string? dir = null;
        bool skipRobotPhase = true, returnToMenu = true;
        var options = new HostOptions();
        for (int i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--scale" when i + 1 < args.Count: options = options with { Scale = Math.Clamp(int.Parse(args[++i]), 1, 8) }; break;
                case "--aspect": options = options with { AspectCorrection = true }; break;
                case OriginalRobots: skipRobotPhase = false; break;
                case OriginalEnd: returnToMenu = false; break;
                case "--frames" when i + 1 < args.Count: options = options with { MaxFrames = long.Parse(args[++i]) }; break;
                default: dir = args[i]; break;
            }
        }
        return new HostArguments(dir, options, skipRobotPhase, returnToMenu);
    }

    /// <summary>The program run for the original files in <paramref name="directory"/> with the switches of these arguments.</summary>
    public ProgramHost CreateProgram(string directory, IClockInput clock, IMenuHost? menuHost = null) =>
        new(directory, clock, menuHost, SkipRobotPhase, ReturnToMenu, originalRobots: !SkipRobotPhase);
}
