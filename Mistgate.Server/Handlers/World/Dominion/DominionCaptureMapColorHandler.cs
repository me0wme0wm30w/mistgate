using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_CAPTURE_MAP_COLOR -> WORLD_CLIENT_DOMINION_CAPTURE_MAP_COLOR. The owner master picks the map
/// color of a dominion.
/// </summary>
[Packet(PacketType.ClientWorldDominionCaptureMapColor)]
public sealed class DominionCaptureMapColorHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_CAPTURE_MAP_COLOR>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_CAPTURE_MAP_COLOR req)
    {
        var response = new WORLD_CLIENT_DOMINION_CAPTURE_MAP_COLOR();

        var (dominion, _, _, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.MailDominionNotOwnGuild,
            PacketError.GuildNotMaster);

        if (dominions.Row(req.DominionTid) is null)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionTitleChagneFailNotExistDominion);
        }
        else if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else
        {
            dominion.CaptureMapColorId = req.CaptureMapColorId;
            await dominions.Guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.WorldClientDominionCaptureMapColor, response);
    }
}
