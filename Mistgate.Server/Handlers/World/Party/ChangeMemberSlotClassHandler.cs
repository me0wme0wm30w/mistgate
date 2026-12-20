using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_CHANGE_MEMBER_SLOT_CLASS -> leader sets the class wanted for a slot;
/// WORLD_CLIENT_NOTIFY_CHANGE_MEMBER_SLOT_CLASS to every member.
/// </summary>
[Packet(PacketType.ClientWorldChangeMemberSlotClass)]
public sealed class ChangeMemberSlotClassHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_CHANGE_MEMBER_SLOT_CLASS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_CHANGE_MEMBER_SLOT_CLASS req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true, expectedUid: (long)req.PartyUid) is not { } myParty) return;

        if (req.SlotNumber >= myParty.MaxMembers)
        {
            await party.ErrorAsync(me, PacketError.PartyWrongChagneSlotNum);
            return;
        }

        lock (myParty.Sync)
        {
            var slotMembers = myParty.Members.Where(member => member.SlotIndex == (int)req.SlotNumber);
            foreach (var member in slotMembers)
            {
                member.SlotClass = req.ChangeSlotClass;
            }

            myParty.UpdatedAt = DateTime.UtcNow;
        }

        await party.Registry.BroadcastAsync(
            myParty,
            PacketType.WorldClientNotifyChangeMemberSlotClass,
            member => new WORLD_CLIENT_NOTIFY_CHANGE_MEMBER_SLOT_CLASS
            {
                ReceiveUserUid = (ulong)member.CharacterId,
                PartyUid = (ulong)myParty.Uid,
                SlotNumber = req.SlotNumber,
                ChangeSlotClass = req.ChangeSlotClass,
            });
    }
}
