using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_FRIENDSHIP_LIST (60589) -> GAME_CLIENT_GUILD_FRIENDSHIP_LIST. Candidates for guild-inventory
/// payments: the members of the caller's guild with their grade, location and receive limit.
/// </summary>
[Packet(PacketType.ClientGameGuildFriendshipList)]
public sealed class GuildFriendshipListHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_GAME_GUILD_FRIENDSHIP_LIST>
{
    private const int FriendshipTypeGuild = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_FRIENDSHIP_LIST req)
    {
        var reply = new GAME_CLIENT_GUILD_FRIENDSHIP_LIST();
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var self))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
            await ctx.SendAsync(PacketType.GameClientGuildFriendshipList, reply);
            return;
        }

        var members = await guilds.MembersAsync(guild.Id);
        var characters = await guilds.CharactersAsync(members.Select(member => member.CharacterId));

        foreach (var member in members)
        {
            var isSelf = member.CharacterId == self.CharacterId;
            if (isSelf || !characters.TryGetValue(member.CharacterId, out var character))
            {
                continue;
            }

            reply.FriendshipList.Add(new _guild_friendship_info
            {
                FriendshipType = FriendshipTypeGuild,
                UserUid = (ulong)character.Id,
                Nickname = character.Name,
                Level = (uint)character.Level,
                ClassId = (uint)character.ClassId,
                CombatPoint = (uint)Math.Max(0, character.CombatPoint),
                GuildNameInfo = GuildService.NameUi(guild),
                GuildMemberGrade = member.Grade,
                GuildPartnerUid = (int)member.PartnerMemberId,
                Locate = guildViews.Locate(character),
                LogoutTime = guildViews.LogoutTime(character),
                GuildCustomTitle = member.CustomTitle,
                CanReceiveMoneyLimit = new _cost_info
                {
                    CostSubType = req.ReceiveMoneyLimitType,
                    CurrentValue = int.MaxValue,
                },
            });
        }

        await ctx.SendAsync(PacketType.GameClientGuildFriendshipList, reply);
    }
}
