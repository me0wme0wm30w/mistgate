using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Runtime;

/// <summary>
/// Bosses across a restart: a scheduled boss killed in its appearance stays gone, a living one comes back with its
/// health and contributions, fight results stay viewable and a summoned coop boss stands again.
/// </summary>
public sealed class BossRestartTests : IAsyncLifetime
{
    private const int BossTimeline = 30110;
    private const int BossId = 1000101;
    private const int BossStage = 10013;

    private TestServer _server = null!;

    private TestServer? _restarted;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync()
    {
        if (_restarted is not null)
        {
            await _restarted.DisposeAsync();
        }

        await _server.DisposeAsync();
    }

    private static DateTime CurrentStart(BossSchedule schedule) => schedule.LatestStart(DateTime.UtcNow)!.Value;

    private static BossSchedule ScheduleOf(TestServer server) =>
        server.Get<BossScheduleRegistry>().Placed.Single(schedule => schedule.TimelineId == BossTimeline);

    private static List<MonsterEntity> LivingBosses(TestServer server) =>
        server.Get<WorldService>().ZoneFor(BossStage).Monsters.Values
            .Where(monster => monster.MonsterId == BossId && !monster.Dead)
            .ToList();

    [GameDataFact]
    public async Task A_boss_killed_in_its_appearance_does_not_come_back_after_a_restart()
    {
        var start = CurrentStart(ScheduleOf(_server));
        await _server.Get<WorldBossSpawnRegistry>().AppearDueAsync(ScheduleOf(_server), start.AddSeconds(10));
        Assert.Single(LivingBosses(_server)).Hp = 0;
        await _server.Get<WorldBossSpawnRegistry>().EndDueAsync(start.AddSeconds(20));

        _restarted = await _server.SaveAndRestartAsync();
        await _restarted.Get<WorldBossSpawnRegistry>().AppearDueAsync(ScheduleOf(_restarted), start.AddSeconds(30));

        Assert.Empty(LivingBosses(_restarted));
    }

    [GameDataFact]
    public async Task A_living_boss_comes_back_with_its_health_and_contributions()
    {
        var start = CurrentStart(ScheduleOf(_server));
        await _server.Get<WorldBossSpawnRegistry>().AppearDueAsync(ScheduleOf(_server), start.AddSeconds(10));
        var boss = Assert.Single(LivingBosses(_server));
        boss.Hp = boss.MaxHp / 2;
        boss.DamageBy[42] = 1234;

        _restarted = await _server.SaveAndRestartAsync();

        var restored = Assert.Single(LivingBosses(_restarted));
        Assert.Equal(boss.MaxHp / 2, restored.Hp);
        Assert.Equal(1234, restored.DamageBy[42]);
        Assert.NotNull(_restarted.Get<WorldBossSpawnRegistry>().Alive(BossTimeline, restored.ZoneUid));

        await _restarted.Get<WorldBossSpawnRegistry>().AppearDueAsync(ScheduleOf(_restarted), start.AddMinutes(1));
        Assert.Single(LivingBosses(_restarted));
    }

    [GameDataFact]
    public async Task Fight_results_stay_viewable_until_they_expire()
    {
        var contributor = new BossContributor(7, "Hero", 1, 50, 900);
        var standing = new BossStanding(BossId, [new BossContributionUnit(1, 0, [contributor])]);
        var reward = new BossReward(
            [new _cost_info { CostSubType = 1, CurrentValue = 500 }],
            [],
            [new _simple_item_info { Itemindex = 1001, Itemcount = 2 }]);
        var results = _server.Get<BossContributionRegistry>();
        var rewards = new Dictionary<long, BossReward> { [7] = reward };
        results.Record(new BossFightResult(11, standing, "Hero", rewards, DateTime.UtcNow.AddHours(1)));
        results.Record(new BossFightResult(12, standing, "Hero", new Dictionary<long, BossReward>(), DateTime.UtcNow.AddSeconds(1)));

        _restarted = await _server.SaveAndRestartAsync();

        var restored = _restarted.Get<BossContributionRegistry>().Find(11, DateTime.UtcNow);
        Assert.NotNull(restored);
        Assert.Equal(900, restored.Standing.TotalDamage);
        Assert.Equal(1001, restored.RewardOf(7)!.SimpleItems.Single().Itemindex);
        Assert.Equal(500, restored.RewardOf(7)!.Costs.Single().CurrentValue);
        Assert.Null(_restarted.Get<BossContributionRegistry>().Find(12, DateTime.UtcNow.AddSeconds(2)));
    }

    [GameDataFact]
    public async Task A_summoned_coop_boss_stands_again_with_its_departure_time()
    {
        var def = _server.Get<GuildCoopMissionRegistry>().Bosses.OrderBy(boss => boss.GroupId).First();
        var zone = _server.Get<WorldService>().ZoneFor(def.StageId);
        var monster = (await _server.Get<MonsterAiRegistry>().SpawnAsync(zone, def.SpawnPoint(zone.StageId)))!;
        monster.Hp = monster.MaxHp - 100;
        var leavesAt = DateTime.UtcNow.AddMinutes(20);
        _server.Get<GuildCoopBossRegistry>().Add(new CoopBossFight
        {
            GuildId = 77,
            Boss = def,
            Zone = zone,
            Monster = monster,
            LeavesAt = leavesAt,
        });

        _restarted = await _server.SaveAndRestartAsync();

        var fight = _restarted.Get<GuildCoopBossRegistry>().OfGuild(77);
        Assert.NotNull(fight);
        Assert.Equal(def.BossId, fight.Monster.MonsterId);
        Assert.Equal(monster.MaxHp - 100, fight.Monster.Hp);
        Assert.Equal(leavesAt, fight.LeavesAt);
        Assert.Contains(fight.Monster.Uid, _restarted.Get<WorldService>().ZoneFor(def.StageId).Monsters.Keys);
    }
}
