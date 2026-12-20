using System.Globalization;
using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_SHARE_STAGE_INFO -> shares the player's location (share_type 2, msg = stage:x,y,z) on a channel or as a
/// whisper.
/// </summary>
[Packet(PacketType.ClientGameShareStageInfo)]
public sealed class ShareStageInfoHandler(PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_GAME_SHARE_STAGE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SHARE_STAGE_INFO req)
    {
        if (presence.Me(ctx) is not { } player)
        {
            return;
        }

        var position = player.Position;
        var location = string.Create(
            CultureInfo.InvariantCulture,
            $"{player.StageId}:{position.X:0},{position.Y:0},{position.Z:0}");

        if (req.ChatType == ChatChannel.Whisper)
        {
            var target = req.ReceiveUserUid != 0
                ? await presence.CharacterAsync((long)req.ReceiveUserUid)
                : await presence.ByNameAsync(req.ReceiveUserName);
            var sender = await presence.CharacterAsync(player.CharacterId);

            if (target is not null && sender is not null)
            {
                await chat.WhisperAsync(sender, target, location, ChatShareType.Stage);
            }

            return;
        }

        await chat.BroadcastAsync(player, req.ChatType, location, shareType: ChatShareType.Stage);
    }
}
