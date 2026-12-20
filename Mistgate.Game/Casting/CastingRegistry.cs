using System.Collections.Concurrent;

namespace Mistgate.Game.Casting;

/// <summary>
/// Running casts (gathering, chests, warp casts...) per character; a cast is finished or cancelled exactly once.
/// Restart: transient; a cast in progress is cancelled, as on a disconnect.
/// </summary>
public sealed class CastingRegistry
{
    private readonly ConcurrentDictionary<long, CastingState> _casts = new();
    private long _token;

    public CastingState? Current(long characterId) => _casts.GetValueOrDefault(characterId);

    public CastingState Begin(long characterId, int type, ulong target, uint subType, bool auto, TimeSpan duration)
    {
        var token = Interlocked.Increment(ref _token);
        var cast = new CastingState(token, type, target, subType, auto, DateTime.UtcNow + duration);
        _casts[characterId] = cast;

        return cast;
    }

    /// <summary>Remove the cast if it is still the one identified by <paramref name="token"/> (0 = any).</summary>
    public CastingState? End(long characterId, long token = 0)
    {
        if (!_casts.TryGetValue(characterId, out var cast) || (token != 0 && cast.Token != token))
        {
            return null;
        }

        return _casts.TryRemove(new KeyValuePair<long, CastingState>(characterId, cast)) ? cast : null;
    }
}
