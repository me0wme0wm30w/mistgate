using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_GET_DOMINION_TAX_INFO -> WORLD_CLIENT_GET_DOMINION_TAX_INFO. Collected tax per money type.
/// </summary>
[Packet(PacketType.ClientWorldGetDominionTaxInfo)]
public sealed class GetDominionTaxInfoHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_GET_DOMINION_TAX_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_DOMINION_TAX_INFO req)
    {
        var response = new WORLD_CLIENT_GET_DOMINION_TAX_INFO { DominionTid = req.DominionTid };
        response.DominionTaxInfoList.AddRange(await dominions.TaxInfosAsync(req.DominionTid));

        await dominions.Guilds.SaveAsync();

        await ctx.SendAsync(PacketType.WorldClientGetDominionTaxInfo, response);
    }
}
