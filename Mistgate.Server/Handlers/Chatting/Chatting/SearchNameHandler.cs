using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>CLIENT_CHATTING_SEARCH_NAME -> CHATTING_CLIENT_SEARCH_NAME: characters whose name matches.</summary>
[Packet(PacketType.ClientChattingSearchName)]
public sealed class SearchNameHandler(PresenceService presence) : PacketHandler<CLIENT_CHATTING_SEARCH_NAME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_SEARCH_NAME req)
    {
        var matches = await presence.SearchAsync(req.SearchName, excludeId: ctx.Session.CharacterId ?? 0);

        var reply = new CHATTING_CLIENT_SEARCH_NAME();
        reply.SearchUserList.AddRange(matches.Select(character => ChatService.SearchInfo(character)));

        await ctx.SendAsync(PacketType.ChattingClientSearchName, reply);
    }
}
