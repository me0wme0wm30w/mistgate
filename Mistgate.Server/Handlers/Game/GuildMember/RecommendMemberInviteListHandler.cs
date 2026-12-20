using Microsoft.EntityFrameworkCore;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildMember;

/// <summary>
/// CLIENT_GAME_RECOMMEND_MEMBER_INVITE_LIST (60542) -> GAME_CLIENT_RECOMMEND_MEMBER_INVITE_LIST. Guildless characters of
/// the same world that meet the join level, online players first.
/// </summary>
[Packet(PacketType.ClientGameRecommendMemberInviteList)]
public sealed class RecommendMemberInviteListHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_GAME_RECOMMEND_MEMBER_INVITE_LIST>
{
    private const int CandidatePoolSize = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_RECOMMEND_MEMBER_INVITE_LIST req)
    {
        var reply = new GAME_CLIENT_RECOMMEND_MEMBER_INVITE_LIST();

        if (ctx.Session.CharacterId is { } characterId && await guilds.CharacterAsync(characterId) is { } self)
        {
            var candidates = await CandidatesAsync(characterId, self.WorldId);
            var count = guilds.Info("GuildInviteRecommandBasicCount", 10);
            var recommended = candidates
                .OrderByDescending(candidate => guilds.IsOnline(candidate.Id))
                .Take(count);

            foreach (var candidate in recommended)
            {
                reply.RecommendList.Add(new _friend_request_info
                {
                    FriendInfoBase = new _friend_info_base
                    {
                        FriendUid = (ulong)candidate.Id,
                        FriendClass = candidate.ClassId,
                        Level = candidate.Level,
                        Nickname = candidate.Name,
                        Stageid = candidate.Location.StageId,
                        Combatpoint = candidate.CombatPoint,
                        LastLogoutTime = (ulong)guildViews.LogoutTime(candidate),
                    },
                });
            }
        }

        await ctx.SendAsync(PacketType.GameClientRecommendMemberInviteList, reply);
    }

    private Task<List<Domain.Characters.Character>> CandidatesAsync(long characterId, int worldId)
    {
        var minLevel = guilds.Info("GuildJoinLevel", 1);
        var inGuild = guilds.Db.Set<Domain.Guilds.GuildMember>().Select(member => member.CharacterId);

        return guilds.Db.Set<Domain.Characters.Character>()
            .Where(character => character.WorldId == worldId
                && character.DeletedAt == null
                && character.Level >= minLevel
                && character.Id != characterId
                && !inGuild.Contains(character.Id))
            .OrderByDescending(character => character.LastLoginAt)
            .Take(CandidatePoolSize)
            .ToListAsync();
    }
}
