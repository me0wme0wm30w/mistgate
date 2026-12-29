using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Progress;
using Mistgate.Game.Achievements;
using Mistgate.Game.Stats;
using Mistgate.Game.Time;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Achievements;

/// <summary>
/// The play-data counters by family: an event counts every counter defined on it (a 0 condition value counts any key,
/// another value only its own key), reach counters keep the highest value, a highest-total counter with a threshold
/// holds 1 once reached, changed counters reach the player in one sync, and achievements read the counters at once.
/// </summary>
public sealed class PlayDataCounterTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 30));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task RecordAsync(PlayDataEvent[] events, long amount = 1)
    {
        return _client.RunAsync<PlayDataService>((playData, ctx) =>
            playData.RecordAsync(ctx, _client.CharacterId, events, amount));
    }

    private Task<long> CountAsync(int playDataId)
    {
        return _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == _client.CharacterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    [GameDataFact]
    public async Task A_monster_kill_counts_overall_by_grade_and_by_that_monster_only()
    {
        const int fieldBoss = 1000202;

        await RecordAsync(PlayDataEvents.MonsterKilled(fieldBoss, grade: 4, stageId: 0));

        Assert.Equal(1, await CountAsync(4301));
        Assert.Equal(1, await CountAsync(4305));
        Assert.Equal(1, await CountAsync(43101));
        Assert.Equal(0, await CountAsync(4302));
        Assert.Equal(0, await CountAsync(43102));
    }

    [GameDataFact]
    public async Task Named_monsters_of_a_stage_count_on_that_stage_only()
    {
        const int phantasiaValleyFirstFloor = 201004040;
        const int namedGrade = 3;

        await RecordAsync(PlayDataEvents.MonsterKilled(1, namedGrade, phantasiaValleyFirstFloor));

        Assert.Equal(1, await CountAsync(43134));
        Assert.Equal(0, await CountAsync(43135));
        Assert.Equal(1, await CountAsync(4304));
    }

    [GameDataFact]
    public async Task Changed_counters_are_pushed_to_the_player_in_one_sync()
    {
        await RecordAsync(PlayDataEvents.MonsterKilled(1, grade: 1, stageId: 0));

        var sync = Assert.Single(_client.Received<GAME_CLIENT_SYNC_PLAY_DATA>(PacketType.GameClientSyncPlayData));
        var counted = sync.PlayDataList.ToDictionary(entry => entry.PlayDataId, entry => entry.Count);
        Assert.Equal(1, counted[4301]);
        Assert.Equal(1, counted[4302]);
    }

    [GameDataFact]
    public async Task Concurrent_counts_of_one_counter_are_all_kept()
    {
        const int counts = 20;
        var recorder = _server.Get<PlayDataRecorderRegistry>();

        await Task.WhenAll(Enumerable.Range(0, counts)
            .Select(_ => Task.Run(() => recorder.RecordAsync(_client.CharacterId, PlayDataEvents.SkillEnhanced()))));
        await Task.WhenAll(Enumerable.Range(1, counts)
            .Select(level => Task.Run(() => recorder.RecordAsync(_client.CharacterId, PlayDataEvents.LevelReached(), level))));

        Assert.Equal(counts, await CountAsync(2501));
        Assert.Equal(counts, await CountAsync(201));
    }

    [GameDataFact]
    public async Task Concurrent_first_counts_sharing_a_counter_keep_every_counter()
    {
        int[] namedMonsters =
        [
            1000202, 1000203, 1000204, 1000205, 110033005, 110033201, 110032201, 110034005,
            202005201, 202005191, 201541104, 201541105, 202006201, 202006191, 201551104, 201551105,
        ];
        var recorder = _server.Get<PlayDataRecorderRegistry>();

        await Task.WhenAll(namedMonsters.Select(monster => Task.Run(() =>
            recorder.RecordAsync(_client.CharacterId, PlayDataEvents.MonsterKilled(monster, grade: 4, stageId: 0)))));

        Assert.Equal(namedMonsters.Length, await CountAsync(4301));
        Assert.Equal(namedMonsters.Length, await _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .CountAsync(playData => playData.CharacterId == _client.CharacterId
                && playData.PlayDataId > 43100 && playData.PlayDataId < 43119
                && playData.Count == 1)));
    }

    [GameDataFact]
    public async Task Counts_of_several_characters_recorded_together_all_apply()
    {
        var other = await _server.CreateCharacterAsync(level: 30);

        await _client.RunAsync<PlayDataService>((playData, _) => playData.RecordManyAsync(
        [
            playData.Batch(_client.CharacterId, PlayDataEvents.SiegeFought(won: true)),
            playData.Batch(_client.CharacterId, PlayDataEvents.SiegeScoreReached(), 40),
            playData.Batch(_client.CharacterId, PlayDataEvents.SiegeFought(won: false)),
            playData.Batch(other, PlayDataEvents.WorldBossDefeated()),
        ]));

        Assert.Equal(2, await CountAsync(9201));
        Assert.Equal(1, await CountAsync(9202));
        Assert.Equal(40, await CountAsync(9203));
        Assert.Equal(1, await _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == other && playData.PlayDataId == 4209)
            .Select(playData => playData.Count)
            .SingleAsync()));
    }

    [GameDataFact]
    public async Task A_stat_refresh_counts_the_power_even_when_it_did_not_rise()
    {
        var power = 0;
        await _client.RunAsync<CharacterStatsService>(async (stats, _) =>
            power = (await stats.ComputeAsync(_client.CharacterId))!.CombatPoint);
        await _server.WithDbAsync(db => db.Characters
            .Where(character => character.Id == _client.CharacterId)
            .ExecuteUpdateAsync(set => set.SetProperty(character => character.CombatPoint, power)));

        await _client.RunAsync<CharacterStatsService>((stats, _) => stats.RefreshAsync(_client.CharacterId));

        Assert.True(power > 0);
        Assert.Equal(power, await CountAsync(301));
    }

    [GameDataFact]
    public async Task A_reach_counter_keeps_the_highest_value_reached()
    {
        await RecordAsync(PlayDataEvents.LevelReached(), 30);
        await RecordAsync(PlayDataEvents.LevelReached(), 20);

        Assert.Equal(30, await CountAsync(201));
        Assert.Equal(30, await CountAsync(100190));
    }

    [GameDataFact]
    public async Task A_growth_stage_counts_on_its_own_counter_by_key()
    {
        const int vermilionBird = 2;

        await RecordAsync(PlayDataEvents.MystiqueStageReached(vermilionBird), 5);
        await RecordAsync(PlayDataEvents.BuildingLevelReached(1000000), 3);

        Assert.Equal(5, await CountAsync(100302));
        Assert.Equal(0, await CountAsync(100301));
        Assert.Equal(3, await CountAsync(7801));
    }

    [GameDataFact]
    public async Task A_threshold_counter_holds_one_once_the_total_is_reached()
    {
        await RecordAsync(PlayDataEvents.ClosedTrainingTotalReached(), 100);
        Assert.Equal(100, await CountAsync(100250));
        Assert.Equal(0, await CountAsync(11001));

        await RecordAsync(PlayDataEvents.ClosedTrainingTotalReached(), 170);
        Assert.Equal(170, await CountAsync(100250));
        Assert.Equal(1, await CountAsync(11001));
    }

    [GameDataFact]
    public async Task An_enhancement_counts_attempts_outcomes_and_levels()
    {
        const int weapon = 2;
        const int sarmatiStaff = 240100001;

        await RecordAsync(PlayDataEvents.Enhanced(sarmatiStaff, weapon, 9, 10, maxLevel: 15, succeeded: true));
        await RecordAsync(PlayDataEvents.Enhanced(sarmatiStaff, weapon, 3, 3, maxLevel: 15, succeeded: false));

        Assert.Equal(2, await CountAsync(1701));
        Assert.Equal(1, await CountAsync(1710));
        Assert.Equal(1, await CountAsync(1711));
        Assert.Equal(1, await CountAsync(17821));
        Assert.Equal(1, await CountAsync(1712));
        Assert.Equal(0, await CountAsync(1702));
    }

    [GameDataFact]
    public async Task An_enhancement_jumping_several_levels_counts_every_level_it_passes()
    {
        const int weapon = 2;
        const int armor = 3;

        await RecordAsync(PlayDataEvents.Enhanced(1, weapon, 8, 11, maxLevel: 15, succeeded: true));
        await RecordAsync(PlayDataEvents.Enhanced(1, armor, 9, 9, maxLevel: 15, succeeded: true));

        Assert.Equal(1, await CountAsync(17821));
        Assert.Equal(0, await CountAsync(17831));
    }

    [GameDataFact]
    public async Task Gathering_counts_overall_and_by_object_type()
    {
        const int herb = 1;

        await RecordAsync(PlayDataEvents.Gathered(herb, moneyId: 0, stageType: 1));

        Assert.Equal(1, await CountAsync(2401));
        Assert.Equal(1, await CountAsync(100101));
        Assert.Equal(1, await CountAsync(600004));
        Assert.Equal(0, await CountAsync(100102));
    }

    [GameDataFact]
    public async Task Inner_force_counts_per_panel_and_for_all_panels()
    {
        const int muscleStrengthManual = 1001;

        await RecordAsync(PlayDataEvents.ForcePromoted(muscleStrengthManual));

        Assert.Equal(1, await CountAsync(51312));
        Assert.Equal(1, await CountAsync(100161));
        Assert.Equal(1, await CountAsync(51311));
        Assert.Equal(0, await CountAsync(51313));
    }

    [GameDataFact]
    public async Task Guild_creation_counts_creation_and_creation_or_join()
    {
        await RecordAsync(PlayDataEvents.GuildCreated());

        Assert.Equal(1, await CountAsync(5501));
        Assert.Equal(1, await CountAsync(100210));
        Assert.Equal(0, await CountAsync(5601));
    }

    [GameDataFact]
    public async Task The_first_presence_of_a_day_counts_once_and_achievements_see_it_at_once()
    {
        const int signInThreeTimes = 15301;

        var resets = await ApplyResetsAsync();
        Assert.True(resets);
        Assert.False(await ApplyResetsAsync());
        Assert.Equal(1, await CountAsync(153));

        await RecordAsync(PlayDataEvents.LoggedInToday(), 2);

        var achieved = false;
        await _client.RunAsync<AchievementService>(async (achievements, _) =>
            achieved = await achievements.IsAchievedAsync(_client.CharacterId, signInThreeTimes));
        Assert.True(achieved);
    }

    [GameDataFact]
    public async Task Loading_the_same_stage_again_is_no_new_entry()
    {
        var magicSquare = TestServer.Data.Stages.Values.First(stage => stage.StageType == "103").StageID;

        await EnterStageAsync(magicSquare);
        await EnterStageAsync(magicSquare);
        Assert.Equal(1, await CountAsync(4503));

        await EnterStageAsync(101003010);
        await EnterStageAsync(magicSquare);
        Assert.Equal(2, await CountAsync(4503));
    }

    [GameDataFact]
    public async Task Entering_the_same_stage_after_logging_out_is_a_new_entry()
    {
        var magicSquare = TestServer.Data.Stages.Values.First(stage => stage.StageType == "103").StageID;
        var player = new PlayerEntity
        {
            Session = _client.Session,
            CharacterId = _client.CharacterId,
            ZoneUid = 0,
            Name = "T",
        };

        await EnterStageAsync(magicSquare);
        await _server.Get<PlayerLeaveRegistry>().SaveAsync(player, zoneChange: false);
        await EnterStageAsync(magicSquare);

        Assert.Equal(2, await CountAsync(4503));
    }

    private Task EnterStageAsync(int stageId)
    {
        return _client.RunAsync<PlayDataService>((playData, ctx) =>
            playData.StageEnteredAsync(ctx, _client.CharacterId, stageId));
    }

    private async Task<bool> ApplyResetsAsync()
    {
        var daily = false;
        await _client.RunAsync<ResetService>(async (resets, _) =>
            daily = (await resets.ApplyAsync(_client.CharacterId)).Daily);

        return daily;
    }
}
