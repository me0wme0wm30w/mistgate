using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_TRANSLATION_LOG: client-side chat translation usage statistics; logged only (no reply id).
/// </summary>
[NoServerEffect("Chat translation usage statistics for the publisher's analytics; no game state.")]
[Packet(PacketType.ClientGameTranslationLog)]
public sealed class TranslationLogHandler : PacketHandler<CLIENT_GAME_TRANSLATION_LOG>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_TRANSLATION_LOG req)
    {
        ctx.Log.LogDebug("translation log type {Type} size {Size}", req.Type, req.Size);

        return Task.CompletedTask;
    }
}
