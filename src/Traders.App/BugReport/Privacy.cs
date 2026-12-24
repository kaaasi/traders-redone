using System.Text.RegularExpressions;

namespace Traders.App.BugReport;

/// <summary>
/// Takes the names of the user and the computer out of what the program itself writes into a bug report (#486): options, messages,
/// exceptions. The user's own text is not touched.
/// </summary>
/// <param name="userFolder">The user's folder, e.g. C:\Users\Name.</param>
public sealed partial class Privacy(string userFolder, string userName, string computerName)
{
    public const string Folder = "<Benutzerordner>", Name = "<Name>";

    public static Privacy Here() => new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName);

    public string Clean(string text)
    {
        if (userFolder.Length > 3) text = text.Replace(userFolder, Folder, StringComparison.OrdinalIgnoreCase);
        // folders of other users or on other drives, also behind a URL's slashes
        text = Users().Replace(text, "$1" + Name);
        foreach (string name in new[] { userName, computerName })
            if (name.Length > 0)
                text = Regex.Replace(text, $@"(?<=[\\/@]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}_.-])", Name, RegexOptions.IgnoreCase);
        return text;
    }

    [GeneratedRegex(@"([\\/](?:Users|Benutzer|home|Dokumente und Einstellungen|Documents and Settings)[\\/]+)[^\\/""'<>|:*?\r\n]+", RegexOptions.IgnoreCase)]
    private static partial Regex Users();
}
