using System.Collections.Concurrent;
using CUE4Parse.Encryption.Aes;
using Mistgate.Updater.Paks.Models;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Paks;

/// <summary>
/// The content paks of one release, opened on demand (each once; local copy or ranged CDN reads) to find which pak serves a file:
/// the newest pak holding it, in patch order. Thread-safe; disposing closes every opened pak.
/// </summary>
public sealed class ContentPaks(
    PakOpener opener,
    FAesKey key,
    PatchLocation location,
    IReadOnlyList<PatchFile> manifest,
    CancellationToken ct) : IDisposable
{
    private readonly ConcurrentDictionary<string, Lazy<Task<MountedPak>>> _opened = new(StringComparer.Ordinal);

    public IReadOnlyList<PatchFile> Manifest => manifest;

    public Task<MountedPak> OpenAsync(PatchFile pak)
    {
        var opening = _opened.GetOrAdd(
            pak.FileName,
            _ => new Lazy<Task<MountedPak>>(() => Task.Run(() => opener.OpenManifestPak(location, pak, key, ct), ct)));

        return opening.Value;
    }

    /// <summary>The newest pak of the manifest holding <paramref name="key"/> (a normalized path), or null.</summary>
    public async Task<MountedFile?> FindAsync(string key)
    {
        var candidates = manifest
            .Where(pak => PakScope.MayContain(pak.FileName, key))
            .OrderByDescending(pak => pak.FileName, Comparer<string>.Create(PakScope.Compare));

        foreach (var pak in candidates)
        {
            var mounted = await OpenAsync(pak);
            if (mounted.ByKey.TryGetValue(key, out var file))
            {
                return new MountedFile(mounted, file);
            }
        }

        return null;
    }

    public void Dispose()
    {
        foreach (var opening in _opened.Values.Where(o => o.IsValueCreated))
        {
            if (opening.Value.IsCompletedSuccessfully)
            {
                opening.Value.Result.Dispose();
            }
        }
    }
}
