using Mistgate.Game.Arena;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Domination;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Contests.ContestPlayers;

namespace Mistgate.Server.Tests.Contests;

/// <summary>
/// Starting an Arena match through the leader's party dungeon start: the two teams of an Arena party, the field's level
/// and Power Score requirements and one Arena entry (DUNGEON_TICKET 10) per member, all or nobody.
/// </summary>
public sealed class ArenaEntryTests : IAsyncLifetime
{
    /// <summary>Bicheon Castle Arena, Single Match (BATTLE_FIELD_INFO).</summary>
    private const int SingleMatch = 100010;

    private const long ArenaTickets = 10;
    private const int Level = 100;

    private TestServer _server = null!;
    private TestClient _leader = null!;
    private TestClient _rival = null!;
    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _populated = _server.Get<ArenaRulesRegistry>().Find(SingleMatch) is not null;
        if (!_populated)
        {
            return;
        }

        _leader = await LogInAsync(_server, Level);
        _rival = await LogInAsync(_server, Level);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private ArenaMatchRegistry Matches => _server.Get<ArenaMatchRegistry>();

    [GameDataFact]
    public async Task The_field_is_read_from_its_table_row_and_stage_timers()
    {
        if (!_populated) return;

        var field = _server.Get<ArenaRulesRegistry>().Find(SingleMatch)!;
        var bestOfThree = _server.Get<ArenaRulesRegistry>().Find(100020)!;

        Assert.Equal((1, 1, 5, 30, 300, 30), (field.Rounds, field.WinsNeeded, field.TeamSize, field.WaitSeconds,
            field.FightSeconds, field.ClosingSeconds));
        Assert.Equal((3, 2), (bestOfThree.Rounds, bestOfThree.WinsNeeded));
        Assert.Equal((80, 100_000L, ArenaTickets), (field.EnterLevel, field.MinCombatPoint, field.TicketType));
    }

    [GameDataFact]
    public async Task A_match_starts_with_both_teams_and_costs_every_member_one_entry()
    {
        if (!_populated) return;

        var party = await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_leader], [_rival]);
        await StartAsync(_leader, SingleMatch);

        Assert.Equal(0, StartError(_leader));
        var match = Matches.Of(_leader.CharacterId)!;
        Assert.Same(match, Matches.Of(_rival.CharacterId));
        Assert.Equal((1, 2), (match.Find(_leader.CharacterId)!.Team, match.Find(_rival.CharacterId)!.Team));
        Assert.Equal(match.Uid, party.ContestUid);
        Assert.Equal(PartyCapacity.ArenaMembers, party.MaxMembers);
        Assert.Equal(match.Uid, _server.Get<InstanceRegistry>().Of(_rival.CharacterId)!.Uid);

        Assert.Equal(9, await TicketsAsync(_server, _leader.CharacterId, ArenaTickets));
        Assert.Equal(9, await TicketsAsync(_server, _rival.CharacterId, ArenaTickets));
    }

    [GameDataFact]
    public async Task A_party_with_one_team_only_cannot_start()
    {
        if (!_populated) return;

        await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_leader, _rival], []);
        await StartAsync(_leader, SingleMatch);

        Assert.Equal((int)PacketError.PartyEnterFailNotEnoughMemberCount, StartError(_leader));
        Assert.Null(Matches.Of(_leader.CharacterId));
    }

    [GameDataFact]
    public async Task Only_the_leader_of_an_arena_party_starts_a_match()
    {
        if (!_populated) return;

        await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_leader], [_rival]);
        await StartAsync(_rival, SingleMatch);

        var notLeader = Assert.Single(_rival.Received<_packet_s_party_error>(PacketType.GameClientPartyError));
        Assert.Equal((int)PacketError.PartyNotPartyLeader, notLeader.PartyErrorId);
        Assert.Null(Matches.Of(_rival.CharacterId));

        var plain = await LogInAsync(_server, Level);
        var other = await LogInAsync(_server, Level);
        await FormAsync(_server, 0, [plain, other], []);
        await StartAsync(plain, SingleMatch);
        Assert.Equal((int)PacketError.PartyEnterFailNotBattleField, StartError(plain));
    }

    [GameDataFact]
    public async Task A_member_short_of_power_score_or_entries_stops_the_match_and_nobody_pays()
    {
        if (!_populated) return;

        var weak = await LogInAsync(_server, Level);
        await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_leader], [weak]);
        await SetPowerAsync(_server, [weak], 1_000);
        await StartAsync(_leader, SingleMatch);

        Assert.Equal((int)PacketError.PartyNotEnoughCombatPoint, StartError(_leader));
        Assert.Contains(await TicketsAsync(_server, _leader.CharacterId, ArenaTickets), new long?[] { null, 10 });

        var party = _server.Get<PartyRegistry>().Of(_leader.CharacterId)!;
        await _server.Get<PartyRegistry>().LeaveAsync(party, weak.CharacterId, PartyRegistry.LeaveReasonLeave);
        await _rival.RunAsync<DungeonService>(async (dungeons, _) =>
        {
            (await dungeons.TicketAsync(_rival.CharacterId, ArenaTickets))!.Value = 0;
            await dungeons.SaveAsync();
        });

        await JoinAsync(_server, party, _rival, secondTeam: true);
        await SetPowerAsync(_server, [_leader, _rival], StrongPower);
        _leader.ClearSent();
        await StartAsync(_leader, SingleMatch);

        Assert.Equal((int)PacketError.PartyFailDungeonEnterNotEnoughCost, StartError(_leader));
        Assert.Contains(await TicketsAsync(_server, _leader.CharacterId, ArenaTickets), new long?[] { null, 10 });
        Assert.Null(Matches.Of(_leader.CharacterId));
    }

    [GameDataFact]
    public async Task Teams_are_fixed_and_the_party_closed_while_its_match_runs()
    {
        if (!_populated) return;

        await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_leader], [_rival]);
        await StartAsync(_leader, SingleMatch);
        Assert.Equal(0, StartError(_leader));
        Assert.NotNull(Matches.Of(_rival.CharacterId));
        await ArriveAsync(_leader);
        await ArriveAsync(_rival);

        _rival.ClearSent();
        await _rival.SendAsync<ChangeBattleTeamHandler>(new CLIENT_SERVER_CHANGE_BATTLE_TEAM());

        var reply = Assert.Single(_rival.Received<SERVER_CLIENT_CHANGE_BATTLE_TEAM>(PacketType.ServerClientChangeBattleTeam));
        Assert.Equal((uint)PacketError.PartyChangeTeamFailBattleStart, reply.Result);

        _leader.ClearSent();
        await StartAsync(_leader, SingleMatch);
        Assert.Equal((int)PacketError.PartyEnterFailStartDungeon, StartError(_leader));
    }
}
