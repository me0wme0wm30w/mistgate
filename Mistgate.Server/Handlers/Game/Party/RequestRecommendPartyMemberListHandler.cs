using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_REQUEST_RECOMMEND_PARTY_MEMBER_LIST -> GAME_CLIENT_RECOMMEND_PARTY_MEMBER_LIST: nearby players without a
/// party.
/// </summary>
[Packet(PacketType.ClientGameRequestRecommendPartyMemberList)]
public sealed class RequestRecommendPartyMemberListHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_request_recommend_party_member_list>
{
    private const int MaxRecommendations = 20;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_request_recommend_party_member_list req)
    {
        if (presence.Me(ctx) is not { } me) return;

        var candidates = presence.Nearby(me)
            .Where(other => party.Registry.Of(other.CharacterId) is null)
            .Take(MaxRecommendations)
            .ToList();

        var characters = await presence.ManyAsync(candidates.Select(candidate => candidate.CharacterId));
        var characterById = characters.ToDictionary(character => character.Id);

        var reply = new _packet_s_recommend_party_member_list { ReceiveUserUid = (ulong)me.CharacterId };
        reply.RecommendUserList.AddRange(candidates.Select(candidate => new _recommend_party_member_info
        {
            MemberUid = (ulong)candidate.CharacterId,
            MemberClass = candidate.ClassId,
            Level = candidate.Level,
            Nickname = candidate.Name,
            Combatpoint = characterById.TryGetValue(candidate.CharacterId, out var character)
                ? character.CombatPoint
                : 0,
            GuildName = candidate.Guild?.GuildName ?? "",
        }));
        await ctx.SendAsync(PacketType.GameClientRecommendPartyMemberList, reply);
    }
}
