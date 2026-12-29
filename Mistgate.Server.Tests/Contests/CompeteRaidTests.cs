using Mistgate.Domain.Content;
using Mistgate.Game;
using Mistgate.Game.Buffs;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Zone;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
using static Mistgate.Server.Tests.Contests.ContestPlayers;

namespace Mistgate.Server.Tests.Contests;

/// <summary>
/// A Competitive Raid through the leader's party dungeon start: the weekly schedule, the minimum of players, the boss
/// whose last hit decides the winning team, PvP defeats and the MVP, the rewards by result, the result screens, the
/// record and the Competitive Raid play-data counters (12401 played, 12402 won, 12403-12406 per raid).
/// </summary>
public sealed class CompeteRaidTests : IAsyncLifetime
{
    private const int Durcas = 110010, MagicSquare = 110020;
    private const int TeamSize = 10;
    private const int Played = 12401, Won = 12402;

    private TestServer _server = null!;
    private CompeteRaidDef? _raid;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();

        var rules = _server.Get<CompeteRaidRulesRegistry>();
        var today = rules.ContentNow(DateTime.UtcNow);
        _raid = new[] { Durcas, MagicSquare }.Select(rules.Find).FirstOrDefault(raid => raid?.IsOpen(today) == true);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private CompeteRaidRegistry Raids => _server.Get<CompeteRaidRegistry>();

    private async Task<(List<TestClient> TeamA, List<TestClient> TeamB)> PartyAsync(int perTeam)
    {
        var teamA = new List<TestClient>();
        var teamB = new List<TestClient>();
        for (var i = 0; i < perTeam; i++)
        {
            teamA.Add(await LogInAsync(_server, 130));
            teamB.Add(await LogInAsync(_server, 130));
        }

        await FormAsync(_server, PartyCapacity.CompeteDungeonStageType, teamA, teamB);

        return (teamA, teamB);
    }

    private async Task<(CompeteRaid Raid, Zone Zone, List<TestClient> TeamA, List<TestClient> TeamB)> StartAsync()
    {
        var (teamA, teamB) = await PartyAsync(TeamSize);
        await ContestPlayers.StartAsync(teamA[0], _raid!.DungeonId);
        Assert.Equal(0, StartError(teamA[0]));

        foreach (var client in teamA.Concat(teamB))
        {
            await ArriveAsync(client);
        }

        var raid = Raids.Of(teamA[0].CharacterId)!;
        return (raid, _server.Get<InstanceRegistry>().Find(raid.Uid)!.Zone, teamA, teamB);
    }

    [GameDataFact]
    public void The_two_raids_take_turns_week_by_week()
    {
        var rules = _server.Get<CompeteRaidRulesRegistry>();
        if (rules.Find(Durcas) is not { } durcas || rules.Find(MagicSquare) is not { } magicSquare) return;

        var day = new DateTime(2026, 1, 1);
        for (var offset = 0; offset < 28; offset++)
        {
            var date = day.AddDays(offset);
            Assert.True(durcas.IsOpen(date) ^ magicSquare.IsOpen(date), $"{date:yyyy-MM-dd}");
        }

        Assert.True(durcas.IsOpen(new DateTime(2025, 9, 8)));
        Assert.False(durcas.IsOpen(new DateTime(2025, 9, 15)));
        Assert.Equal((20, 610100501), (durcas.MinPersons, durcas.BossId));
        Assert.NotNull(_raid);
    }

    [GameDataFact]
    public async Task A_raid_needs_its_minimum_of_players_and_an_open_schedule()
    {
        if (_raid is null) return;

        var (teamA, _) = await PartyAsync(2);
        await ContestPlayers.StartAsync(teamA[0], _raid.DungeonId);
        Assert.Equal((int)PacketError.PartyEnterFailNotEnoughMemberCount, StartError(teamA[0]));

        var closed = _raid.DungeonId == Durcas ? MagicSquare : Durcas;
        await ContestPlayers.StartAsync(teamA[0], closed);
        Assert.Equal((int)PacketError.PartyNotOpenDungeonTime, StartError(teamA[0]));
        Assert.Null(Raids.Of(teamA[0].CharacterId));
    }

