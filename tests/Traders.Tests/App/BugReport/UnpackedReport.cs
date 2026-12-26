using System.IO.Compression;
using Traders.App.BugReport;

namespace Traders.Tests.App.BugReport;

/// <summary>Unpacks the ZIP file of a report (#512) as the user or the reader of the report does.</summary>
internal static class UnpackedReport
{
    /// <summary>Unpacks <paramref name="zip"/> and returns the one folder in it, which has the name of the file.</summary>
    public static string Folder(string zip)
    {
        Assert.Equal(ReportStore.Extension, Path.GetExtension(zip));
        string into = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        ZipFile.ExtractToDirectory(zip, into);
        // beside the reports' folder of the test, which clears it away
        string place = Path.Combine(Path.GetDirectoryName(zip)!, "entpackt");
        Directory.CreateDirectory(place);
        string folder = Assert.Single(Directory.GetFileSystemEntries(into)), name = Path.GetFileNameWithoutExtension(zip);
        Assert.Equal(name, Path.GetFileName(folder));
        string target = Path.Combine(place, name);
        if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
        Directory.Move(folder, target);
        Directory.Delete(into);
        return target;
    }
}
