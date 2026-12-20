using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_PLAYTOKEN_BALANCEOF -> GAME_CLIENT_PLAYTOKEN_BALANCEOF: the wallet's PLAY token balance, read from the
/// chain by the official server. No chain here: 0.
/// </summary>
[NoServerEffect("on-chain PLAY token balance read; the server keeps no token state")]
[Packet(PacketType.ClientGamePlaytokenBalanceof)]
public sealed class PlaytokenBalanceofHandler : PacketHandler<CLIENT_GAME_PLAYTOKEN_BALANCEOF>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PLAYTOKEN_BALANCEOF req)
    {
        await ctx.SendAsync(PacketType.GameClientPlaytokenBalanceof, new GAME_CLIENT_PLAYTOKEN_BALANCEOF
        {
            Balanceof = 0,
            BalanceofOrg = "0",
        });
    }
}
