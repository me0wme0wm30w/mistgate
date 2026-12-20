using Mistgate.Game.Chatting;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Chatting.Chatting;

/// <summary>
/// CLIENT_CHATTING_GUILD_CHATTING_LIST {chatting_msg_read_time} -> GUILD_CHATTING_LIST_START + GUILD_CHATTING_LIST (the
/// clan's recent chat, GuildChatBacklogRegistry, oldest first) + _END. Without a clan the list is empty.
/// </summary>
[Packet(PacketType.ClientChattingGuildChattingList)]
public sealed class GuildChattingListHandler(GuildService guilds, GuildChatBacklogRegistry backlog)
    : PacketHandler<CLIENT_CHATTING_GUILD_CHATTING_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_CHATTING_GUILD_CHATTING_LIST req)
    {
        var list = new CHATTING_CLIENT_GUILD_CHATTING_LIST { ChattingMsgReadTime = req.ChattingMsgReadTime };
        if (await guilds.MineAsync(ctx.Session.CharacterId) is (var guild, _))
        {
            list.ChatmsgInfo.AddRange(backlog.Of(guild.Id));
        }

        await ctx.SendAsync(
            PacketType.ChattingClientGuildChattingListStart,
            new CHATTING_CLIENT_GUILD_CHATTING_LIST_START());
        await ctx.SendAsync(PacketType.ChattingClientGuildChattingList, list);
        await ctx.SendAsync(
            PacketType.ChattingClientGuildChattingListEnd,
            new CHATTING_CLIENT_GUILD_CHATTING_LIST_END());
    }
}
