using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_PARTY_INVITE_CHATTING -> posts a party invite link on a chat channel (or whispers it);
/// WORLD_CLIENT_PARTY_INVITE_CHATTING result.
/// </summary>
[Packet(PacketType.ClientWorldPartyInviteChatting)]
public sealed class PartyInviteChattingHandler(PartyService party, PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_WORLD_PARTY_INVITE_CHATTING>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_PARTY_INVITE_CHATTING req)
    {
        if (presence.Me(ctx) is not { } me) return;

        var reply = new WORLD_CLIENT_PARTY_INVITE_CHATTING { ChatType = req.ChatType, TargetUid = req.TargetUid };

        var myParty = party.Registry.Of(me.CharacterId) ?? await party.CreateAsync(me, new _party_attribute(), "");
        if (myParty is null)
        {
            reply.Result = (uint)PacketError.PartySystemError;
            await ctx.SendAsync(PacketType.WorldClientPartyInviteChatting, reply);
            return;
        }

        var link = myParty.Uid.ToString();

        if (req.ChatType == ChatChannel.Whisper)
        {
            reply.Result = await WhisperLinkAsync(me, (long)req.TargetUid, link);
        }
        else if (req.ChatType is ChatChannel.Guild or ChatChannel.Alliance)
        {
            reply.Result = (uint)PacketError.PartyInviteChattingFailNotInGuild;
        }
        else
        {
            await chat.BroadcastAsync(me, (int)req.ChatType, link, shareType: ChatShareType.Party);
        }

        await ctx.SendAsync(PacketType.WorldClientPartyInviteChatting, reply);
    }

    private async Task<uint> WhisperLinkAsync(PlayerEntity me, long targetId, string link)
    {
        if (targetId == me.CharacterId) return (uint)PacketError.PartyInviteChattingFailMyself;
        if (presence.Online(targetId) is null) return (uint)PacketError.PartyInviteChattingFailNotOnlineUser;
        if (party.Registry.Of(targetId) is not null) return (uint)PacketError.PartyInviteChattingFailalreadyInParty;

        var sender = await presence.CharacterAsync(me.CharacterId);
        if (sender is null) return 0;

        var target = await presence.CharacterAsync(targetId);
        if (target is null) return 0;

        return (uint)await chat.WhisperAsync(sender, target, link, ChatShareType.Party);
    }
}
