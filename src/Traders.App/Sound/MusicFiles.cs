using System.Collections.Concurrent;
using System.Security.Cryptography;
using Traders.Assets;
using Traders.Audio.Music;

namespace Traders.App.Sound;

/// <summary>
/// The music's files, read once at the start (#475): the driver FXDRIVER.EXE and the modules of the game's three pieces. Afterwards
/// neither the player nor the game's side opens a file. Reading them starts the recording of the music's tables in the background
/// (<see cref="Tables"/>).
/// </summary>
public sealed class MusicFiles
{
    // the same files give the same tables, so a process records them once however many programs it starts (the tests: hundreds)
    private static readonly ConcurrentDictionary<string, Lazy<Task<MusicSchedule>>> Recorded = new();

    private readonly Dictionary<string, byte[]> _modules;
    private readonly Task<MusicSchedule> _recording;

    private MusicFiles(byte[] driver, Dictionary<string, byte[]> modules)
    {
        Driver = FxDriverImage.Unpack(driver);
        _modules = modules;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in modules.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Value).Prepend(driver))
        {
            hash.AppendData(BitConverter.GetBytes(file.Length));
            hash.AppendData(file);
        }
        _recording = Recorded.GetOrAdd(Convert.ToHexString(hash.GetHashAndReset()),
            _ => new(() => Task.Run(() => MusicSchedule.Record(Driver, Open, MusicSchedule.GamePieces)))).Value;
    }

    /// <summary>
    /// Reads the modules with <paramref name="openFile"/> (null: no such file). Null without the driver
    /// (<paramref name="driver"/> null) or when a module is missing: then there is no music at all.
    /// </summary>
    // [APPROX] The original finds out only when it loads the piece (disk request 186C:0A6C, dropped by F2 = A) and goes on without
    // that piece; here a missing module counts like a start without FXDRIVER.EXE (int 64h vector 0), because the tables need all three.
    public static MusicFiles? Read(byte[]? driver, Func<string, byte[]?> openFile)
    {
        if (driver is null) return null;
        var modules = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var piece in MusicSchedule.GamePieces)
        {
            string name = piece.File + ".CMF";
            if (openFile(name) is not { } file) return null;
            modules[name] = file;
        }
        return new MusicFiles(driver, modules);
    }

    /// <summary>The unpacked driver (never changed).</summary>
    public FxDriverImage Driver { get; }

    /// <summary>The bytes of a module by its DOS name, from memory (never changed); null if it is none of the game's.</summary>
    public byte[]? Open(string name) => _modules.GetValueOrDefault(name);

    /// <summary>
    /// The tables of the game's pieces (<see cref="MusicSchedule.Tables"/>); waits until they are recorded, so what the game reads
    /// from them never depends on how fast the computer is.
    /// </summary>
    public IReadOnlyDictionary<(MusicSchedule.Piece Piece, int SubTick), MusicTimetable> Tables => _recording.GetAwaiter().GetResult().Tables;
}
