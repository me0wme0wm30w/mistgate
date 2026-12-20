using System.Security.Cryptography;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front.Auth;

/// <summary>
/// CLIENT_FRONT_AUTH_CUSTOM_TOKEN -> FRONT_CLIENT_AUTH_CUSTOM_TOKEN: issue a custom auth token for an external id
/// (random, per request).
/// </summary>
[NoServerEffect("Issues a custom-auth token for an external SDK; nothing on the game server consumes or stores it.")]
[Packet(PacketType.ClientFrontAuthCustomToken)]
public sealed class AuthCustomTokenHandler : PacketHandler<CLIENT_FRONT_AUTH_CUSTOM_TOKEN>
{
    private const int TokenBytes = 24;

    public override Task HandleAsync(PacketContext ctx, CLIENT_FRONT_AUTH_CUSTOM_TOKEN req)
    {
        var hasCustomId = !string.IsNullOrEmpty(req.CustomId);

        return ctx.SendAsync(PacketType.FrontClientAuthCustomToken, new FRONT_CLIENT_AUTH_CUSTOM_TOKEN
        {
            Result = hasCustomId ? 0 : (int)PacketError.AuthErrorCustomToken,
            CustomId = req.CustomId ?? "",
            CustomToken = hasCustomId ? Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes)) : "",
        });
    }
}
