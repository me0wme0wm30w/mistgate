using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_EXCEPT_ATTACK_GUILD_LIST (60357) -> GAME_CLIENT_EXCEPT_ATTACK_GUILD_LIST. Allies and attack exceptions.
/// </summary>
[Packet(PacketType.ClientGameExceptAttackGuildList)]
public sealed class ExceptAttackGuildListHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_GAME_EXCEPT_ATTACK_GUILD_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EXCEPT_ATTACK_GUILD_LIST req)
    {
        var reply = new GAME_CLIENT_EXCEPT_ATTACK_GUILD_LIST();
        if (await guilds.MineAsync(ctx.Session.CharacterId) is (var guild, _))
        {
            reply.AllianceList.AddRange(await RelatedGuildsAsync(guild.Id, GuildRelationKind.Alliance));
            reply.ExceptAttackList.AddRange(await RelatedGuildsAsync(guild.Id, GuildRelationKind.ExceptAttack));
        }

        await ctx.SendAsync(PacketType.GameClientExceptAttackGuildList, reply);
    }

    private async Task<List<_guild_info>> RelatedGuildsAsync(long guildId, GuildRelationKind kind)
    {
        var relations = await diplomacy.FromAsync(guildId, kind);

        return await diplomacy.InfosAsync(relations.Select(relation => relation.TargetGuildId));
    }
}
