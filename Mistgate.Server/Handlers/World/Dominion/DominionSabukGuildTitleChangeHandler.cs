using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_SABUK_GUILD_TITLE_CHANGE -> WORLD_CLIENT_DOMINION_SABUK_GUILD_TITLE_CHANGE. The sabuk master
/// gives a guild title per world.
/// </summary>
[Packet(PacketType.ClientWorldDominionSabukGuildTitleChange)]
public sealed class DominionSabukGuildTitleChangeHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_SABUK_GUILD_TITLE_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_SABUK_GUILD_TITLE_CHANGE req)
    {
        var response = new WORLD_CLIENT_DOMINION_SABUK_GUILD_TITLE_CHANGE();

        var (dominion, _, _, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            GuildWarRules.SabukDominionId,
            PacketError.DominionTitleChagneFailNotMatchGuild,
            PacketError.DominionTitleChagneFailNotAuthority);
        var target = req.TitleGuildId == 0 ? null : await dominions.Guilds.FindAsync((long)req.TitleGuildId);

        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else if (req.TitleGuildId != 0 && target is null)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTitleChagneFailNotExistGuild);
        }
        else
        {
            await ChangeTitleAsync(req, dominion, target, response);
        }

        await ctx.SendAsync(PacketType.WorldClientDominionSabukGuildTitleChange, response);
    }

    private async Task ChangeTitleAsync(
        CLIENT_WORLD_DOMINION_SABUK_GUILD_TITLE_CHANGE req,
        Domain.Dominions.Dominion dominion,
        Domain.Guilds.Guild? target,
        WORLD_CLIENT_DOMINION_SABUK_GUILD_TITLE_CHANGE response)
    {
        var titles = await dominions.AppointmentsAsync(dominion.Id, DominionAppointmentKind.SabukGuildTitle);

        // A guild holds one title; a title is held by one guild per world.
        var replaced = titles.Where(title =>
            (title.Tid == req.TitleId && title.WorldId == (int)req.WorldId)
            || (target is not null && title.TargetId == target.Id));

        foreach (var title in replaced)
        {
            if (title.Tid != req.TitleId)
            {
                response.ResetTitleId = title.Tid;
            }

            dominions.Remove(title);
        }

        if (target is not null)
        {
            dominions.Appoint(
                dominion.Id,
                DominionAppointmentKind.SabukGuildTitle,
                req.TitleId,
                target.Id,
                target.Name,
                (int)req.WorldId);
        }

        await dominions.Guilds.SaveAsync();

        response.DominionSabukGuildTitleInfo = new _dominion_sabuk_guild_title_info
        {
            TitleId = req.TitleId,
            WorldId = req.WorldId,
            TitleGuildId = req.TitleGuildId,
            GuildInfo = GuildService.Simple(target),
        };

        if (target is not null)
        {
            await dominions.Guilds.BroadcastAsync(
                target.Id,
                PacketType.WorldClientDominionSabukGuildTitleChange,
                response);
        }
    }
}
