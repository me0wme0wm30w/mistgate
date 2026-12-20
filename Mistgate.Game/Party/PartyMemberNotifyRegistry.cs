using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>
/// What the other members of a player's party see change about it outside the party packets: its level, combat point and
/// stage (NOTIFY_PARTYMEMBER_INFO_UPDATE, after a level-up or a zone change) and whether it is alive
/// (NOTIFY_PARTY_MEMBER_ALIVE, on death and revival), and its bars to the members on its stage
/// (SYNC_PARTY_MEMBER_INFO_IN_STAGE, whenever they change). A player in no party sends nothing.
/// </summary>
public sealed class PartyMemberNotifyRegistry(PartyRegistry parties, WorldService world)
{
    /// <summary>The player's level, combat point and stage to the other members.</summary>
    public Task InfoAsync(PlayerEntity player)
    {
        if (parties.Of(player.CharacterId) is not { } party)
        {
            return Task.CompletedTask;
        }

        if (party.Snapshot().FirstOrDefault(member => member.CharacterId == player.CharacterId) is { } self)
        {
            self.Level = player.Level;
            self.CombatPoint = player.CombatPoint;
        }

        return parties.BroadcastAsync(
            party,
            PacketType.GameClientNotifyPartymemberInfoUpdate,
            member => new _packet_s_notify_partymember_info_update
            {
                ReceiveUserUid = (ulong)member.CharacterId,
                Stageid = player.StageId,
                UpdatePartymemberId = player.CharacterId,
                ChannelIndex = 0,
                Level = player.Level,
                CombatPoint = player.CombatPoint,
                Alive = player.Hp > 0,
                RefuseBuffInfo = new _refuse_info(),
            },
            player.CharacterId);
    }

    /// <summary>The player died (<paramref name="alive"/> false) or came back to life, to the other members.</summary>
    public Task AliveAsync(PlayerEntity player, bool alive)
    {
        if (parties.Of(player.CharacterId) is not { } party)
        {
            return Task.CompletedTask;
        }

        return parties.BroadcastAsync(
            party,
            PacketType.GameClientNotifyPartyMemberAlive,
            member => new _packet_s_notify_party_member_alive
            {
                ReceiveUserUid = (ulong)member.CharacterId,
                UserUid = (ulong)player.CharacterId,
                Alive = alive,
                RefuseBuffInfo = new _refuse_info(),
            },
            player.CharacterId);
    }

    /// <summary>
    /// The player's HP / mana / vigor (as just sent in <paramref name="vitals"/>) to the other members standing in its
    /// zone, an open field or an instance: their party frame follows the bars whether or not the member is in sight.
    /// </summary>
    public async Task VitalsAsync(PlayerEntity player, _packet_s_change_info vitals)
    {
        if (parties.Of(player.CharacterId) is not { } party)
        {
            return;
        }

        var sync = new _party_member_sync_info
        {
            MemberUid = (ulong)player.CharacterId,
            Hp = vitals.Hp,
            Mana = vitals.Mana,
            Vigor = vitals.Vigor,
            Pos = player.Position.Clone(),
            MaxHp = vitals.MaxHp,
            MaxMana = vitals.MaxMana,
            Alive = vitals.Hp > 0,
            RefuseBuffInfo = new _refuse_info(),
        };

        var sameZone = party.Snapshot().Where(member =>
            member.CharacterId != player.CharacterId && world.Find(member.CharacterId)?.ZoneUid == player.ZoneUid);

        foreach (var member in sameZone)
        {
            var message = new _packet_s_sync_party_member_info { ReceiveUserUid = (ulong)member.CharacterId };
            message.PartyMemberSyncInfo.Add(sync);

            await parties.SendAsync(member.Session, PacketType.GameClientSyncPartyMemberInfoInStage, message);
        }
    }
}
