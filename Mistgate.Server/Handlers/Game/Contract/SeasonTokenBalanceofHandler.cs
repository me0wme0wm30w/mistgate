using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_SEASON_TOKEN_BALANCEOF -> GAME_CLIENT_SEASON_TOKEN_BALANCEOF: the wallet's season token balance, read
/// from the chain by the official server. No chain here: 0, nothing made.
/// </summary>
[NoServerEffect("on-chain season token balance read; the server keeps no token state")]
[Packet(PacketType.ClientGameSeasonTokenBalanceof)]
public sealed class SeasonTokenBalanceofHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_BALANCEOF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_BALANCEOF req)
    {
        await ctx.SendAsync(PacketType.GameClientSeasonTokenBalanceof, new GAME_CLIENT_SEASON_TOKEN_BALANCEOF
        {
            Balanceof = 0,
            BalanceofOrg = "0",
            TokenMakeCount = 0,
            TokenMakeUpdateTime = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            TokenType = req.TokenType,
        });
    }
}
