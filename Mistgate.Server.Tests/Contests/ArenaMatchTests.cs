using Mistgate.Game;
using Mistgate.Game.Arena;
using Mistgate.Game.Combat;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Pk;
using Mistgate.Server.Handlers.Game.User;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Contests.ContestPlayers;

namespace Mistgate.Server.Tests.Contests;

/// <summary>
/// An Arena match from the first wait to its record: PvP only between standing enemies during a fight, a round lost by
/// the team with nobody standing (or with fewer standing when the combat time runs out), the fallen kept down until the
/// next round, Best of 3, leavers losing, the record and the Arena play-data counters (6001 wins, 6002 losses, 6003
/// matches played to the end), and a restart in the middle of a match.
/// </summary>
public sealed class ArenaMatchTests : IAsyncLifetime
{
    private const int SingleMatch = 100010;
    private const int BestOfThree = 100020;
    private const int Wins = 6001, Losses = 6002, Finished = 6003;

    private TestServer _server = null!;
    private TestClient _alpha = null!;
    private TestClient _beta = null!;
    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _populated = _server.Get<ArenaRulesRegistry>().Find(BestOfThree) is not null;
        if (!_populated)
        {
            return;
        }

        _alpha = await LogInAsync(_server, 100);
        _beta = await LogInAsync(_server, 100);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private ArenaMatchRegistry Matches => _server.Get<ArenaMatchRegistry>();

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    private async Task<(ArenaMatch Match, Zone Zone)> StartAsync(int fieldId, IReadOnlyList<TestClient> teamTwo)
    {
        await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_alpha], teamTwo);
        await ContestPlayers.StartAsync(_alpha, fieldId);
        Assert.Equal(0, StartError(_alpha));

        foreach (var client in teamTwo.Prepend(_alpha))
        {
            await ArriveAsync(client);
        }

        var match = Matches.Of(_alpha.CharacterId)!;
        return (match, _server.Get<InstanceRegistry>().Find(match.Uid)!.Zone);
    }

    private Task KillAsync(Zone zone, TestClient victim, TestClient killer)
    {
        var fallen = Player(victim);
        fallen.SetHp(0);

        return _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, fallen, EntityTypes.User, (ulong)killer.CharacterId);
    }

    [GameDataFact]
    public async Task A_single_match_is_won_by_the_team_left_standing()
    {
        if (!_populated) return;

        var (match, zone) = await StartAsync(SingleMatch, [_beta]);
        Assert.True(zone.Players.ContainsKey(_beta.CharacterId));
        Assert.Equal(PvpHitKind.Denied, Matches.Decide(zone, _alpha.CharacterId, _beta.CharacterId));

        await Matches.StepAsync(match.PhaseEndsAt);
        Assert.Equal(ArenaPhase.Fighting, match.Phase);
        Assert.Equal(PvpHitKind.Free, Matches.Decide(zone, _alpha.CharacterId, _beta.CharacterId));
        Assert.Equal(PkModes.Match, _server.Get<PvpArenaRegistry>().ForcedMode(zone, _alpha.CharacterId));

        await _alpha.SendAsync<PkModeHandler>(new _packet_c_pk_mode { PkMode = PkModes.Peaceful });
        var refused = _alpha.Received<GAME_CLIENT_PK_MODE>(PacketType.GameClientPkMode).Last();
        Assert.Equal(((uint)PacketError.PkNotChangePkMode, PkModes.Match), (refused.Result, refused.PkMode));

        _beta.ClearSent();
        await KillAsync(zone, _beta, _alpha);

        Assert.Equal((ArenaPhase.Closing, 1), (match.Phase, match.Winner));
        var result = Assert.Single(_beta.Received<GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT>(
            PacketType.GameClientNtfBattleFieldRoundResult));
        Assert.True(result.IsEndRound);
        Assert.Equal((1u, 1u, 0u), (result.RoundWinTeam, result.ATeamWinCount, result.BTeamWinCount));
        Assert.Equal(1u, Assert.Single(result.APartyMemberInfo).Killcount);
        Assert.Equal(match.PhaseEndsAt, _server.Get<InstanceRegistry>().Find(match.Uid)!.ExitAt);

        Assert.Equal((1, 0, 1), (await CounterAsync(_server, _alpha.CharacterId, Wins),
            await CounterAsync(_server, _alpha.CharacterId, Losses), await CounterAsync(_server, _alpha.CharacterId, Finished)));
        Assert.Equal((0, 1, 1), (await CounterAsync(_server, _beta.CharacterId, Wins),
            await CounterAsync(_server, _beta.CharacterId, Losses), await CounterAsync(_server, _beta.CharacterId, Finished)));

        await _alpha.RunAsync<ArenaRecordService>(async (records, _) =>
        {
            Assert.Equal((1, 0, 0), await records.TotalsAsync(_alpha.CharacterId));
            Assert.Equal((0, 1, 0), await records.TotalsAsync(_beta.CharacterId));
            Assert.EndsWith($":{SingleMatch}:1:1", Assert.Single(await records.HistoryAsync(_alpha.CharacterId)));
        });

        await Matches.StepAsync(match.PhaseEndsAt);
        Assert.Null(Matches.Of(_alpha.CharacterId));
        Assert.Equal(0, _server.Get<PartyRegistry>().Of(_alpha.CharacterId)!.ContestUid);
    }

    [GameDataFact]
    public async Task Best_of_three_plays_on_and_a_round_out_of_time_goes_to_the_team_with_more_standing()
    {
        if (!_populated) return;

        var gamma = await LogInAsync(_server, 100);
        var (match, zone) = await StartAsync(BestOfThree, [_beta, gamma]);

        await Matches.StepAsync(match.PhaseEndsAt);
        await KillAsync(zone, _beta, _alpha);
        await KillAsync(zone, gamma, _alpha);

        Assert.Equal((2, ArenaPhase.Waiting, 1, 0), (match.Round, match.Phase, match.Wins(1), match.Wins(2)));
        Assert.True(Player(_beta).Hp > 0);
        Assert.False(match.Find(_beta.CharacterId)!.Down);

        await Matches.StepAsync(match.PhaseEndsAt);
        await KillAsync(zone, _alpha, _beta);
        Assert.Equal((3, 1, 1), (match.Round, match.Wins(1), match.Wins(2)));

        await Matches.StepAsync(match.PhaseEndsAt);
        await Matches.StepAsync(match.PhaseEndsAt);

        Assert.Equal((ArenaPhase.Closing, 2, 1, 2), (match.Phase, match.Winner, match.Wins(1), match.Wins(2)));
        Assert.Equal(1, await CounterAsync(_server, _beta.CharacterId, Wins));
        Assert.Equal(1, await CounterAsync(_server, _alpha.CharacterId, Losses));
    }

    [GameDataFact]
    public async Task A_fallen_fighter_stays_down_until_the_next_round()
    {
        if (!_populated) return;

        var gamma = await LogInAsync(_server, 100);
        var (match, zone) = await StartAsync(BestOfThree, [_beta, gamma]);
        await Matches.StepAsync(match.PhaseEndsAt);

        await KillAsync(zone, gamma, _alpha);
        Assert.True(Matches.HoldsDown(gamma.CharacterId));
        Assert.Equal(PvpHitKind.Denied, Matches.Decide(zone, _alpha.CharacterId, gamma.CharacterId));

        gamma.ClearSent();
        await gamma.SendAsync<RevivalHandler>(new _packet_c_revival { Type = 0 });

        var refused = Assert.Single(gamma.Received<_packet_game_client_revival_result>(PacketType.GameClientRevivalResult));
        Assert.Equal((uint)PacketError.CommonTryAgainInAFewMinutes, refused.RevivalResult);
        Assert.Equal(0, Player(gamma).Hp);

        var alive = _beta.Received<GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT>(PacketType.GameClientNtfBattleUserAliveCount).Last();
        Assert.Equal((1u, 1u, 1u, 2u), (alive.ATeamAliveCount, alive.BTeamAliveCount, alive.ATeamCount, alive.BTeamCount));
    }

    [GameDataFact]
    public async Task A_fallen_arena_fighter_cannot_be_revived_by_a_teammate_before_the_next_round()
    {
        if (!_populated) return;

        var gamma = await LogInAsync(_server, 100);
        var (match, zone) = await StartAsync(BestOfThree, [_beta, gamma]);
        await Matches.StepAsync(match.PhaseEndsAt);

        await KillAsync(zone, gamma, _alpha);
        Assert.True(Matches.HoldsDown(gamma.CharacterId));

        await _beta.SendAsync<OneUserRebirthHandler>(new CLIENT_GAME_ONE_USER_REBIRTH { TargetUid = (ulong)gamma.CharacterId });

        var reply = _beta.Received<GAME_CLIENT_ONE_USER_REBIRTH>(PacketType.GameClientOneUserRebirth).Last();
        Assert.Equal((int)PacketError.CommonTryAgainInAFewMinutes, reply.Result);
        Assert.Equal(0, Player(gamma).Hp);
    }

    [GameDataFact]
    public async Task A_fighter_who_leaves_loses_the_match_and_counts_nothing()
    {
        if (!_populated) return;

        var (match, _) = await StartAsync(SingleMatch, [_beta]);
        await Matches.StepAsync(match.PhaseEndsAt);

        await _beta.RunAsync<InstanceExitService>((exits, ctx) => exits.LeaveAsync(ctx));
        await Matches.StepAsync(UnixTime.Now);

        Assert.Equal((ArenaPhase.Closing, 1), (match.Phase, match.Winner));
        Assert.True(match.Find(_beta.CharacterId)!.Left);
        Assert.Null(Matches.Of(_beta.CharacterId));
        Assert.Equal(0, await CounterAsync(_server, _beta.CharacterId, Finished));
        await _beta.RunAsync<ArenaRecordService>(async (records, _) =>
            Assert.Equal((0, 1, 0), await records.TotalsAsync(_beta.CharacterId)));
    }

    [GameDataFact]
    public async Task A_round_out_of_time_with_equal_teams_standing_is_drawn_and_so_is_the_match()
    {
        if (!_populated) return;

        var (match, _) = await StartAsync(SingleMatch, [_beta]);
        await Matches.StepAsync(match.PhaseEndsAt);
        await Matches.StepAsync(match.PhaseEndsAt);

        Assert.Equal((ArenaPhase.Closing, 0), (match.Phase, match.Winner));
        Assert.Equal((0, 0, 1), (await CounterAsync(_server, _alpha.CharacterId, Wins),
            await CounterAsync(_server, _alpha.CharacterId, Losses), await CounterAsync(_server, _alpha.CharacterId, Finished)));
    }

    [GameDataFact]
    public async Task A_running_match_survives_a_restart()
    {
        if (!_populated) return;

        var (match, _) = await StartAsync(BestOfThree, [_beta]);
        await Matches.StepAsync(match.PhaseEndsAt);

        await using var restarted = await _server.SaveAndRestartAsync();
        var restored = restarted.Get<ArenaMatchRegistry>().Of(_alpha.CharacterId)!;

        Assert.Equal((match.Uid, 1, ArenaPhase.Fighting, match.PhaseEndsAt),
            (restored.Uid, restored.Round, restored.Phase, restored.PhaseEndsAt));
        Assert.Same(restarted.Get<ArenaMatchRegistry>(), restarted.Get<InstanceRegistry>().Find(match.Uid)!.Contest);
    }
}
