using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_GET_CONTRACTADDRESS -> GAME_CLIENT_GET_CONTRACTADDRESS: placeholder addresses (no chain).
/// </summary>
[Packet(PacketType.ClientGameGetContractaddress)]
public sealed class GetContractaddressHandler : PacketHandler<CLIENT_GAME_GET_CONTRACTADDRESS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CONTRACTADDRESS req)
    {
        await ctx.SendAsync(PacketType.GameClientGetContractaddress, new GAME_CLIENT_GET_CONTRACTADDRESS
        {
            DracoAddress = WalletService.NullAddress,
            CharacterAddress = WalletService.NullAddress,
            NftCharacterUrl = "",
            HydraAddress = WalletService.NullAddress,
            MirageAddress = WalletService.NullAddress,
            WemixdollarAddress = WalletService.NullAddress,
            PlayAddress = WalletService.NullAddress,
            GdrAddress = WalletService.NullAddress,
            TokenpaymentAddress = WalletService.NullAddress,
            GtnavigatorAddress = WalletService.NullAddress,
            MainnetCharacterAddress = WalletService.NullAddress,
            Exdra2Address = WalletService.NullAddress,
        });
    }
}
