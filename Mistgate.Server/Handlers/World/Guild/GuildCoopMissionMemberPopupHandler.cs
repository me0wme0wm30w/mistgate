using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_COOP_MISSION_MEMBER_POPUP -> WORLD_CLIENT_GUILD_COOP_MISSION_MEMBER_POPUP: every member with the
/// coop points it brought to the guild's current mission group. GuildUid 0 = the caller's own guild.
/// </summary>
[Packet(PacketType.ClientWorldGuildCoopMissionMemberPopup)]
public sealed class GuildCoopMissionMemberPopupHandler(GuildService guilds, GuildCoopMissionService coopMissions)
    : PacketHandler<CLIENT_WORLD_GUILD_COOP_MISSION_MEMBER_POPUP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_COOP_MISSION_MEMBER_POPUP req)
    {
        var guildId = req.GuildUid != 0
            ? (long)req.GuildUid
            : (await guilds.MineAsync(ctx.Session.CharacterId))?.Guild.Id ?? 0;

        var response = await coopMissions.MemberPopupAsync(guildId);

        await ctx.SendAsync(PacketType.WorldClientGuildCoopMissionMemberPopup, response);
    }
}
