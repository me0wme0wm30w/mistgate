using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_CHANGE_PARTY_ATTRIBUTE -> leader edits the party settings; WORLD_CLIENT_CHANGE_PARTY_ATTRIBUTE to every
/// member. A party whose contest (Arena match, Competitive Raid) runs keeps its settings ("Cannot be used right now"),
/// and a party may not take a stage type that holds fewer members than it has (<see cref="PartyCapacity"/>: "You
/// cannot use the Raid Party content here").
/// </summary>
[Packet(PacketType.ClientWorldChangePartyAttribute)]
public sealed class ChangePartyAttributeHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_CHANGE_PARTY_ATTRIBUTE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_CHANGE_PARTY_ATTRIBUTE req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true, expectedUid: (long)req.PartyUid) is not { } myParty) return;

        if (req.ChangePartyAttribute is null)
        {
            await party.ErrorAsync(me, PacketError.PartyPartyInfoNotMatch);
            return;
        }

        if (RefusalOf(myParty, req.ChangePartyAttribute) is { } refused)
        {
            await party.ErrorAsync(me, refused);
            return;
        }

        lock (myParty.Sync)
        {
            myParty.Attribute = req.ChangePartyAttribute.Clone();
            myParty.FreeEnter = myParty.Attribute.JoinableType != 0;
            myParty.UpdatedAt = DateTime.UtcNow;
        }

        await party.Registry.BroadcastAsync(
            myParty,
            PacketType.WorldClientChangePartyAttribute,
            member => new WORLD_CLIENT_CHANGE_PARTY_ATTRIBUTE
            {
                ReceiveUserUid = (ulong)member.CharacterId,
                PartyUid = (ulong)myParty.Uid,
                ChangePartyAttribute = myParty.Attribute.Clone(),
                IsDungeonParty = req.IsDungeonParty,
            });
    }

    private static PacketError? RefusalOf(PartyGroup myParty, _party_attribute attribute)
    {
        if (myParty.ContestUid != 0)
        {
            return PacketError.CommonTryAgainInAFewMinutes;
        }

        var tooMany = myParty.Snapshot().Length > PartyCapacity.Of(attribute.PartyStageType);

        return tooMany ? PacketError.PartyWrongStageType : null;
    }
}
