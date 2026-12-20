using Mistgate.Config;
using Mistgate.Game.Accounts;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_AUTH_LOGIN_TEST {email} (dev login) -> FRONT_CLIENT_AUTH_LOGIN_V3. Only with
/// ServerConfig.Developer.UnverifiedFrontLogins (AUTH_UNAUTHORIZED otherwise); refused with AUTH_ERROR_SERVER_CHECKING
/// while the server is stopping.
/// </summary>
[Packet(PacketType.ClientFrontAuthLoginTest)]
public sealed class AuthLoginTestHandler(
    AccountService accounts,
    WorldRegistry worlds,
    WorldService world,
    ServerDrainRegistry drain,
    ServerConfig config)
    : PacketHandler<CLIENT_FRONT_AUTH_LOGIN_TEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_AUTH_LOGIN_TEST req)
    {
        if (drain.LoginRefusal is not 0 and var refusal)
        {
            await ctx.SendAsync(new FRONT_CLIENT_AUTH_LOGIN_V3 { Result = refusal, Email = req.Email });
            return;
        }

        if (!config.Developer.UnverifiedFrontLogins)
        {
            ctx.Log.LogWarning("front: unverified login refused (Developer.UnverifiedFrontLogins is off)");
            await ctx.SendAsync(new FRONT_CLIENT_AUTH_LOGIN_V3 { Result = (int)PacketError.AuthUnauthorized, Email = req.Email });
            return;
        }

        var (account, _) = await accounts.GetOrCreateAsync($"test:{req.Email}");
        if (AccountService.LoginRefusal(account) is not 0 and var banned)
        {
            await ctx.SendAsync(new FRONT_CLIENT_AUTH_LOGIN_V3 { Result = banned, Email = req.Email });
            return;
        }

        ctx.Session.AccountId = account.Id;

        var reply = new FRONT_CLIENT_AUTH_LOGIN_V3
        {
            Result = 0,
            UserUid = (ulong)account.Id,
            Email = req.Email,
        };
        reply.WorldList.AddRange(FrontViews.Worlds(worlds, world));

        await ctx.SendAsync(reply);
    }
}
