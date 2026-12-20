using Microsoft.Extensions.Logging;
using Mistgate.Game.Accounts;
using Mistgate.Game.Auth;
using Mistgate.Game.Cluster;
using Mistgate.Game.Runtime;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// CLIENT_GAME_TRANS_SERVER_AUTH (expedition / Domination arrival, <see cref="TransServerType"/> 1 / 3) and
/// CLIENT_GAME_TRANS_SERVER_RETURN_AUTH (back home, type 2): the client authenticates the reconnected Gateway socket
/// with these instead of CLIENT_GAME_AUTH and continues on GAME_CLIENT_AUTH. The account's pending transit stands in for
/// the official key hand-over and puts the session on the target world; it is bound to the departing client by the key
/// that client holds (<see cref="GatewayAuthService.HoldsKeyAsync(WorldTransit, string)"/>). A return is accepted
/// without a transit too when the key is one of the account's (e.g. after a restart: the character simply comes home);
/// an arrival needs its transit. Like a login, both are refused while the server drains and for a banned account.
/// </summary>
public sealed class TransitAuthService(
    GatewayAuthService gatewayAuth,
    WorldRegistry worlds,
    AccountService accounts,
    ServerDrainRegistry drain,
    AccountSessionRegistry sessions,
    ILogger<TransitAuthService> log)
{
    /// <summary>Returns 0 or the error for GAME_CLIENT_AUTH.result.</summary>
    public async Task<int> AuthenticateAsync(PacketContext ctx, long accountUid, string authKey, bool isReturn)
    {
        if (drain.LoginRefusal is not 0 and var draining)
        {
            return draining;
        }

        if (accountUid == 0 || await accounts.FindAsync(accountUid) is not { } account)
        {
            return (int)PacketError.ServerExpeditionNotExistAuthKey;
        }

        if (AccountService.LoginRefusal(account) is not 0 and var banned)
        {
            return banned;
        }

        var transit = await worlds.TransitOfAsync(accountUid);
        var matches = transit is not null && Expected(transit, isReturn) && await gatewayAuth.HoldsKeyAsync(transit, authKey);
        var comesHome = !matches && isReturn && await gatewayAuth.HoldsKeyAsync(accountUid, null, authKey);

        if (!matches && !comesHome)
        {
            log.LogWarning("trans-server auth: account {Account} refused (transit {Transit})", accountUid, transit?.Type);

            return (int)(transit is { Type: TransServerType.Conquer }
                ? PacketError.ConquerServerNotExistAuthKey
                : PacketError.ServerExpeditionNotExistAuthKey);
        }

        ctx.Session.AccountId = accountUid;
        if (matches)
        {
            ctx.Session.WorldId = transit!.WorldId;
        }

        // Cluster: the account's older connection (on any node) is closed.
        await sessions.ClaimAsync(ctx.Session);

        object kind = isReturn ? "return" : transit!.Type;
        log.LogInformation("trans-server auth: account {Account} {Kind} -> world {World}", accountUid, kind, ctx.Session.WorldId);

        return 0;
    }

    private static bool Expected(WorldTransit transit, bool isReturn) => isReturn
        ? transit.Type == TransServerType.Return
        : transit.Type is TransServerType.Expedition or TransServerType.Conquer;
}
