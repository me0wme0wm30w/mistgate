using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.EventBoss;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Bosses;

/// <summary>
/// The boss clock: a scheduled boss appears at its map marker when its appearance begins, is announced to its world,
/// never doubles, leaves when its time is up and is announced gone when killed; the state replies follow it.
/// </summary>
public sealed class WorldBossSpawnTests : IAsyncLifetime
{
    private const int BossTimeline = 30110;
    private const int BossId = 1000101;
    private const int BossStage = 10013;
    private const int PlayerStage = 101003010;

    private TestServer _server = null!;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());

        await _client.EnterWorldAsync(PlayerStage, 0, 0);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private WorldBossSpawnRegistry Clock => _server.Get<WorldBossSpawnRegistry>();

    private Zone BossZone => _server.Get<WorldService>().ZoneFor(BossStage);

    private BossSchedule Schedule => _server.Get<BossScheduleRegistry>().Placed.Single(s => s.TimelineId == BossTimeline);

    /// <summary>Today's 10:00 UTC appearance of the row (the content clock is UTC by default).</summary>
    private static DateTime Start => DateTime.UtcNow.Date.AddHours(10);

    private List<MonsterEntity> LivingBosses() =>
        BossZone.Monsters.Values.Where(monster => monster.MonsterId == BossId && !monster.Dead).ToList();

    [GameDataFact]
    public async Task The_boss_appears_at_its_map_marker_once_and_its_world_is_told()
    {
        await Clock.AppearDueAsync(Schedule, Start.AddSeconds(30));
        await Clock.AppearDueAsync(Schedule, Start.AddMinutes(5));

        var boss = Assert.Single(LivingBosses());
        Assert.Equal(-100, boss.Home.X, 1);
        Assert.Equal(-315, boss.Home.Y, 1);

        var spawn = Assert.Single(_client.Received<GAME_CLIENT_BOSS_SPAWN>(PacketType.GameClientBossSpawn));
        Assert.Equal((uint)BossId, spawn.BossTid);

        _client.ClearSent();
        await _client.SendAsync<BossSpawnListHandler>(new CLIENT_GAME_BOSS_SPAWN_LIST());
        var list = Assert.Single(_client.Received<GAME_CLIENT_BOSS_SPAWN_LIST>(PacketType.GameClientBossSpawnList));
        Assert.Contains((uint)BossId, list.BossTidList);
    }

    [GameDataFact]
    public async Task A_boss_whose_time_is_up_leaves_and_the_state_counts_down_to_the_next_appearance()
    {
        var timed = Schedule with { LifetimeSeconds = 60 };

        await Clock.AppearDueAsync(timed, Start.AddSeconds(10));
        var boss = Assert.Single(LivingBosses());
        boss.DamageBy[_client.CharacterId] = 500;

        await _client.RunAsync<WorldBossService>((bosses, _) =>
        {
            var window = bosses.State(timed, BossZone.Uid, Start.AddSeconds(20));
            Assert.True(window.Running);
            Assert.Equal(40, window.Remaining);

            return Task.CompletedTask;
        });

        _client.ClearSent();
        await Clock.EndDueAsync(Start.AddSeconds(61));

        Assert.Empty(LivingBosses());
        Assert.False(BossZone.Monsters.ContainsKey(boss.Uid));
        Assert.Single(_client.Received<GAME_CLIENT_BOSS_DESPAWN>(PacketType.GameClientBossDespawn));

        await _client.RunAsync<WorldBossService>((bosses, _) =>
        {
            var window = bosses.State(timed, BossZone.Uid, Start.AddSeconds(61));
            Assert.False(window.Running);
            Assert.Equal((long)TimeSpan.FromDays(1).TotalSeconds - 61, window.Remaining);

            return Task.CompletedTask;
        });
    }

    [GameDataFact]
    public async Task A_killed_boss_is_announced_gone_and_its_body_removed_once_cleared()
    {
        await Clock.AppearDueAsync(Schedule, Start.AddSeconds(10));
        var boss = Assert.Single(LivingBosses());

        boss.Hp = 0;
        _client.ClearSent();
        await Clock.EndDueAsync(Start.AddMinutes(1));

        Assert.Single(_client.Received<GAME_CLIENT_BOSS_DESPAWN>(PacketType.GameClientBossDespawn));
        Assert.True(BossZone.Monsters.ContainsKey(boss.Uid));

        boss.Despawned = true;
        await Clock.EndDueAsync(Start.AddMinutes(2));

        Assert.False(BossZone.Monsters.ContainsKey(boss.Uid));
        Assert.Single(_client.Received<GAME_CLIENT_BOSS_DESPAWN>(PacketType.GameClientBossDespawn));

        // The same appearance does not bring it back.
        await Clock.AppearDueAsync(Schedule, Start.AddMinutes(3));
        Assert.Empty(LivingBosses());
    }

    [GameDataFact]
    public void Regular_spawns_leave_scheduled_bosses_out()
    {
        var schedules = _server.Get<BossScheduleRegistry>();
        var zone = new Zone(88_013, BossStage);

        _server.Get<MonsterSpawnRegistry>().SpawnZone(zone);

        Assert.True(schedules.IsScheduled(BossStage, BossId));
        Assert.DoesNotContain(zone.Monsters.Values, monster => monster.MonsterId == BossId);
    }

    [GameDataFact]
    public void Rows_that_do_not_name_a_boss_grade_monster_are_not_placed()
    {
        var schedules = _server.Get<BossScheduleRegistry>();

        Assert.Contains(schedules.All, schedule => schedule.BossId == 202116300);
        Assert.DoesNotContain(schedules.Placed, schedule => schedule.BossId == 202116300);
    }
}
