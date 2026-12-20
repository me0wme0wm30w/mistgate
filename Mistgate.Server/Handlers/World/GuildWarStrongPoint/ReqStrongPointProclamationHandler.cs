using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarStrongPoint;

/// <summary>
/// CLIENT_WORLD_REQ_STRONG_POINT_PROCLAMATION (60596) -> WORLD_CLIENT_ACK_STRONG_POINT_PROCLAMATION. The owning guild's
/// master sets the strong point notice.
/// </summary>
[Packet(PacketType.ClientWorldReqStrongPointProclamation)]
public sealed class ReqStrongPointProclamationHandler(GameTables data, GuildService guilds, DominionService dominions)
    : PacketHandler<CLIENT_WORLD_REQ_STRONG_POINT_PROCLAMATION>
{
    private const int DefaultMaxLength = 1000;
    private const int DefaultMaxLines = 30;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_STRONG_POINT_PROCLAMATION req)
    {
        var reply = new WORLD_CLIENT_ACK_STRONG_POINT_PROCLAMATION
        {
            StrongPointTid = req.StrongPointTid,
            OccupyGuildProclamation = req.OccupyGuildProclamation,
        };

        reply.Result = await SetProclamation(ctx, req);

        await ctx.SendAsync(PacketType.WorldClientAckStrongPointProclamation, reply);
    }

    private async Task<uint> SetProclamation(PacketContext ctx, CLIENT_WORLD_REQ_STRONG_POINT_PROCLAMATION req)
    {
        var text = req.OccupyGuildProclamation;

        if (data.Table("GUILD_WAR_STRONG_POINT").Find("StrongPointId", req.StrongPointTid) is null)
        {
            return GuildService.ErrorResult(PacketError.StrongPointErrorNotExistOccupationInfo);
        }

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorResult(PacketError.StrongPointErrorNotFindGuild);
        }

        var dominion = await dominions.GetAsync(req.StrongPointTid);
        if (dominion.OwnerGuildId != guild.Id)
        {
            return GuildService.ErrorResult(PacketError.StrongPointErrorIsNotOccupyGuild);
        }

        if (member.Grade != GuildService.GradeMaster)
        {
            return GuildService.ErrorResult(PacketError.GuildNotMaster);
        }

        if (!FitsNoticeLimits(text))
        {
            return GuildService.ErrorResult(PacketError.StrongPointErrorSameGuildProclamationLength);
        }

        if (dominion.Proclamation == text)
        {
            return GuildService.ErrorResult(PacketError.StrongPointErrorSameGuildProclamation);
        }

        dominion.Proclamation = text;
        await guilds.SaveAsync();

        return 0;
    }

    private bool FitsNoticeLimits(string text)
    {
        var lineBreaks = text.Count(character => character == '\n');

        return text.Length <= guilds.Info("GuildStrongPointNoticeMaxLength", DefaultMaxLength)
            && lineBreaks < guilds.Info("GuildStrongPointNoticeMaxMultilineCount", DefaultMaxLines);
    }
}
