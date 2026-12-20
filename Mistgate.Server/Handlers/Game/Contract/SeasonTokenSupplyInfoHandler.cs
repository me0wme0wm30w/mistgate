using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_SEASON_TOKEN_SUPPLY_INFO -> GAME_CLIENT_SEASON_TOKEN_SUPPLY_INFO: total / minted supply of a season
/// token, a contract value. No chain here: 0.
/// </summary>
[NoServerEffect("on-chain token supply read; nothing server-side behind it")]
[Packet(PacketType.ClientGameSeasonTokenSupplyInfo)]
public sealed class SeasonTokenSupplyInfoHandler : PacketHandler<CLIENT_GAME_SEASON_TOKEN_SUPPLY_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEASON_TOKEN_SUPPLY_INFO req)
    {
        await ctx.SendAsync(PacketType.GameClientSeasonTokenSupplyInfo, new GAME_CLIENT_SEASON_TOKEN_SUPPLY_INFO
        {
            TotalSupply = "0",
            MintingSeasonToken = "0",
            TokenType = req.TokenType,
        });
    }
}
