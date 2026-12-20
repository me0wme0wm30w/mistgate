using System.Collections.Concurrent;
using Mistgate.Net;

namespace Mistgate.Game.Social;

/// <summary>
/// Remembers on which connection a character's "friend came online" notice was last sent, so it goes out once per
/// login.
/// Restart: transient; the first login after a restart is announced again.
/// </summary>
public sealed class FriendPresenceRegistry
{
    private readonly ConcurrentDictionary<long, long> _announcedOn = new();

    /// <summary>True the first time it is called for this character on this session.</summary>
    public bool MarkOnline(long characterId, Session session)
    {
        var previous = _announcedOn.GetValueOrDefault(characterId);
        if (previous == session.Id)
        {
            return false;
        }

        _announcedOn[characterId] = session.Id;

        return true;
    }
}
