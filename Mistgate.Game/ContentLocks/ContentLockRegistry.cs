using Mistgate.Config;
using Mistgate.Protocol;

namespace Mistgate.Game.ContentLocks;

/// <summary>
/// GM content locks (contents type, value, lock flag) reported to the client on login in the game and lobby content
/// lock lists. Officially an operator tool sets them at runtime; here they come from
/// <see cref="ServerConfig.ContentLocks"/> ("type:value" entries), editable at run time from the admin settings.
/// </summary>
public sealed class ContentLockRegistry(ServerConfig config)
{
    public const int Locked = 1;

    /// <summary>The parsed locks and the configured list they came from (a live settings change replaces the list).</summary>
    private Tuple<List<string>, List<_gm_contents_lock>>? _locks;

    public IReadOnlyList<_gm_contents_lock> Locks
    {
        get
        {
            var entries = config.ContentLocks;
            var cached = _locks;
            if (cached is null || !ReferenceEquals(cached.Item1, entries))
            {
                cached = Tuple.Create(entries, Parse(entries));
                _locks = cached;
            }

            return cached.Item2;
        }
    }

    private static List<_gm_contents_lock> Parse(IEnumerable<string> entries)
    {
        return entries
            .Select(entry => entry.Split(':', StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length >= 1 && int.TryParse(parts[0], out _))
            .Select(parts => new _gm_contents_lock
            {
                ContentsType = int.Parse(parts[0]),
                ContentsValue = parts.Length > 1 && int.TryParse(parts[1], out var value) ? value : 0,
                ContentsLock = Locked,
            })
            .DistinctBy(contentLock => (contentLock.ContentsType, contentLock.ContentsValue))
            .ToList();
    }
}
