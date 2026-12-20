using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_ALLIANCE_GUILD_LIST -> GAME_CLIENT_ALLIANCE_GUILD_LIST: the clans allied with the player's clan
/// (alliance chat recipients; GuildDiplomacyService alliances). Empty without a clan.
/// </summary>
[Packet(PacketType.ClientGameAllianceGuildList)]
public sealed class AllianceGuildListHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_GAME_ALLIANCE_GUILD_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ALLIANCE_GUILD_LIST req)
    {
        var reply = new GAME_CLIENT_ALLIANCE_GUILD_LIST();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is (var guild, _))
        {
            foreach (var relation in await diplomacy.FromAsync(guild.Id, GuildRelationKind.Alliance))
            {
                if (await guilds.FindAsync(relation.TargetGuildId) is not { } ally)
                {
                    continue;
                }

                reply.AllianceGuildList.Add(new _alliance_guild_info
                {
                    GuildUid = (ulong)ally.Id,
                    GuildName = ally.Name,
                    WorldId = (uint)ally.WorldId,
                });
            }
        }

        await ctx.SendAsync(PacketType.GameClientAllianceGuildList, reply);
    }
}
