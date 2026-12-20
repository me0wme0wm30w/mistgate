using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_GET_DOMINION_INFO_BY_ID -> WORLD_CLIENT_GET_DOMINION_INFO_BY_ID. One dominion's state.
/// </summary>
[Packet(PacketType.ClientWorldGetDominionInfoById)]
public sealed class GetDominionInfoByIdHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_GET_DOMINION_INFO_BY_ID>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_DOMINION_INFO_BY_ID req)
    {
        var response = new WORLD_CLIENT_GET_DOMINION_INFO_BY_ID();

        if (dominions.Row(req.DominionTid) is not null)
        {
            // GetAsync may create the dominion's state on first use, so persist before building the info.
            var dominion = await dominions.GetAsync(req.DominionTid);
            await dominions.Guilds.SaveAsync();
            response.DominionInfo = await dominions.InfoAsync(dominion);
        }
        else
        {
            response.DominionInfo = new _dominion_info { DominionId = req.DominionTid };
        }

        await ctx.SendAsync(PacketType.WorldClientGetDominionInfoById, response);
    }
}
