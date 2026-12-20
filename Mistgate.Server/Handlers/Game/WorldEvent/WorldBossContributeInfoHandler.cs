using Mistgate.Game.Bosses;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.WorldEvent;

/// <summary>
/// CLIENT_GAME_WORLD_BOSS_CONTRIBUTE_INFO -> GAME_CLIENT_WORLD_BOSS_CONTRIBUTE_INFO: the ranks of the boss fought in the
/// player's zone (else the last one killed there), a party as one rank, plus the player's own rank.
/// </summary>
[Packet(PacketType.ClientGameWorldBossContributeInfo)]
public sealed class WorldBossContributeInfoHandler(BossContributionService contributions)
    : PacketHandler<CLIENT_GAME_WORLD_BOSS_CONTRIBUTE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WORLD_BOSS_CONTRIBUTE_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var standing = await contributions.CurrentAsync(characterId);
        var reply = new GAME_CLIENT_WORLD_BOSS_CONTRIBUTE_INFO { MyContribute = contributions.Own(standing, characterId) };

        if (standing is not null)
        {
            reply.ContributeList.AddRange(contributions.Listed(standing)
                .Select(unit => BossContributionService.Entry(unit, standing.TotalDamage)));
        }

        await ctx.SendAsync(PacketType.GameClientWorldBossContributeInfo, reply);
    }
}
