using Mistgate.Game;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_CAPTCHA_REAUTH -> GAME_CLIENT_CAPTCHA_REAUTH: accept the captcha token and schedule the next check in 24
/// h.
/// </summary>
[Packet(PacketType.ClientGameCaptchaReauth)]
public sealed class CaptchaReauthHandler(ProfileService profiles) : PacketHandler<CLIENT_GAME_CAPTCHA_REAUTH>
{
    private const int ReauthIntervalSeconds = 24 * 60 * 60;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CAPTCHA_REAUTH req)
    {
        var reply = new GAME_CLIENT_CAPTCHA_REAUTH();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (string.IsNullOrWhiteSpace(req.TokenId))
        {
            reply.Result = (int)PacketError.CaptchaDoNotVerifing;
        }
        else
        {
            var profile = await profiles.GetAsync(characterId);
            profile.CaptchaReauthLevel = 0;
            profile.CaptchaNextAuthAt = UnixTime.Now + ReauthIntervalSeconds;
            await profiles.SaveAsync();

            reply.CaptchaNextAuthTimeSec = profile.CaptchaNextAuthAt;
        }

        await ctx.SendAsync(PacketType.GameClientCaptchaReauth, reply);
    }
}
