using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Login;

/// <summary>
/// CLIENT_LOBBY_VOICE_DOWNLOAD_COMPLETE: the client finished downloading voice packs; logged (no reply id).
/// </summary>
[NoServerEffect("Voice pack download notice (client resources); no game state, no reply id.")]
[Packet(PacketType.ClientLobbyVoiceDownloadComplete)]
public sealed class VoiceDownloadCompleteHandler : PacketHandler<CLIENT_LOBBY_VOICE_DOWNLOAD_COMPLETE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_VOICE_DOWNLOAD_COMPLETE req)
    {
        ctx.Log.LogDebug("voice download complete for account {Account}", req.AccountUid);

        return Task.CompletedTask;
    }
}
