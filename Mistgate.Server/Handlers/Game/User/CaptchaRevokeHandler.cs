using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>CLIENT_GAME_CAPTCHA_REVOKE -> GAME_CLIENT_CAPTCHA_REVOKE: clear the captcha schedule.</summary>
[Packet(PacketType.ClientGameCaptchaRevoke)]
public sealed class CaptchaRevokeHandler(ProfileService profiles) : PacketHandler<CLIENT_GAME_CAPTCHA_REVOKE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CAPTCHA_REVOKE req)
    {
        var reply = new GAME_CLIENT_CAPTCHA_REVOKE();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var profile = await profiles.GetAsync(characterId);
            profile.CaptchaReauthLevel = 0;
            profile.CaptchaNextAuthAt = 0;
            await profiles.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientCaptchaRevoke, reply);
    }
}
