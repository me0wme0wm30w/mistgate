using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_GET_DOMINION_SABUK_GUILD_TITLE_INFO -> WORLD_CLIENT_GET_DOMINION_SABUK_GUILD_TITLE_INFO. Sabuk guild
/// titles per world.
/// </summary>
[Packet(PacketType.ClientWorldGetDominionSabukGuildTitleInfo)]
public sealed class GetDominionSabukGuildTitleInfoHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_GET_DOMINION_SABUK_GUILD_TITLE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_DOMINION_SABUK_GUILD_TITLE_INFO req)
    {
        var titles = await dominions.AppointmentsAsync(
            GuildWarRules.SabukDominionId,
            DominionAppointmentKind.SabukGuildTitle);

        var response = new WORLD_CLIENT_GET_DOMINION_SABUK_GUILD_TITLE_INFO();
        foreach (var title in titles)
        {
            var holder = await dominions.Guilds.FindAsync(title.TargetId);
            response.DominionSabukGuildTitleInfoList.Add(new _dominion_sabuk_guild_title_info
            {
                TitleId = title.Tid,
                WorldId = (uint)title.WorldId,
                TitleGuildId = (ulong)title.TargetId,
                GuildInfo = GuildService.Simple(holder),
            });
        }

        await ctx.SendAsync(PacketType.WorldClientGetDominionSabukGuildTitleInfo, response);
    }
}
