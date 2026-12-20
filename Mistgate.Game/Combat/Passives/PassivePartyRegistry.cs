using Mistgate.Game.Party;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// The party a passive reaches ("nearby party members", "Party's ..."): the owner's living party members in the owner's
/// zone that the owner can see (its sector and the neighbouring ones), the owner itself apart.
/// </summary>
public sealed class PassivePartyRegistry(PartyRegistry parties, WorldService world)
{
    /// <summary>The owner's living party members near it, without the owner.</summary>
    public List<PlayerEntity> Nearby(PlayerEntity owner)
    {
        if (parties.Of(owner.CharacterId) is not { } party)
        {
            return [];
        }

        var zone = world.FindZone(owner.ZoneUid);

        return party.Snapshot()
            .Where(member => member.CharacterId != owner.CharacterId)
            .Select(member => world.Find(member.CharacterId))
            .OfType<PlayerEntity>()
            .Where(player => player.Hp > 0 && player.ZoneUid == owner.ZoneUid)
            .Where(player => zone is null || zone.Aoi.InView(owner.Position, player.Position))
            .ToList();
    }

    /// <summary>The owner and its nearby party members.</summary>
    public List<PlayerEntity> WithOwner(PlayerEntity owner) => [owner, .. Nearby(owner)];

    /// <summary>Of the owner and its nearby party members, the one with the lowest share of its max HP.</summary>
    public PlayerEntity LowestHp(PlayerEntity owner) =>
        WithOwner(owner).OrderBy(player => player.Hp / (double)Math.Max(1, player.MaxHp)).First();
}
