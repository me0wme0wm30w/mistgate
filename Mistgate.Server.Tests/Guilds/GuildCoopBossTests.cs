using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Mail;
using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// Guild coop bosses on the real tables: the summon object on the boss stage, who may summon, the summon spending a
/// completed group's summon, and the end of the fight (rewards by mail and guild history) or the boss leaving.
/// </summary>
public sealed class GuildCoopBossTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private CoopBossDef Boss => _server.Get<GuildCoopMissionRegistry>().Bosses.OrderBy(boss => boss.GroupId).First();

    [GameDataFact]
    public void Each_group_boss_stands_on_its_stage_marker_with_rewards()
    {
        Assert.All(_server.Get<GuildCoopMissionRegistry>().Bosses, boss =>
        {
            Assert.True(boss.BossId > 0 && boss.ObjectId > 0 && boss.StageId > 0);
            Assert.False(boss.X == 0 && boss.Y == 0);
            Assert.NotEmpty(boss.GuildRewards);
        });
    }

    [GameDataTheory]
    [InlineData(1, 10013, 2242f, -2400f, 1020f)] // [Spawn Point] Spiked Mace General
    [InlineData(6, 10063, -1106f, 2833f, 2f)] // [Spawn Point] Hoary Lance General
    public void The_boss_appears_on_its_stage_spawn_point(int groupId, int stageId, float x, float y, float z)
    {
        var boss = _server.Get<GuildCoopMissionRegistry>().Bosses.Single(candidate => candidate.GroupId == groupId);
        var point = boss.SpawnPoint(stageId);

        Assert.Equal((stageId, x, y, z), (point.StageId, point.X, point.Y, point.Z));
    }

    [GameDataFact]
    public void The_summon_object_stands_on_the_boss_stage()
    {
        var spawns = _server.Get<WorldObjectRegistry>().SpawnsFor(Boss.StageId);

        Assert.Contains(spawns, spawn => spawn.ObjectId == Boss.ObjectId && spawn.X == Boss.X && spawn.Y == Boss.Y);
    }

    [GameDataFact]
    public async Task Without_an_unused_summon_the_object_refuses()
    {
        var (player, zone, _) = await SummonerAsync(summons: 0);

        var refusal = await RunAsync(coop => coop.CheckSummonAsync(player, zone, Boss.ObjectId));

        Assert.Equal(PacketError.GuildCoopMissionObjectNotExistBossCount, refusal);
    }

    [GameDataFact]
    public async Task A_member_without_the_summon_authority_is_refused()
    {
        var (player, zone, _) = await SummonerAsync(summons: 1, grade: GuildService.GradeMember);

        var refusal = await RunAsync(coop => coop.CheckSummonAsync(player, zone, Boss.ObjectId));

        Assert.Equal(PacketError.GuildCoopMissionObjectErrorMemberAuthorityNotExist, refusal);
    }

    [GameDataFact]
    public async Task Summoning_spends_the_summon_and_brings_the_boss_once()
    {
        var (player, zone, guildId) = await SummonerAsync(summons: 1);

        Assert.Null(await RunAsync(coop => coop.SummonAsync(player, zone, Boss.ObjectId)));

        Assert.Contains(zone.Monsters.Values, monster => monster.MonsterId == Boss.BossId && !monster.Dead);
        Assert.Equal(0, await SummonsLeftAsync(guildId));
        Assert.Contains(GuildCoopBossService.HistorySummoned, await HistoryAsync(guildId));

        var again = await RunAsync(coop => coop.CheckSummonAsync(player, zone, Boss.ObjectId));
        Assert.Equal(PacketError.GuildCoopMissionObjectAlreadyMonsterSpawned, again);
    }

    [GameDataFact]
    public async Task Killing_the_boss_mails_the_guild_and_mvp_rewards()
    {
        var (player, zone, guildId) = await SummonerAsync(summons: 1);
        await RunAsync(coop => coop.SummonAsync(player, zone, Boss.ObjectId));
        var fight = _server.Get<GuildCoopBossRegistry>().OfGuild(guildId)!;
        lock (fight.Monster)
        {
            fight.Monster.DamageBy[player.CharacterId] = 1000;
        }

        await RunAsync(async coop =>
        {
            await coop.OnMonsterKilledAsync(fight.Monster);
            return (PacketError?)null;
        });

        var mails = await _server.WithDbAsync(db => db.Set<MailMessage>()
            .Where(mail => mail.ReceiverId == player.CharacterId)
            .CountAsync());
        Assert.Equal(Boss.MvpRewards.Count > 0 ? 2 : 1, mails);
        Assert.Contains(GuildCoopBossService.HistoryDefeated, await HistoryAsync(guildId));
        Assert.Null(_server.Get<GuildCoopBossRegistry>().OfGuild(guildId));
    }

    [GameDataFact]
    public async Task A_boss_whose_time_is_up_leaves()
    {
        var (player, zone, guildId) = await SummonerAsync(summons: 1);
        await RunAsync(coop => coop.SummonAsync(player, zone, Boss.ObjectId));
        var fight = _server.Get<GuildCoopBossRegistry>().OfGuild(guildId)!;

        await _server.Get<GuildCoopBossRegistry>().TickAsync(fight.LeavesAt.AddSeconds(1));

        Assert.DoesNotContain(fight.Monster.Uid, zone.Monsters.Keys);
        Assert.Contains(GuildCoopBossService.HistoryLeft, await HistoryAsync(guildId));
    }

    /// <summary>A guild member standing at the boss marker, its guild holding <paramref name="summons"/> of the boss.</summary>
    private async Task<(PlayerEntity Player, Zone Zone, long GuildId)> SummonerAsync(
        int summons,
        int grade = GuildService.GradeMaster)
    {
        var (characterId, guildId) = await GuildFixtures.MemberAsync(_server, grade);
        await _server.WithDbAsync(db =>
        {
            db.Set<GuildCoopGroupClear>().Add(new GuildCoopGroupClear
            {
                GuildId = guildId,
                GroupId = Boss.GroupId,
                SummonCount = summons,
            });

            return db.SaveChangesAsync();
        });

        await _server.Connect(characterId).EnterWorldAsync(Boss.StageId, Boss.X, Boss.Y);
        var world = _server.Get<WorldService>();

        return (world.Find(characterId)!, world.ZoneFor(Boss.StageId), guildId);
    }

    private async Task<PacketError?> RunAsync(Func<GuildCoopBossService, Task<PacketError?>> work)
    {
        await using var scope = _server.Services.CreateAsyncScope();

        return await work(scope.ServiceProvider.GetRequiredService<GuildCoopBossService>());
    }

    private Task<int> SummonsLeftAsync(long guildId)
    {
        return _server.WithDbAsync(db => db.Set<GuildCoopGroupClear>()
            .Where(clear => clear.GuildId == guildId && clear.GroupId == Boss.GroupId)
            .Select(clear => clear.SummonCount)
            .SingleAsync());
    }

    private Task<List<int>> HistoryAsync(long guildId)
    {
        return _server.WithDbAsync(db => db.Set<GuildHistory>()
            .Where(history => history.GuildId == guildId)
            .Select(history => history.HistoryIndex)
            .ToListAsync());
    }
}
