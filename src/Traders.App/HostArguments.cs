using Traders.Core;
using Traders.Core.Menus;

namespace Traders.App;

/// <summary>
/// The host's command line: <c>traders [path-to-gamedata/dos] [--scale n] [--aspect] [--frames n] [--ohne-roboter]
/// [--original-roboter] [--original-ende] [--original-tasten] [--original-musik] [--original-laufen] [--original-kampf] [--ohne-rechenzeit] [--version]</c>. The host plays the robot phase (call 18: purchase, battle field, lineup, battle)
/// in the core unless <c>--ohne-roboter</c> is given, which skips it as a deviation (decision F1 = A of R11; until R11 skipping
/// was the default, F3 = A of R7; <c>--original-roboter</c> stays as a synonym of the default, the last of the two counts), and
/// goes back to the main menu after the end of a game unless <c>--original-ende</c> is given (decision F3 = B of R9).
/// Enter fires, W, A, S and D are the left keys and human players get key controls only unless <c>--original-tasten</c> is given (#490, #501,
/// <see cref="HostOptions.OriginalKeys"/>), and the music goes on under the clicks of the menus unless <c>--original-musik</c> is given (#502).
/// In the robot shop a human walks only while a key is held unless <c>--original-laufen</c> is given (#511).
/// In the robot battle K ends it when only one robot is left unless <c>--original-kampf</c> is given (#517).
/// </summary>
/// <param name="Directory">Directory of the original files as given (null: searched by the caller).</param>
/// <param name="Options">Window options.</param>
/// <param name="SkipRobotPhase">Robot switch: true only with <c>--ohne-roboter</c>.</param>
/// <param name="ReturnToMenu">Menu switch: true unless <c>--original-ende</c> was given.</param>
/// <param name="ShowVersion">True with <c>--version</c>: the program prints its version and ends without opening a window.</param>
/// <param name="ComputingTime">
/// Computing time of the original (#429): true unless <c>--ohne-rechenzeit</c> is given; the program then waits as many display
/// frames after a retrace as the original's work takes at the reference speed (<see cref="Timing.ComputingTime"/>).
/// </param>
/// <param name="OriginalMusic">True with <c>--original-musik</c>: the first click ends the music of the menu as in the original (#502).</param>
/// <param name="OriginalWalk">True with <c>--original-laufen</c>: in the robot shop a human walks on without a key as in the original (#511).</param>
/// <param name="OriginalBattle">True with <c>--original-kampf</c>: no hint at the last robot of a battle, K does nothing (#517).</param>
public sealed record HostArguments(string? Directory, HostOptions Options, bool SkipRobotPhase, bool ReturnToMenu = true,
    bool ShowVersion = false, bool ComputingTime = true, bool OriginalMusic = false, bool OriginalWalk = false, bool OriginalBattle = false)
{
    /// <summary>Option that turns the computing time of the original off: one retrace per display frame (before #429).</summary>
    public const string WithoutComputingTime = "--ohne-rechenzeit";

    /// <summary>Option that prints the version of the program and ends.</summary>
    public const string VersionOption = "--version";

    /// <summary>The full version <c>major.minor.build</c>, taken from the assembly version only (set by <c>&lt;Version&gt;</c> in <c>Directory.Build.props</c>).</summary>
    public static string VersionText
    {
        get
        {
            var v = typeof(HostArguments).Assembly.GetName().Version ?? new Version(0, 0, 0);
            return $"{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}";
        }
    }

    /// <summary>The short version <c>major.minor</c> shown in the window title.</summary>
    public static string ShortVersionText
    {
        get
        {
            var v = typeof(HostArguments).Assembly.GetName().Version ?? new Version(0, 0);
            return $"{v.Major}.{v.Minor}";
        }
    }

    /// <summary>The commit the program was built from (the SDK puts it behind the version), "unbekannt" without a repository.</summary>
    public static string CommitText
    {
        get
        {
            string version = System.Reflection.CustomAttributeExtensions
                .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(HostArguments).Assembly)?.InformationalVersion ?? "";
            int at = version.IndexOf('+');
            return at < 0 ? "unbekannt" : version[(at + 1)..];
        }
    }

    /// <summary>Option that turns the robot switch on: call 18 is skipped (deviation, F1 = A of R11).</summary>
    public const string WithoutRobots = "--ohne-roboter";

    /// <summary>Option that turns the robot switch off (the default since R11): call 18 runs in the core with the battle.</summary>
    public const string OriginalRobots = "--original-roboter";

    /// <summary>Option that turns the menu switch off: the program ends after the end of a game as in the original.</summary>
    public const string OriginalEnd = "--original-ende";

    /// <summary>Option for the keys and controls of the original (#490, #501): Enter does not fire, Q, A, Z and X by place are the left keys, all control types in the menu.</summary>
    public const string OriginalKeys = "--original-tasten";

    /// <summary>Option for the music of the original (#502): the first click in the menu ends it.</summary>
    public const string OriginalMusicOption = "--original-musik";

    /// <summary>Option for walking in the robot shop as in the original (#511): the pointer goes on after the key is let go.</summary>
    public const string OriginalWalkOption = "--original-laufen";

    /// <summary>Option for the robot battle as in the original (#517): no hint at the last robot, only Esc ends the battle.</summary>
    public const string OriginalBattleOption = "--original-kampf";

    /// <summary>Reads the arguments in order; a later directory replaces an earlier one, an unknown option counts as one.</summary>
    public static HostArguments Parse(IReadOnlyList<string> args)
    {
        string? dir = null;
        bool skipRobotPhase = false, returnToMenu = true, showVersion = false, computingTime = true, originalMusic = false, originalWalk = false, originalBattle = false;
        var options = new HostOptions();
        for (int i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--scale" when i + 1 < args.Count: options = options with { Scale = Math.Clamp(int.Parse(args[++i]), 1, 8) }; break;
                case "--aspect": options = options with { AspectCorrection = true }; break;
                case OriginalRobots: skipRobotPhase = false; break;
                case WithoutRobots: skipRobotPhase = true; break;
                case OriginalEnd: returnToMenu = false; break;
                case OriginalKeys: options = options with { OriginalKeys = true }; break;
                case OriginalMusicOption: originalMusic = true; break;
                case OriginalWalkOption: originalWalk = true; break;
                case OriginalBattleOption: originalBattle = true; break;
                case VersionOption: showVersion = true; break;
                case WithoutComputingTime: computingTime = false; break;
                case "--frames" when i + 1 < args.Count: options = options with { MaxFrames = long.Parse(args[++i]) }; break;
                default: dir = args[i]; break;
            }
        }
        return new HostArguments(dir, options, skipRobotPhase, returnToMenu, showVersion, computingTime, originalMusic, originalWalk, originalBattle);
    }

    /// <summary>The program run for the original files in <paramref name="directory"/> with the switches of these arguments.</summary>
    public ProgramHost CreateProgram(string directory, IClockInput clock, IMenuHost? menuHost = null)
    {
        var program = new ProgramHost(directory, clock, menuHost, SkipRobotPhase, ReturnToMenu, originalRobots: !SkipRobotPhase);
        if (ComputingTime) program.UseComputingTime();
        if (!Options.OriginalKeys)
        {
            program.UseKeyboardControls();
            program.UseLeftHandKeys();
        }
        if (!OriginalMusic) program.UseMenuMusic();
        if (!OriginalWalk) program.UseWalkWhileHeld();
        if (!OriginalBattle) program.UseEndBattleKey();
        return program;
    }
}
