using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_REGISTER_USER_ADDRESS {UserAddress} -> remembers the wallet address ->
/// GAME_CLIENT_REGISTER_USER_ADDRESS.
/// </summary>
[Packet(PacketType.ClientGameRegisterUserAddress)]
public sealed class RegisterUserAddressHandler(WalletService wallet) : PacketHandler<CLIENT_GAME_REGISTER_USER_ADDRESS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REGISTER_USER_ADDRESS req)
    {
        var owner = WalletService.Owner(ctx.Session.CharacterId, ctx.Session.AccountId);
        var result = await wallet.RegisterAsync(owner, req.UserAddress ?? "");

        await ctx.SendAsync(PacketType.GameClientRegisterUserAddress, new GAME_CLIENT_REGISTER_USER_ADDRESS
        {
            Result = result,
            UserAddress = result == 0 ? req.UserAddress : await wallet.AddressAsync(owner),
        });
    }
}
