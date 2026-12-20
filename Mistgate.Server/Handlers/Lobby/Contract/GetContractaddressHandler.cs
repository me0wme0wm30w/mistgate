using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Contract;

/// <summary>
/// CLIENT_LOBBY_GET_CONTRACTADDRESS -> LOBBY_CLIENT_GET_CONTRACTADDRESS: placeholder addresses (no chain).
/// </summary>
[Packet(PacketType.ClientLobbyGetContractaddress)]
public sealed class GetContractaddressHandler : PacketHandler<CLIENT_LOBBY_GET_CONTRACTADDRESS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_GET_CONTRACTADDRESS req)
    {
        await ctx.SendAsync(PacketType.LobbyClientGetContractaddress, new LOBBY_CLIENT_GET_CONTRACTADDRESS
        {
            DracoAddress = WalletService.NullAddress,
            CharacterAddress = WalletService.NullAddress,
            NftCharacterUrl = "",
            HydraAddress = WalletService.NullAddress,
            MirageAddress = WalletService.NullAddress,
            WemixdollarAddress = WalletService.NullAddress,
            MainnetCharacterAddress = WalletService.NullAddress,
        });
    }
}
