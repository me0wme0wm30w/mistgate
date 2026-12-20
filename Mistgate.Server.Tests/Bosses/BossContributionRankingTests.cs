using Mistgate.Game.Bosses;
using Xunit;

namespace Mistgate.Server.Tests.Bosses;

/// <summary>Boss contribution ranks: a party sums into one rank, others rank alone, by damage then character id.</summary>
public sealed class BossContributionRankingTests
{
    private const long PartyUid = 900;

    private static BossContributor Dealer(long characterId, long damage) => new(characterId, $"C{characterId}", 1, 50, damage);

    private static long NoParty(long characterId) => 0;

    [Fact]
    public void Characters_outside_a_party_rank_alone_by_damage()
    {
        var units = BossContributionRanking.Rank([Dealer(1, 100), Dealer(2, 300), Dealer(3, 200)], NoParty);

        Assert.Equal([2L, 3L, 1L], units.Select(unit => unit.Leader.CharacterId));
        Assert.Equal([1, 2, 3], units.Select(unit => unit.Rank));
        Assert.All(units, unit => Assert.False(unit.IsParty));
    }

    [Fact]
    public void Party_members_sum_into_one_rank_led_by_their_top_dealer()
    {
        long PartyOf(long characterId) => characterId is 1 or 2 ? PartyUid : 0;

        var units = BossContributionRanking.Rank([Dealer(1, 100), Dealer(2, 150), Dealer(3, 200)], PartyOf);

        var party = units[0];
        Assert.True(party.IsParty);
        Assert.Equal(250, party.Damage);
        Assert.Equal(2, party.Leader.CharacterId);
        Assert.Equal([2L, 1L], party.Members.Select(member => member.CharacterId));

        Assert.Equal(3, units[1].Leader.CharacterId);
        Assert.Equal(2, units[1].Rank);
    }

    [Fact]
    public void Equal_damage_keeps_the_lower_character_id_first()
    {
        var units = BossContributionRanking.Rank([Dealer(7, 100), Dealer(4, 100)], NoParty);

        Assert.Equal([4L, 7L], units.Select(unit => unit.Leader.CharacterId));
    }

    [Fact]
    public void Characters_without_damage_are_not_ranked()
    {
        var units = BossContributionRanking.Rank([Dealer(1, 0), Dealer(2, 10)], NoParty);

        var unit = Assert.Single(units);
        Assert.Equal(2, unit.Leader.CharacterId);
    }

    [Fact]
    public void The_standing_finds_a_character_through_its_party_rank()
    {
        long PartyOf(long characterId) => characterId is 1 or 2 ? PartyUid : 0;
        var standing = new BossStanding(1, BossContributionRanking.Rank([Dealer(1, 10), Dealer(2, 20), Dealer(3, 5)], PartyOf));

        Assert.Equal(35, standing.TotalDamage);
        Assert.Equal(1, standing.UnitOf(1)?.Rank);
        Assert.Equal(2, standing.UnitOf(3)?.Rank);
        Assert.Null(standing.UnitOf(4));
    }
}
