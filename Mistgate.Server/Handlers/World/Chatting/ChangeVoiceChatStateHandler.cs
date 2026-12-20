using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Chatting;

/// <summary>
/// CLIENT_WORLD_CHANGE_VOICE_CHAT_STATE -> stores the member's voice state and tells the community (party) via
/// WORLD_CLIENT_CHANGE_MEMBER_VOICE_CHAT_STATE.
/// </summary>
[Packet(PacketType.ClientWorldChangeVoiceChatState)]
public sealed class ChangeVoiceChatStateHandler(PartyRegistry parties)
    : PacketHandler<CLIENT_WORLD_CHANGE_VOICE_CHAT_STATE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_CHANGE_VOICE_CHAT_STATE req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var stateChange = new WORLD_CLIENT_CHANGE_MEMBER_VOICE_CHAT_STATE
        {
            VoiceChatRoomType = req.VoiceChatRoomType,
            CommunityUid = req.CommunityUid,
            VoiceChatState = req.VoiceChatState,
            ChangeUserUid = (ulong)me,
        };

        if (parties.Of(me) is { } party && party.Member(me) is { } member)
        {
            member.VoiceChatState = req.VoiceChatState;
            stateChange.CommunityUid = (ulong)party.Uid;
            await parties.BroadcastAsync(party, PacketType.WorldClientChangeMemberVoiceChatState, _ => stateChange);
            return;
        }

        await ctx.SendAsync(PacketType.WorldClientChangeMemberVoiceChatState, stateChange);
    }
}
