using Mistgate.Game.Bosses;
using Xunit;

namespace Mistgate.Server.Tests.Bosses;

/// <summary>Final boss rankings: one per zone, gone once their window ends, replaced by the zone's next kill.</summary>
public sealed class BossContributionRegistryTests
{
    private static BossFightResult Result(long zoneUid, int bossId, DateTime expiresAt) =>
        new(zoneUid, BossStanding.Empty(bossId), "Killer", new Dictionary<long, BossReward>(), expiresAt);

    [Fact]
    public void A_result_is_viewable_until_it_expires()
    {
        var registry = new BossContributionRegistry();
        var now = DateTime.UtcNow;
        registry.Record(Result(1, 10, now.AddMinutes(5)));

        Assert.NotNull(registry.Find(1, now));
        Assert.Null(registry.Find(1, now.AddMinutes(5)));
        Assert.Null(registry.Find(1, now));
    }

    [Fact]
    public void The_next_kill_in_a_zone_replaces_its_result_and_other_zones_keep_theirs()
    {
        var registry = new BossContributionRegistry();
        var now = DateTime.UtcNow;
        registry.Record(Result(1, 10, now.AddMinutes(5)));
        registry.Record(Result(2, 20, now.AddMinutes(5)));
        registry.Record(Result(1, 11, now.AddMinutes(5)));

        Assert.Equal(11, registry.Find(1, now)?.Standing.BossId);
        Assert.Equal(20, registry.Find(2, now)?.Standing.BossId);
    }

    [Fact]
    public void Pruning_drops_only_ended_results()
    {
        var registry = new BossContributionRegistry();
        var now = DateTime.UtcNow;
        registry.Record(Result(1, 10, now.AddMinutes(1)));
        registry.Record(Result(2, 20, now.AddMinutes(10)));

        registry.Prune(now.AddMinutes(2));

        Assert.Null(registry.Find(1, now));
        Assert.NotNull(registry.Find(2, now));
    }
}
