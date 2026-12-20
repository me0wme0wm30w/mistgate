using Mistgate.Game.Guilds.DailyMissions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_GUILD_DAILY_MISSION_DATA -> today's guild daily mission progress (<see cref="GuildDailyMissionService"/>).
/// </summary>
[Packet(PacketType.ClientGameGuildDailyMissionData)]
public sealed class GuildDailyMissionDataHandler(GuildDailyMissionService dailyMissions)
    : PacketHandler<CLIENT_GAME_GUILD_DAILY_MISSION_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_DAILY_MISSION_DATA req)
    {
        var reply = ctx.Session.CharacterId is { } characterId
            ? await dailyMissions.TodayAsync(characterId)
            : new GAME_CLIENT_GUILD_DAILY_MISSION_DATA();

        await ctx.SendAsync(PacketType.GameClientGuildDailyMissionData, reply);
    }
}