    [GameDataFact]
    public async Task The_last_hit_on_the_boss_wins_the_raid_for_its_team()
    {
        if (_raid is null) return;

        var (raid, zone, teamA, teamB) = await StartAsync();
        Assert.Equal(PvpHitKind.Denied, Raids.Decide(zone, teamA[0].CharacterId, teamB[0].CharacterId));

        await Raids.StepAsync(raid.PhaseEndsAt);
        var boss = Assert.Single(zone.Monsters.Values, monster => monster.MonsterId == _raid.BossId);
        Assert.Equal(PvpHitKind.Free, Raids.Decide(zone, teamA[0].CharacterId, teamB[0].CharacterId));
        Assert.Equal(PvpHitKind.Denied, Raids.Decide(zone, teamA[0].CharacterId, teamA[1].CharacterId));

        await DefeatAsync(zone, teamA[1], teamB[2]);
        await DefeatAsync(zone, teamA[2], teamB[2]);
        await DefeatAsync(zone, teamB[3], teamA[4]);

        MonsterDamage.Apply(boss, teamA[5].CharacterId, boss.MaxHp / 2, false);
        MonsterDamage.Apply(boss, teamB[1].CharacterId, boss.MaxHp, false);
        await teamB[1].RunAsync<InstanceClearService>((clears, _) => clears.OnMonsterKilledAsync(zone, boss));

        Assert.Equal((CompeteRaidPhase.Rewarding, 2), (raid.Phase, raid.Winner));
        Assert.Equal(teamB[2].CharacterId, raid.MvpId);
        Assert.True(Assert.Single(teamB[0].Received<GAME_CLIENT_NTF_COMPETE_DUNGEON_CLEAR>(
            PacketType.GameClientNtfCompeteDungeonClear)).IsWin);
        Assert.False(Assert.Single(teamA[0].Received<GAME_CLIENT_NTF_COMPETE_DUNGEON_CLEAR>(
            PacketType.GameClientNtfCompeteDungeonClear)).IsWin);
        Assert.NotEmpty(raid.Find(teamB[0].CharacterId)!.Drops);

        await AssertResultAsync(teamB[2], isWin: true, kills: 2, mvp: raid.Find(teamB[2].CharacterId)!.Name);
        await AssertRecordAsync(teamB[0], wins: 1);
        await AssertRecordAsync(teamA[0], wins: 0);

        await Raids.StepAsync(raid.PhaseEndsAt);
        Assert.Equal(CompeteRaidPhase.Closing, raid.Phase);
        var feverEnd = Assert.Single(teamA[3].Received<GAME_CLIENT_NTF_COMPETE_FEVER_FINISH>(
            PacketType.GameClientNtfCompeteFeverFinish));
        Assert.Equal(2 * TeamSize, feverEnd.CommonInfo.UserRewardInfoList.Count);
        Assert.Equal(raid.PhaseEndsAt, _server.Get<InstanceRegistry>().Find(raid.Uid)!.ExitAt);
    }

    [GameDataFact]
    public async Task A_boss_still_standing_when_the_time_runs_out_means_defeat_for_both_teams()
    {
        if (_raid is null) return;

        var (raid, zone, teamA, teamB) = await StartAsync();
        await Raids.StepAsync(raid.PhaseEndsAt);

        await teamA[0].SendAsync<ReqCompeteResultInfoHandler>(new CLIENT_GAME_REQ_COMPETE_RESULT_INFO());
        var early = Assert.Single(teamA[0].Received<GAME_CLIENT_ACK_COMPETE_RESULT_INFO>(PacketType.GameClientAckCompeteResultInfo));
        Assert.Equal((uint)PacketError.CommonTryAgainInAFewMinutes, early.Result);

        await Raids.StepAsync(raid.PhaseEndsAt);

        Assert.Equal((CompeteRaidPhase.Closing, 0), (raid.Phase, raid.Winner));
        Assert.DoesNotContain(zone.Monsters.Values, monster => monster.MonsterId == _raid.BossId);
        var failed = Assert.Single(teamB[0].Received<GAME_CLIENT_NTF_COMPETE_DUNGEON_FAIL>(
            PacketType.GameClientNtfCompeteDungeonFail));
        Assert.False(failed.CommonInfo.IsWin);
        Assert.Equal((uint)_raid.RewardExp, failed.CommonInfo.RewardExp);

        Assert.Equal(1, await CounterAsync(_server, teamA[0].CharacterId, Played));
        Assert.Equal(0, await CounterAsync(_server, teamA[0].CharacterId, Won));
    }

