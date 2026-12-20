using Microsoft.Extensions.Logging;
using Mistgate.Game.Cluster;
using Mistgate.Game.World;

namespace Mistgate.Game.Accounts;

/// <summary>
/// Operator kick: a character playing on this node is saved as a logout does and its connection closed; in a cluster a
/// connection held by another node is closed there (Game.Cluster.AccountSessionRegistry).
/// </summary>
public sealed class PlayerKickService(WorldService world, AccountSessionRegistry sessions, ILogger<PlayerKickService> log)
{
    /// <summary>True when a connection of the character's account was found and closed.</summary>
    public async Task<bool> KickAsync(long characterId, long accountId)
    {
        if (world.Find(characterId) is { } player)
        {
            log.LogInformation("kick: {Name} ({Character}) disconnected by the operator", player.Name, characterId);

            await world.LeaveAsync(player, reason: 0);
            player.Session.Close();

            return true;
        }

        return await sessions.KickAsync(accountId);
    }
}
