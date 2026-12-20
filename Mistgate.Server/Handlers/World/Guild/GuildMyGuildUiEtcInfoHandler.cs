using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_MY_GUILD_UI_ETC_INFO -> WORLD_CLIENT_GUILD_MY_GUILD_UI_ETC_INFO. Exp, ranking, development and
/// dominion summary.
/// </summary>
[Packet(PacketType.ClientWorldGuildMyGuildUiEtcInfo)]
public sealed class GuildMyGuildUiEtcInfoHandler(
    GuildService guilds,
    GuildDevelopService develop,
    DominionService dominions)
    : PacketHandler<CLIENT_WORLD_GUILD_MY_GUILD_UI_ETC_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MY_GUILD_UI_ETC_INFO req)
    {
        var response = new WORLD_CLIENT_GUILD_MY_GUILD_UI_ETC_INFO();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            response.GuildUid = (ulong)guild.Id;
            response.GuildExp = guild.Exp;
            response.TotalCombatPoint = await guilds.TotalCombatPointAsync(guild.Id);
            response.Rank = await guilds.RankAsync(guild);
            response.Tendency = (uint)guild.Tendency;
            response.DevelopGroupLevelList.AddRange(await develop.GroupLevelsAsync(guild.Id));

            var ownedDominions = await dominions.OwnedByAsync(guild.Id);
            response.DominionIndex.AddRange(ownedDominions.Select(dominion => (uint)dominion.Id));

            response.DevelopSkillInfo.AddRange(await develop.ActiveSkillsAsync(guild.Id));
            response.RecommendId = guild.RecommendDevelopIndex;
            response.MemberCount = await guilds.MemberCountAsync(guild.Id);
            response.MemberMaxCount = guilds.MaxMembers(guild.Level);
            response.MasterName = guild.MasterName;
            response.LastBoxOpenTime = (ulong)guild.LastBoxOpenTime;
            response.SanctumInfo = new _sanctum_info();
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMyGuildUiEtcInfo, response);
    }
}
