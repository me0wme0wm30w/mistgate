using Mistgate.Config;
using Mistgate.Game.Accounts;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_AUTH_LOGIN (SDK id-token login) -> FRONT_CLIENT_AUTH_LOGIN_V3. The id token cannot be verified here, so
/// the login is refused (AUTH_UNAUTHORIZED) unless ServerConfig.Developer.UnverifiedFrontLogins is on; then it logs in
/// by e-mail / SDK user id. Refused with AUTH_ERROR_SERVER_CHECKING while the server is stopping and with
/// AUTH_ACCOUNT_BLOCK for a banned account.
/// </summary>
[Packet(PacketType.ClientFrontAuthLogin)]
public sealed class AuthLoginHandler(
    AccountService accounts,
    WorldRegistry worlds,
    WorldService world,
    ServerDrainRegistry drain,
    ServerConfig config)
    : PacketHandler<CLIENT_FRONT_AUTH_LOGIN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_AUTH_LOGIN req)
    {
        if (drain.LoginRefusal is not 0 and var refusal)
        {
            await ctx.SendAsync(new FRONT_CLIENT_AUTH_LOGIN_V3 { Result = refusal });
            return;
        }

        if (!config.Developer.UnverifiedFrontLogins)
        {
            ctx.Log.LogWarning("front: unverified login refused (Developer.UnverifiedFrontLogins is off)");
            await ctx.SendAsync(new FRONT_CLIENT_AUTH_LOGIN_V3 { Result = (int)PacketError.AuthUnauthorized });
            return;
        }

        var login = string.IsNullOrEmpty(req.Email) ? $"sdk{req.SdkType}:{req.AuthUserId}" : req.Email;
        var (account, _) = await accounts.GetOrCreateAsync(login);
        if (AccountService.LoginRefusal(account) is not 0 and var banned)
        {
            await ctx.SendAsync(new FRONT_CLIENT_AUTH_LOGIN_V3 { Result = banned });
            return;
        }

        ctx.Session.AccountId = account.Id;

        var reply = new FRONT_CLIENT_AUTH_LOGIN_V3
        {
            Result = 0,
            UserUid = (ulong)account.Id,
            Email = account.Login,
        };
        reply.WorldList.AddRange(FrontViews.Worlds(worlds, world));

        await ctx.SendAsync(reply);
    }
}
