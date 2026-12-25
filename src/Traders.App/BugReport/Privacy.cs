using System.Text.RegularExpressions;

namespace Traders.App.BugReport;

/// <summary>
/// Takes the names of the user and the computer and the paths out of what the program itself writes into a bug report (#486): options, messages,
/// exceptions. Of a full path only the last part stays, inside the program's folder it is given from there. The user's own text is not touched.
/// </summary>
public sealed partial class Privacy
{
    public const string Folder = "<Benutzerordner>", Name = "<Name>", Path = "<Pfad>";

    // stand for the three and the program's folder while the text is worked on: characters no name and no pattern has
    private const char FolderMark = '\uE000', NameMark = '\uE001', PathMark = '\uE002', ProgramMark = '\uE003';

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline;

    /// <summary>First parts of the names in the program's messages and stack traces: a user or computer of that name is no secret there.</summary>
    private static readonly string[] OwnWords = ["Traders", "System", "Microsoft"];

    private readonly Regex? _programFolder, _userFolder;
    private readonly List<Regex> _names = [];

    /// <param name="programFolder">The folder of the program.</param>
    /// <param name="userFolder">The user's folder, e.g. C:\Users\Name.</param>
    public Privacy(string programFolder, string userFolder, string userName, string computerName)
    {
        _programFolder = FolderPattern(programFolder, @"([\\/])[\\/]*");
        _userFolder = FolderPattern(userFolder, @"(?=[\\/""'.,;:)]|\s*$|\s+--)");
        // the longer first: one may begin with the other
        foreach (var (name, domain) in new[] { (userName, ""), (computerName, @"(?:\.[\p{L}\p{N}-]+)*") }.Where(n => n.Item1.Length > 0).OrderByDescending(n => n.Item1.Length))
        {
            // as a whole word, "Daten Erika" and "erika_alt" too; names of one or two letters or of the program's own words only as a part of a path of their own
            bool word = name.Length > 2 && !OwnWords.Contains(name, StringComparer.OrdinalIgnoreCase);
            _names.Add(new Regex(word ? $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}{domain}(?![\p{{L}}\p{{N}}])"
                : $@"(?<=[\\/@]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}_.-])", Options));
        }
    }

    public static Privacy Here() => new(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName);

    /// <summary>A folder with slashes of either kind and <paramref name="behind"/> it, null for none or the root of a drive.</summary>
    private static Regex? FolderPattern(string folder, string behind)
    {
        folder = folder.TrimEnd('\\', '/');
        return folder.Length <= 2 ? null
            : new Regex(@"(?<![\p{L}\p{N}])" + string.Join(@"[\\/]+", folder.Split('\\', '/').Select(Regex.Escape)) + behind, Options);
    }

    public string Clean(string text)
    {
        if (_programFolder is not null) text = _programFolder.Replace(text, ProgramMark + "$1");
        if (_userFolder is not null) text = _userFolder.Replace(text, $"{FolderMark}");
        // folders of other users or on other drives
        text = Users().Replace(text, "$1" + NameMark);
        text = Parents().Replace(text, m => $"{PathMark}{m.Value[^1]}");
        foreach (var name in _names) text = name.Replace(text, $"{NameMark}");
        return text.Replace($"{FolderMark}", Folder).Replace($"{NameMark}", Name).Replace($"{PathMark}", Path).Replace($"{ProgramMark}", ".");
    }

    [GeneratedRegex(@"([\\/](?:Users|Benutzer|home|Dokumente und Einstellungen|Documents and Settings)[\\/]+)(?:(?!\s+--)[^\\/""'<>|:*?\r\n])+", Options)]
    private static partial Regex Users();

    // What a folder's name may consist of: spaces and apostrophes too, but the user's or the program's folder only right behind the name before it.
    // After a space, also with a quote or bracket in between, that folder begins a path of its own (#497).
    private const string NameChar = @"(?:[^\\/:*?""<>|\r\n\uE000\uE003]|(?<!\s['(]{0,2})[\uE000\uE003])";

    // No name but the end of a quoted path and the text up to the next path (#497): an apostrophe that ends a word, and further on a slash that begins one,
    // which may have a quote, a bracket or the dots of a relative path before it. One apostrophe alone may belong to the name ("Hans' Spiele").
    private const string NextPath = @"(?>[^\\/:*?""<>|\r\n]*?(?<=\S)'(?=[\s.,;)]))[^\\/:*?""<>|\r\n]*?(?<=\s)['(]{0,2}\.{0,2}[\\/]";

    // a folder's name, which may have spaces in it but not at its ends, and what parts it from the next
    private const string Part = "(?:(?!" + NextPath + @")(?!\s)" + NameChar + "(?:" + NameChar + @"*(?!\s)" + NameChar + @")?[\\/]+)";

    /// <summary>All of a full path but its last part: from a drive, the user's folder, a network computer or a slash that begins a word.</summary>
    [GeneratedRegex(@"(?<![\p{L}\p{N}])[A-Z]:[\\/]+" + Part + @"*|\uE000[\\/]+" + Part + @"*|(?<![\\/:\p{L}\p{N}.])(?:\\\\|//)" + Part
        + @"+|(?:(?<=file://)|(?<![\\/\p{L}\p{N}.~_\uE000-\uE003-]))[\\/]" + Part + "+", Options)]
    private static partial Regex Parents();
}
