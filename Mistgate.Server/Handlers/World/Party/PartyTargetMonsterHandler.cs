using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_PARTY_TARGET_MONSTER -> sets the party's shared target; WORLD_CLIENT_PARTY_TARGET_MONSTER_NOTIFY to
/// every member.
/// </summary>
[Packet(PacketType.ClientWorldPartyTargetMonster)]
public sealed class PartyTargetMonsterHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_PARTY_TARGET_MONSTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_PARTY_TARGET_MONSTER req)
    {
        if (presence.Me(ctx) is not { } me) return;

        if (party.Registry.Of(me.CharacterId) is not { } myParty)
        {
            await party.ErrorAsync(me, PacketError.PartyTargetMonsterFailNotInParty);
            return;
        }

        lock (myParty.Sync)
        {
            myParty.TargetEntityType = req.TargetEntityType;
            myParty.TargetUid = req.TargetMonsterUid;
            myParty.TargetZoneUid = (ulong)me.ZoneUid;
            myParty.TargetStageId = (uint)me.StageId;
        }

        await party.Registry.BroadcastAsync(
            myParty,
            PacketType.WorldClientPartyTargetMonsterNotify,
            _ => new WORLD_CLIENT_PARTY_TARGET_MONSTER_NOTIFY
            {
                TargetEntityType = req.TargetEntityType,
                TargetUid = req.TargetMonsterUid,
                TargetZoneUid = (ulong)me.ZoneUid,
                TargetStageId = (ulong)me.StageId,
            });
    }
}
