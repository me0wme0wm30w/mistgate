using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_ALLIANCE_LIST -> WORLD_CLIENT_GUILD_ALLIANCE_LIST. Allies, received and sent alliance requests.
/// </summary>
[Packet(PacketType.ClientWorldGuildAllianceList)]
public sealed class GuildAllianceListHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_ALLIANCE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_ALLIANCE_LIST req)
    {
        var response = new WORLD_CLIENT_GUILD_ALLIANCE_LIST();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            var allies = await diplomacy.FromAsync(guild.Id, GuildRelationKind.Alliance);
            var allyIds = allies.Select(relation => relation.TargetGuildId);
            response.AllianceList.AddRange(await diplomacy.InfosAsync(allyIds));

            var received = await diplomacy.ToAsync(guild.Id, GuildRelationKind.AllianceApplicant);
            var receivedFromIds = received.Select(relation => relation.GuildId);
            response.AllianceReceiveApplicantList.AddRange(await diplomacy.InfosAsync(receivedFromIds));

            var sent = await diplomacy.FromAsync(guild.Id, GuildRelationKind.AllianceApplicant);
            var sentToIds = sent.Select(relation => relation.TargetGuildId);
            response.AllianceApplicantList.AddRange(await diplomacy.InfosAsync(sentToIds));
        }

        await ctx.SendAsync(PacketType.WorldClientGuildAllianceList, response);
    }
}
