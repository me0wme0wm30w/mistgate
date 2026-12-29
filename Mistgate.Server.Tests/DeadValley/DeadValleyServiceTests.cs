using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Progress;
using Mistgate.Game.Combat;
using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// A Dead Valley battle through DeadValleyService and the battle registry: live score pushes, a kill between teams, the
/// end-of-battle result with team-rank and MVP rewards, the season score and log, and leaving early.
/// </summary>
public sealed class DeadValleyServiceTests : IAsyncLifetime
{
    private const int LargeBoss = 1430001;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private TestClient _second = null!;

    private Zone _zone = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));
        _second = _server.Connect(await _server.CreateCharacterAsync(classId: 3));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null;
        _zone = new Zone(88_001, rules.StageId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<PlayerEntity> EnterAsync(TestClient client, int classId) =>
        DeadValleyEntry.EnterAsync(_server, client, _zone, classId);

    [GameDataFact]
    public async Task Entrants_get_separate_teams_and_live_score_updates()
    {
        if (!_populated) return;

        var first = await EnterAsync(_first, 1);
        await EnterAsync(_second, 3);
        var battles = _server.Get<DeadValleyBattleRegistry>();

        await battles.OnMonsterKilledAsync(first, LargeBoss);

        Assert.NotEqual(battles.Fighter(_first.CharacterId)!.Team, battles.Fighter(_second.CharacterId)!.Team);

        var start = _second.Received<GAME_CLIENT_DEADVALLEY_BATTLE_START>(PacketType.GameClientDeadvalleyBattleStart);
        Assert.Equal(2, start[^1].DeadValleyTeamInfoList.Count);

        var score = _first.Received<GAME_CLIENT_DEADVALLEY_UPDATE_SCORE>(PacketType.GameClientDeadvalleyUpdateScore)[^1];
        Assert.Equal(750, score.Score);

        var ranks = _second.Received<GAME_CLIENT_DEADVALLEY_NOTIFY_TEAM_RANK>(PacketType.GameClientDeadvalleyNotifyTeamRank)[^1];
        Assert.Equal(750, ranks.TeamRanks[0].TeamScore);
    }

    [GameDataFact]
    public async Task A_kill_between_teams_scores_for_the_victims_class_and_counts_a_death()
    {
        if (!_populated) return;

        var first = await EnterAsync(_first, 1);
        var second = await EnterAsync(_second, 3);
        var battles = _server.Get<DeadValleyBattleRegistry>();

        await battles.OnPlayerDiedAsync(_zone, second, EntityTypes.User, (ulong)first.CharacterId);

        var killer = battles.Fighter(first.CharacterId)!;
        Assert.Equal(600, killer.Score);
        Assert.Equal(1, killer.Kills);
        Assert.Equal(1, battles.Fighter(second.CharacterId)!.Deaths);
    }

    [GameDataFact]
    public async Task The_end_of_battle_ranks_the_teams_rewards_and_records_the_season_score()
    {
        if (!_populated) return;

        var first = await EnterAsync(_first, 1);
        await EnterAsync(_second, 3);
        await _server.Get<DeadValleyBattleRegistry>().OnMonsterKilledAsync(first, LargeBoss);
        await _server.Get<DeadValleyBattleRegistry>().OnRevivedAsync(first, DeadValleyEntry.AddTeammate(_server, first));

        await _first.RunAsync<DeadValleyService>((valley, _) => valley.FinishBattleAsync(_first.CharacterId));

        var result = Assert.Single(
            _first.Received<GAME_CLIENT_DEADVALLEY_BATTLE_RESULT>(PacketType.GameClientDeadvalleyBattleResult));
        Assert.Equal(first.Name, result.MvpNickname);
        Assert.Equal(1050, result.TeamResultList[0].TeamScore);

        await _first.RunAsync<DeadValleyRewardService>((rewards, _) =>
        {
            Assert.Equal(rewards.Items(0, 1).Select(item => item.Itemindex), result.GetRewardItems.Select(item => item.Itemindex));
            Assert.Equal(rewards.Items(1, 1).Select(item => item.Itemindex), result.GetMvpRewardItems.Select(item => item.Itemindex));
            Assert.NotEmpty(result.GetRewardItems);

            return Task.CompletedTask;
        });

        await _first.RunAsync<DeadValleyService>(async (valley, _) =>
        {
            var (score, rank) = await valley.ScoreAsync(_first.CharacterId, valley.Season().Id);
            var log = Assert.Single(await valley.LogAsync(_first.CharacterId));

            Assert.Equal(1050, score);
            Assert.Equal(1, rank);
            Assert.Equal((1, 1050, true), (log.Rank, log.Point, log.IsMvp));
        });
    }

    [GameDataFact]
    public async Task A_battle_under_the_reward_floor_earns_no_reward()
    {
        if (!_populated) return;

        var first = await EnterAsync(_first, 1);
        await _server.Get<DeadValleyBattleRegistry>().OnRevivedAsync(first, DeadValleyEntry.AddTeammate(_server, first));

        await _first.RunAsync<DeadValleyService>((valley, _) => valley.FinishBattleAsync(_first.CharacterId));

        var result = Assert.Single(
            _first.Received<GAME_CLIENT_DEADVALLEY_BATTLE_RESULT>(PacketType.GameClientDeadvalleyBattleResult));
        Assert.Empty(result.GetRewardItems);
        Assert.Empty(result.GetMvpRewardItems);
    }

    [GameDataFact]
    public async Task Finishing_a_battle_twice_logs_it_once()
    {
        if (!_populated) return;

        await EnterAsync(_first, 1);

        await _first.RunAsync<DeadValleyService>((valley, _) => valley.FinishBattleAsync(_first.CharacterId));
        await _first.RunAsync<DeadValleyService>((valley, _) => valley.FinishBattleAsync(_first.CharacterId));

        await _first.RunAsync<DeadValleyService>(async (valley, _) => Assert.Single(await valley.LogAsync(_first.CharacterId)));

        const int valleyBattlesFinished = 8000;
        var counted = await _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == _first.CharacterId && playData.PlayDataId == valleyBattlesFinished)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
        Assert.Equal(1, counted);
    }

    [GameDataFact]
    public async Task Leaving_while_the_battle_runs_forfeits_its_score()
    {
        if (!_populated) return;

        var first = await EnterAsync(_first, 1);
        await _server.Get<DeadValleyBattleRegistry>().OnMonsterKilledAsync(first, LargeBoss);

        await _first.RunAsync<DeadValleyService>(async (valley, _) =>
        {
            await valley.ForfeitBattleAsync(_first.CharacterId);

            var (score, _) = await valley.ScoreAsync(_first.CharacterId, valley.Season().Id);
            var log = Assert.Single(await valley.LogAsync(_first.CharacterId));

            Assert.Equal(0, score);
            Assert.Equal(0, log.Point);
        });

        Assert.Null(_server.Get<DeadValleyBattleRegistry>().Fighter(_first.CharacterId));
    }
}
