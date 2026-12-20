using Mistgate.Updater.Paks;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Which map files a release changed: those held by a pak that is new in the live manifest or gone from the installed one (same name
/// and CRC = same pak). Only those paks' indexes are read. A gone pak whose index cannot be read any more counts as changing every
/// needed file in its scope.
/// </summary>
public static class MapChanges
{
    public static async Task<IReadOnlySet<string>> FindAsync(
        ContentPaks installed,
        ContentPaks live,
        IReadOnlySet<string> needed,
        int parallelism,
        CancellationToken ct)
    {
        var added = Except(live.Manifest, installed.Manifest).Select(pak => (Paks: live, Pak: pak));
        var removed = Except(installed.Manifest, live.Manifest).Select(pak => (Paks: installed, Pak: pak));
        var relevant = added.Concat(removed).Where(x => needed.Any(key => PakScope.MayContain(x.Pak.FileName, key))).ToList();

        var changed = new HashSet<string>(StringComparer.Ordinal);
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallelism), CancellationToken = ct };

        await Parallel.ForEachAsync(relevant, options, async (item, _) =>
        {
            var keys = await KeysAsync(item.Paks, item.Pak, needed);

            lock (changed)
            {
                changed.UnionWith(keys);
            }
        });

        return changed;
    }

    private static async Task<IEnumerable<string>> KeysAsync(ContentPaks paks, PatchFile pak, IReadOnlySet<string> needed)
    {
        try
        {
            var mounted = await paks.OpenAsync(pak);

            return mounted.ByKey.Keys.Where(needed.Contains);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return needed.Where(key => PakScope.MayContain(pak.FileName, key));
        }
    }

    private static IEnumerable<PatchFile> Except(IReadOnlyList<PatchFile> manifest, IReadOnlyList<PatchFile> other)
    {
        var known = other.Select(pak => (pak.FileName, pak.Crc)).ToHashSet();

        return manifest.Where(pak => !known.Contains((pak.FileName, pak.Crc)));
    }
}
