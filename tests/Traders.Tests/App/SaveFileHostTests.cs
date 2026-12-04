using Traders.App;
using Traders.Core.State;

namespace Traders.Tests.App;

/// <summary>
/// Place of SAVEGAME.DAT (R12A-3, user decision 03.12.2026): the folder next to the program, the per-user folder as fallback,
/// the folder of the original files only as a read-only legacy source. The file content is unchanged (<see cref="SaveGame"/>).
/// </summary>
public sealed class SaveFileHostTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "traders-save-" + Guid.NewGuid().ToString("N"));

    private string Primary => Path.Combine(_root, "paket", SaveFileHost.FolderName);

    private string Fallback => Path.Combine(_root, "benutzer", SaveFileHost.FolderName);

    private string Legacy => Path.Combine(_root, "dos");

    public SaveFileHostTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }

    private static string File_(string folder) => Path.Combine(folder, SaveGame.FileName);

    private SaveFileHost Host() => new(Primary, Fallback, Legacy);

    [Fact]
    public void SaveCreatesFolderNextToProgramAndLoadReadsIt()
    {
        var state = new Dgroup();
        Assert.True(Host().SaveGame(state));

        Assert.True(File.Exists(File_(Primary)));
        Assert.False(File.Exists(File_(Fallback)));
        Assert.Equal(SaveGame.Write(state), File.ReadAllBytes(File_(Primary)));
        Assert.True(Host().LoadGame(new Dgroup()));
    }

    [Fact]
    public void UnwritablePrimaryFallsBackToUserFolder()
    {
        // a file where the folder should be: Directory.CreateDirectory fails, also for a user with write rights everywhere
        Directory.CreateDirectory(Path.Combine(_root, "paket"));
        File.WriteAllText(Primary, "not a folder");

        Assert.True(Host().SaveGame(new Dgroup()));

        Assert.True(File.Exists(File_(Fallback)));
        Assert.True(Host().LoadGame(new Dgroup()));
    }

    [Fact]
    public void LegacyFileIsReadButNeverChanged()
    {
        Directory.CreateDirectory(Legacy);
        var bytes = SaveGame.Write(new Dgroup());
        File.WriteAllBytes(File_(Legacy), bytes);

        Assert.True(Host().LoadGame(new Dgroup()));
        Assert.Equal(bytes, File.ReadAllBytes(File_(Legacy)));
        Assert.False(Directory.Exists(Primary));

        Assert.True(Host().SaveGame(new Dgroup()));
        Assert.Equal(bytes, File.ReadAllBytes(File_(Legacy)));
        Assert.True(File.Exists(File_(Primary)));
    }

    [Fact]
    public void NewFolderWinsOverLegacy()
    {
        Directory.CreateDirectory(Legacy);
        File.WriteAllBytes(File_(Legacy), SaveGame.Write(new Dgroup()));
        Directory.CreateDirectory(Primary);
        File.WriteAllBytes(File_(Primary), [1, 2, 3]); // wrong size: a load of this file fails

        Assert.False(Host().LoadGame(new Dgroup()));
    }

    [Fact]
    public void NewerOfPrimaryAndFallbackIsLoaded()
    {
        Directory.CreateDirectory(Primary);
        Directory.CreateDirectory(Fallback);
        var valid = SaveGame.Write(new Dgroup());
        File.WriteAllBytes(File_(Primary), [1, 2, 3]);
        File.WriteAllBytes(File_(Fallback), valid);
        File.SetLastWriteTimeUtc(File_(Primary), new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(File_(Fallback), new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(Host().LoadGame(new Dgroup()));

        File.SetLastWriteTimeUtc(File_(Primary), new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc));
        Assert.False(Host().LoadGame(new Dgroup()));
    }

    [Fact]
    public void NoFileFailsTheLoad() => Assert.False(Host().LoadGame(new Dgroup()));
}
