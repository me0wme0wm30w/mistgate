using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Gamemaster;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Chatting;

/// <summary>
/// CLIENT_GAME_CHATMSG -> GAME_CLIENT_CHATMSG to every recipient of the channel (zone / world / party / squad), sender
/// included.
/// </summary>
[Packet(PacketType.ClientGameChatmsg)]
public sealed class ChatmsgHandler(PresenceService presence, ChatService chat, GamemasterCommandService gamemaster)
    : PacketHandler<_packet_c_chatmsg>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_chatmsg req)
    {
        if (presence.Me(ctx) is not { } player || string.IsNullOrWhiteSpace(req.Msg))
        {
            return;
        }

        if (req.IsCommand)
        {
            // Slash commands are not broadcast; GM commands run (when enabled), and the line / result is echoed to the
            // sender as a system line.
            var echo = await gamemaster.RunAsync(ctx, player, req.Msg) ?? req.Msg;
            await ctx.SendAsync(PacketType.GameClientChatmsg, new GAME_CLIENT_CHATMSG
            {
                ChatHeader = ChatService.Header(player),
                Msg = ChatService.Clip(echo),
                Type = ChatChannel.System,
                TargetUid = (ulong)player.CharacterId,
            });
            return;
        }

        await chat.BroadcastAsync(player, req.Type, req.Msg);
    }
}
