using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_GET_DOMINION_INFO -> WORLD_CLIENT_GET_DOMINION_INFO. All dominions (GUILD_DOMINION) with owner, tax,
/// storage and prizes.
/// </summary>
[Packet(PacketType.ClientWorldGetDominionInfo)]
public sealed class GetDominionInfoHandler(DominionService dominions) : PacketHandler<CLIENT_WORLD_GET_DOMINION_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_DOMINION_INFO req)
    {
        var allDominions = new List<Domain.Dominions.Dominion>();
        foreach (var row in dominions.Rows)
        {
            allDominions.Add(await dominions.GetAsync(row.Int("DominionId")));
        }

        await dominions.Guilds.SaveAsync();

        var response = new WORLD_CLIENT_GET_DOMINION_INFO();
        foreach (var dominion in allDominions)
        {
            response.DominionInfoList.Add(await dominions.InfoAsync(dominion));
        }

        await ctx.SendAsync(PacketType.WorldClientGetDominionInfo, response);
    }
}
