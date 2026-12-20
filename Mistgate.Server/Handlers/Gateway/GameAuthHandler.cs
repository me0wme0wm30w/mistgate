using Mistgate.Game.Accounts;
using Mistgate.Game.Auth;
using Mistgate.Game.Cluster;
using Mistgate.Game.Runtime;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Gateway;

/// <summary>
/// CLIENT_GAME_AUTH (_packet_c_auth {account_uid, auth_key}) -> GAME_CLIENT_AUTH. First packet on the Gateway socket.
/// The key handed out on world / character select (or, for the account's pending transit, the key its client holds) is
/// required: Game.Auth.GatewayAuthService. Keys are signed, so one handed out before a server restart still logs in.
/// The session's world comes from the Front ticket; a reconnect after an expedition / Domination start, a return or a
/// server transfer takes the account's pending transit (Game.WorldServers.WorldRegistry) instead. The client then
/// continues on its own trans server type (lobby list, TRANS_SERVER_SELECT_CHARACTER or
/// TRANS_SERVER_RETURN_SELECT_CHARACTER). In a cluster the connection becomes the account's only one (an older one on
/// any node is closed: Game.Cluster.AccountSessionRegistry). While the server is stopping every authentication is refused
/// (AUTH_ERROR_SERVER_CHECKING), so is a banned account (AUTH_ACCOUNT_BLOCK) and a key that does not authenticate
/// (AUTH_UNAUTHORIZED); each sends the player back to the sign-in.
/// </summary>
[Packet(PacketType.ClientGameAuth)]
[BeforeAuth]
public sealed class GameAuthHandler(
    GatewayAuthService gatewayAuth,
    AccountService accounts,
    WorldRegistry worlds,
    AccountSessionRegistry sessions,
    ServerDrainRegistry drain)
    : PacketHandler<_packet_c_auth>
{
    private const int Unauthorized = (int)PacketError.AuthUnauthorized;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_auth req)
    {
        if (drain.LoginRefusal is not 0 and var refusal)
        {
            await ctx.SendAsync(PacketType.GameClientAuth, new _packet_s_auth { Result = refusal });
            return;
        }

        var login = await gatewayAuth.AuthenticateAsync((long)req.AccountUid, req.AuthKey);
        if (login is not null)
        {
            var account = await accounts.EnsureAsync(login.AccountId);
            if (AccountService.LoginRefusal(account) is not 0 and var banned)
            {
                await ctx.SendAsync(PacketType.GameClientAuth, new _packet_s_auth { Result = banned });
                return;
            }

            ctx.Session.AccountId = account.Id;
            ctx.Session.CharacterId = login.CharacterId ?? ctx.Session.CharacterId;
            await PlaceAsync(ctx, login);
            await sessions.ClaimAsync(ctx.Session);
        }

        ctx.Log.LogInformation(
            "gateway: auth account {Account} as {Presented} (transit {Transit}, world {World})",
            login?.AccountId ?? 0,
            req.AccountUid,
            login?.Transit?.Type,
            ctx.Session.WorldId);

        await ctx.SendAsync(PacketType.GameClientAuth, new _packet_s_auth { Result = login is not null ? 0 : Unauthorized });
    }

    /// <summary>
    /// The session's world: the key's world on a normal login (a stale transit is dropped), the transit's world on a
    /// transit login. A server transfer's transit is used up here; an expedition / Domination / return transit is used up
    /// by the trans-server character select that follows.
    /// </summary>
    private async Task PlaceAsync(PacketContext ctx, GatewayLogin login)
    {
        if (login.Transit is { } transit)
        {
            ctx.Session.WorldId = transit.WorldId;
            if (transit.Type == TransServerType.None)
            {
                await worlds.TakeTransitAsync(login.AccountId);
            }

            return;
        }

        if (login.WorldId > 0)
        {
            ctx.Session.WorldId = login.WorldId;
            await worlds.TakeTransitAsync(login.AccountId);
        }
    }
}