    [GameDataFact]
    public async Task A_raider_who_leaves_early_gets_nothing()
    {
        if (_raid is null) return;

        var (raid, zone, teamA, teamB) = await StartAsync();
        await Raids.StepAsync(raid.PhaseEndsAt);

        await teamA[3].SendAsync<CompeteDungeonOutWaitHandler>(new CLIENT_GAME_COMPETE_DUNGEON_OUT_WAIT());
        Assert.Equal(0, Assert.Single(teamA[3].Received<GAME_CLIENT_COMPETE_DUNGEON_OUT_WAIT>(
            PacketType.GameClientCompeteDungeonOutWait)).Result);

        await Raids.StepAsync(raid.PhaseEndsAt);

        Assert.True(raid.Find(teamA[3].CharacterId)!.Left);
        Assert.Null(Raids.Of(teamA[3].CharacterId));
        Assert.Equal(0, await CounterAsync(_server, teamA[3].CharacterId, Played));
        Assert.Equal(1, await CounterAsync(_server, teamB[0].CharacterId, Played));
    }

    [GameDataFact]
    public async Task A_boss_killed_by_reflected_damage_falls_to_the_reflecting_team()
    {
        if (_raid is null) return;

        var (raid, zone, _, teamB) = await StartAsync();
        await Raids.StepAsync(raid.PhaseEndsAt);
        var boss = Assert.Single(zone.Monsters.Values, monster => monster.MonsterId == _raid.BossId);

        var reflector = _server.Get<WorldService>().Find(teamB[0].CharacterId)!;
        var ricochet = Def(990_001, time: 3600, effects: State(BuffEffectId.Reflect, 10_000));
        Put(_server.Get<BuffStateRegistry>().Holder(BuffRegistry.Player(reflector.CharacterId)), ricochet, now: DateTime.UtcNow);

        // the monster loop resolves the boss's strikes on the reflecting raider until one lands and its ricochet kills
        for (var attempt = 0; attempt < 100 && raid.Phase == CompeteRaidPhase.Fighting; attempt++)
        {
            reflector.MaxHp = 50_000_000;
            reflector.SetHp(reflector.MaxHp);
            reflector.Position = boss.Position;

            lock (boss)
            {
                boss.Hp = Math.Min(boss.Hp, 1);
                boss.StrikeTarget = reflector.CharacterId;
                boss.StrikeAt = DateTime.UtcNow;
            }

            // the monster loop ticks on the test clock: let it run one tick
            _server.Clock.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(50);
        }

        Assert.Equal((CompeteRaidPhase.Rewarding, 2), (raid.Phase, raid.Winner));
        Assert.Equal(reflector.CharacterId, boss.KilledBy);
    }

    private Task DefeatAsync(Zone zone, TestClient victim, TestClient killer)
    {
        var fallen = _server.Get<WorldService>().Find(victim.CharacterId)!;
        fallen.SetHp(0);

        return _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, fallen, EntityTypes.User, (ulong)killer.CharacterId);
    }

    private static async Task AssertResultAsync(TestClient client, bool isWin, uint kills, string mvp)
    {
        client.ClearSent();
        await client.SendAsync<ReqCompeteResultInfoHandler>(new CLIENT_GAME_REQ_COMPETE_RESULT_INFO());

        var ack = Assert.Single(client.Received<GAME_CLIENT_ACK_COMPETE_RESULT_INFO>(PacketType.GameClientAckCompeteResultInfo));
        Assert.Equal(0u, ack.Result);
        Assert.Equal((isWin, kills, mvp), (ack.CommonInfo.IsWin, ack.CommonInfo.KillCount, ack.CommonInfo.MvpNickname));
    }

    private async Task AssertRecordAsync(TestClient client, long wins)
    {
        await client.RunAsync<ContentProgressService>(async (progress, _) =>
        {
            var record = await progress.FindAsync(client.CharacterId, ContentKinds.CompeteRaid, _raid!.DungeonId);
            Assert.Equal((wins, 1L), (record!.Value, record.Value2));
        });

        Assert.Equal(1, await CounterAsync(_server, client.CharacterId, Played));
        Assert.Equal(wins, await CounterAsync(_server, client.CharacterId, Won));
    }
}
