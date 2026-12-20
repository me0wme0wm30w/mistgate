using CUE4Parse.FileProvider.Objects;
using CUE4Parse.UE4.Pak;

namespace Mistgate.Updater.Paks;

/// <summary>
/// One opened pak (UE 4.27, read by CUE4Parse) with its files by normalized path (<see cref="PakPaths.Normalize"/>).
/// Reads of one pak are serialized; different paks are read in parallel.
/// </summary>
public sealed class MountedPak(PakFileReader reader) : IDisposable
{
    private readonly object _readGate = new();

    public string Name => reader.Name;

    public IEnumerable<GameFile> Files => reader.Files.Values;

    public IReadOnlyDictionary<string, GameFile> ByKey { get; } = reader.Files.Values
        .GroupBy(file => PakPaths.Normalize(file.Path), StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);

    /// <summary>The file's content, decrypted and decompressed.</summary>
    public byte[] Read(GameFile file)
    {
        lock (_readGate)
        {
            return file.Read();
        }
    }

    public void Dispose()
    {
        reader.Dispose();
    }
}
