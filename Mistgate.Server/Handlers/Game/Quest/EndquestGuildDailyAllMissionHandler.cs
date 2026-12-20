using Mistgate.Game.Guilds.DailyMissions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_ENDQUEST_GUILD_DAILY_ALL_MISSION -> GAME_CLIENT_ENDQUEST_GUILD_DAILY_ALL_MISSION {indexs, states,
/// costInfos, rewardItem, clearcnts, result}: turn in every finished clan daily mission of today, member and guild
/// rewards included (<see cref="GuildDailyMissionService.TurnInAllAsync"/>). Without a clan -> GUILD_NOT_MEMBER.
/// </summary>
[Packet(PacketType.ClientGameEndquestGuildDailyAllMission)]
public sealed class EndquestGuildDailyAllMissionHandler(GuildDailyMissionService dailyMissions)
    : PacketHandler<CLIENT_GAME_ENDQUEST_GUILD_DAILY_ALL_MISSION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENDQUEST_GUILD_DAILY_ALL_MISSION req)
    {
        var reply = ctx.Session.CharacterId is { } characterId
            ? await dailyMissions.TurnInAllAsync(characterId)
            : new GAME_CLIENT_ENDQUEST_GUILD_DAILY_ALL_MISSION { Result = (int)PacketError.GuildNotMember };

        await ctx.SendAsync(reply);
    }
}
