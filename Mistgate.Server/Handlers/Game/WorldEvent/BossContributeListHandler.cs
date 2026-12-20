using Mistgate.Game.Bosses;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.WorldEvent;

/// <summary>
/// CLIENT_GAME_BOSS_CONTRIBUTE_LIST -> GAME_CLIENT_BOSS_CONTRIBUTE_LIST: the ranking of the boss fought in the player's
/// zone (else the last one killed there), one group per rank: a party's members each with their own damage, or the
/// character alone.
/// </summary>
[Packet(PacketType.ClientGameBossContributeList)]
public sealed class BossContributeListHandler(BossContributionService contributions)
    : PacketHandler<CLIENT_GAME_BOSS_CONTRIBUTE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BOSS_CONTRIBUTE_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_BOSS_CONTRIBUTE_LIST();

        if (await contributions.CurrentAsync(characterId) is { } standing)
        {
            foreach (var unit in contributions.Listed(standing))
            {
                var group = new _contribute_info();
                group.ContributeInfo.AddRange(unit.Members.Select(member =>
                    BossContributionService.Entry(member, unit, standing.TotalDamage)));

                reply.ContributeList.Add(group);
            }
        }

        await ctx.SendAsync(PacketType.GameClientBossContributeList, reply);
    }
}
