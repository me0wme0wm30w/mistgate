using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_DRACO_BALANCEOF -> GAME_CLIENT_DRACO_BALANCEOF: the wallet's DRACO balance and today's smelting. Both
/// live on chain (the official server queries the token contract); this server runs no chain and refuses smelting, so
/// balance and smelt count are 0.
/// </summary>
[NoServerEffect("on-chain DRACO balance read; the server keeps no DRACO state")]
[Packet(PacketType.ClientGameDracoBalanceof)]
public sealed class DracoBalanceofHandler : PacketHandler<CLIENT_GAME_DRACO_BALANCEOF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRACO_BALANCEOF req)
    {
        await ctx.SendAsync(PacketType.GameClientDracoBalanceof, new GAME_CLIENT_DRACO_BALANCEOF
        {
            Balanceof = 0,
            AccumDarksteel = 0,
            DracoSmeltingCount = 0,
            DracoSmeltingUpdateTime = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        });
    }
}
