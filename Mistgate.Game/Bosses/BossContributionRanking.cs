namespace Mistgate.Game.Bosses;

/// <summary>
/// Ranks boss contributors: members of one party are summed into a single rank, everyone else ranks alone. Higher damage
/// ranks first; equal damage keeps the lower character id first so the order is stable between requests.
/// </summary>
public static class BossContributionRanking
{
    public static List<BossContributionUnit> Rank(IEnumerable<BossContributor> contributors, Func<long, long> partyOf)
    {
        var groups = contributors
            .Where(contributor => contributor.Damage > 0)
            .GroupBy(contributor => GroupKey(contributor.CharacterId, partyOf(contributor.CharacterId)))
            .Select(group => new
            {
                PartyUid = group.Key.PartyUid,
                Members = group
                    .OrderByDescending(member => member.Damage)
                    .ThenBy(member => member.CharacterId)
                    .ToList(),
            })
            .OrderByDescending(group => group.Members.Sum(member => member.Damage))
            .ThenBy(group => group.Members[0].CharacterId);

        return groups
            .Select((group, index) => new BossContributionUnit(index + 1, group.PartyUid, group.Members))
            .ToList();
    }

    /// <summary>A party groups by its uid; a character outside a party is a group of its own.</summary>
    private static (long PartyUid, long CharacterId) GroupKey(long characterId, long partyUid) =>
        partyUid != 0 ? (partyUid, 0) : (0, characterId);
}
