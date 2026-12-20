using Mistgate.Game.Accounts;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_SERVICE_AUTH {player_key, token_id, device} -> FRONT_CLIENT_SERVICE_AUTH_V3 (user uid + worlds). The
/// player key must be one this server handed out (HTTP /auth/checkAuthVerify or /auth/loginCheck, which create and
/// restore accounts); any other key is refused (AUTH_UNAUTHORIZED) and no account is created here. Refused with
/// AUTH_ERROR_SERVER_CHECKING while the server is stopping and with AUTH_ACCOUNT_BLOCK for a banned account.
/// </summary>
[Packet(PacketType.ClientFrontServiceAuth)]
public sealed class ServiceAuthHandler(
    AccountService accounts,
    WorldRegistry worlds,
    WorldService world,
    ServerDrainRegistry drain)
    : PacketHandler<CLIENT_FRONT_SERVICE_AUTH>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_SERVICE_AUTH req)
    {
        if (drain.LoginRefusal is not 0 and var refusal)
        {
            await ctx.SendAsync(new FRONT_CLIENT_SERVICE_AUTH_V3 { Result = refusal, PlayerKey = req.PlayerKey });
            return;
        }

        var account = await accounts.FindByPlayerKeyAsync(req.PlayerKey);
        if (account is null)
        {
            ctx.Log.LogWarning("front: unknown player key refused");
            await ctx.SendAsync(new FRONT_CLIENT_SERVICE_AUTH_V3 { Result = (int)PacketError.AuthUnauthorized });
            return;
        }

        if (AccountService.LoginRefusal(account) is not 0 and var banned)
        {
            await ctx.SendAsync(new FRONT_CLIENT_SERVICE_AUTH_V3 { Result = banned, PlayerKey = req.PlayerKey });
            return;
        }

        await accounts.TouchLoginAsync(account);
        ctx.Session.AccountId = account.Id;
        ctx.Log.LogInformation("front: account {Id} authenticated", account.Id);

        var reply = new FRONT_CLIENT_SERVICE_AUTH_V3
        {
            Result = 0,
            UserUid = (ulong)account.Id,
            PlayerKey = account.PlayerKey,
        };
        reply.WorldList.AddRange(FrontViews.Worlds(worlds, world));

        await ctx.SendAsync(reply);
    }
}
