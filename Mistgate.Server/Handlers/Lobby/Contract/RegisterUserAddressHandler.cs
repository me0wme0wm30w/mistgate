using Mistgate.Game.Accounts;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Contract;

/// <summary>
/// CLIENT_LOBBY_REGISTER_USER_ADDRESS {UserAddress} -> remembers the account wallet address
/// -> LOBBY_CLIENT_REGISTER_USER_ADDRESS.
/// </summary>
[Packet(PacketType.ClientLobbyRegisterUserAddress)]
public sealed class RegisterUserAddressHandler(WalletService wallet) : PacketHandler<CLIENT_LOBBY_REGISTER_USER_ADDRESS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_REGISTER_USER_ADDRESS req)
    {
        // Account wallets are stored under the negated account id.
        var owner = -(long)(ctx.Session.AccountId ?? (long)req.AccountUid);
        var result = await wallet.RegisterAsync(owner, req.UserAddress ?? "");
        var address = result == 0 ? req.UserAddress : await wallet.AddressAsync(owner);

        await ctx.SendAsync(PacketType.LobbyClientRegisterUserAddress, new LOBBY_CLIENT_REGISTER_USER_ADDRESS
        {
            Result = result,
            UserAddress = address,
        });
    }
}
