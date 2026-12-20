using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_ALLIANCE_GUILD_CHATTING -> alliance channel line. No guild alliances are tracked, so only the sender
/// receives it.
/// </summary>
[Packet(PacketType.ClientGameAllianceGuildChatting)]
public sealed class AllianceGuildChattingHandler(PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_GAME_ALLIANCE_GUILD_CHATTING>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ALLIANCE_GUILD_CHATTING req)
    {
        if (presence.Me(ctx) is not { } player || string.IsNullOrWhiteSpace(req.Msg))
        {
            return;
        }

        var channel = req.ChattingType != 0 ? req.ChattingType : ChatChannel.Alliance;

        await chat.BroadcastAsync(player, channel, req.Msg, req.ShareType, req.TargetGuildUid);
    }
}
