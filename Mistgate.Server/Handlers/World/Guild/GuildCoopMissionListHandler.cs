using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_COOP_MISSION_LIST -> WORLD_CLIENT_GUILD_COOP_MISSION_LIST: the guild's cooperative mission
/// period (current group, coop points, the missions on the board and the completed groups with their boss summons).
/// GuildUid 0 = the caller's own guild.
/// </summary>
[Packet(PacketType.ClientWorldGuildCoopMissionList)]
public sealed class GuildCoopMissionListHandler(GuildService guilds, GuildCoopMissionService coopMissions)
    : PacketHandler<CLIENT_WORLD_GUILD_COOP_MISSION_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_COOP_MISSION_LIST req)
    {
        var guildId = req.GuildUid != 0
            ? (long)req.GuildUid
            : (await guilds.MineAsync(ctx.Session.CharacterId))?.Guild.Id ?? 0;

        var response = await coopMissions.ListAsync(guildId);

        await ctx.SendAsync(PacketType.WorldClientGuildCoopMissionList, response);
    }
}
