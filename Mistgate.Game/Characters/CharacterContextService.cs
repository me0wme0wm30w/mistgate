using Microsoft.Extensions.Logging;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Characters;

/// <summary>
/// A PacketContext on another online character's session, to warp / push to party members or instance occupants from a flow
/// that runs on one player's packet (or on a timer, without any).
/// </summary>
public sealed class CharacterContextService(WorldService world, IServiceProvider services)
{
    /// <summary>
    /// <paramref name="current"/> when it is the character's own packet, else a context on its session (same frame / scope as
    /// <paramref name="current"/>, or this scope and <paramref name="log"/>). Null when the character is offline.
    /// </summary>
    public PacketContext? For(PacketContext? current, long characterId, ILogger log)
    {
        if (current is not null && current.Session.CharacterId == characterId)
        {
            return current;
        }

        if (world.Find(characterId) is not { } player)
        {
            return null;
        }

        return new PacketContext(
            player.Session,
            current?.Frame ?? default,
            current?.Services ?? services,
            current?.Log ?? log);
    }
}
