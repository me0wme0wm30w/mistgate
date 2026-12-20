namespace Mistgate.Game.Bosses;

/// <summary>
/// One rank of a boss contribution ranking: a party (its members' damage summed) or a character on its own. Members are
/// ordered by damage, highest first; the first one stands for the rank in the lists.
/// </summary>
public sealed record BossContributionUnit(int Rank, long PartyUid, IReadOnlyList<BossContributor> Members)
{
    public bool IsParty => PartyUid != 0;

    public long Damage => Members.Sum(member => member.Damage);

    public BossContributor Leader => Members[0];

    public bool Contains(long characterId) => Members.Any(member => member.CharacterId == characterId);
}
