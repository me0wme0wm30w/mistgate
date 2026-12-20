using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_ACCOUNT_EX_INFO -> GAME_CLIENT_ACCOUNT_EX_INFO: captcha re-auth schedule (stored on the profile; never
/// forced
/// here).
/// </summary>
[Packet(PacketType.ClientGameAccountExInfo)]
public sealed class AccountExInfoHandler(ProfileService profiles) : PacketHandler<CLIENT_GAME_ACCOUNT_EX_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ACCOUNT_EX_INFO req)
    {
        var reply = new GAME_CLIENT_ACCOUNT_EX_INFO();

        if (ctx.Session.CharacterId is { } characterId && await profiles.FindAsync(characterId) is { } profile)
        {
            reply.CaptchaNextAuthTimeSec = profile.CaptchaNextAuthAt;
            reply.CaptchaReauthLevel = profile.CaptchaReauthLevel;
        }

        await ctx.SendAsync(PacketType.GameClientAccountExInfo, reply);
    }
}
