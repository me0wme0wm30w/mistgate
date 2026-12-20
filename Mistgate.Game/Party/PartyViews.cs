using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>Protobuf views of parties and members.</summary>
public static class PartyViews
{
    public static _party_member_info Member(PartyMember member, WorldService world)
    {
        var live = world.Find(member.CharacterId);

        return new _party_member_info
        {
            MemberUid = (ulong)member.CharacterId,
            MemberClass = member.ClassId,
            Level = live?.Level ?? member.Level,
            Nickname = member.Name,
            Stageid = live is null ? 0 : live.StageId,
            Combatpoint = member.CombatPoint,
            ChannelIndex = 0,
            Alive = live is null || live.MaxHp == 0 || live.Hp > 0,
            SlotIndex = member.SlotIndex,
            MemberVoiceChatState = member.VoiceChatState,
            SlotClass = member.SlotClass,
            IsReady = member.IsReady,
            WorldId = (uint)member.WorldId,
            GuildName = live?.Guild?.GuildName ?? "",
            Profile = "",
            RefuseBuffInfo = new _refuse_info(),
        };
    }

    public static _party_info Info(PartyGroup party) => new()
    {
        PartyLeaderUid = (ulong)party.LeaderId,
        PartyUid = (ulong)party.Uid,
        PartyAttribute = party.Attribute.Clone(),
        PartyCreateTime = (uint)new DateTimeOffset(party.CreatedAt).ToUnixTimeSeconds(),
        PartyUpdateTime = (uint)new DateTimeOffset(party.UpdatedAt).ToUnixTimeSeconds(),
        TargetEntityType = party.TargetEntityType,
        TargetUid = party.TargetUid,
        TargetZoneUid = party.TargetZoneUid,
        TargetStageId = party.TargetStageId,
        DungeonAutoStart = party.DungeonAutoStart,
        BattleTeam = party.BattleTeam,
    };

    public static _total_party_info Total(PartyGroup party, WorldService world)
    {
        var total = new _total_party_info { PartyInfo = Info(party) };

        var members = party.Snapshot().OrderBy(m => m.SlotIndex).Select(m => Member(m, world));
        total.PartyMemberInfos.AddRange(members);

        return total;
    }
}
