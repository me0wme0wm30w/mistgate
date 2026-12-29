using Mistgate.Game.Arena;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.World.Party;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Contests.ContestPlayers;

namespace Mistgate.Server.Tests.Contests;

/// <summary>
/// A contest party cannot turn into another party type while its match runs or while it holds more members than the new
/// type allows, and an ordinary dungeon admits no more than its own capacity.
/// </summary>
public sealed class ContestPartyGuardTests : IAsyncLifetime
{
    private const int SingleMatch = 100010;

    private TestServer _server = null!;
    private TestClient _alpha = null!;
    private TestClient _beta = null!;
    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _populated = _server.Get<ArenaRulesRegistry>().Find(SingleMatch) is not null;
        if (!_populated)
        {
            return;
        }

        _alpha = await LogInAsync(_server, 100);
        _beta = await LogInAsync(_server, 100);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static Task ChangeTypeAsync(TestClient leader, PartyGroup party, uint stageType) =>
        leader.SendAsync<ChangePartyAttributeHandler>(new CLIENT_WORLD_CHANGE_PARTY_ATTRIBUTE
        {
            PartyUid = (ulong)party.Uid,
            ChangePartyAttribute = new _party_attribute { PartyStageType = stageType },
        });

    private static int PartyError(TestClient client) =>
        client.Received<_packet_s_party_error>(PacketType.GameClientPartyError).Select(error => error.PartyErrorId).LastOrDefault();

    [GameDataFact]
    public async Task A_contest_party_keeps_its_type_while_its_match_runs()
    {
        if (!_populated) return;

        var party = await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_alpha], [_beta]);
        await ContestPlayers.StartAsync(_alpha, SingleMatch);
        await ArriveAsync(_alpha);

        await ChangeTypeAsync(_alpha, party, 0);

        Assert.Equal((int)PacketError.CommonTryAgainInAFewMinutes, PartyError(_alpha));
        Assert.Equal(PartyCapacity.BattleFieldStageType, party.Attribute.PartyStageType);
    }

    [GameDataFact]
    public async Task A_party_holding_more_members_than_the_new_type_allows_keeps_its_type()
    {
        if (!_populated) return;

        var others = new List<TestClient>();
        for (var i = 0; i < 5; i++)
        {
            others.Add(await LogInAsync(_server, 100));
        }

        var party = await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_alpha, _beta, .. others], []);
        Assert.Equal(7, party.Snapshot().Length);

        await ChangeTypeAsync(_alpha, party, 0);

        Assert.Equal((int)PacketError.PartyWrongStageType, PartyError(_alpha));
        Assert.Equal(PartyCapacity.BattleFieldStageType, party.Attribute.PartyStageType);
    }

    [GameDataFact]
    public async Task An_ordinary_dungeon_admits_no_more_than_its_capacity()
    {
        if (!_populated) return;

        var others = new List<TestClient>();
        for (var i = 0; i < 5; i++)
        {
            others.Add(await LogInAsync(_server, 100));
        }

        var party = await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_alpha, _beta, .. others], []);
        var dungeon = _server.Get<InstanceDefRegistry>().Find(101)!;
        var leader = await _server.CharacterAsync(_alpha.CharacterId);

        await _alpha.RunAsync<InstanceAdmissionService>(async (admission, _) =>
        {
            var (error, members) = await admission.AdmitAsync(leader, dungeon, party);

            Assert.Equal(0, error);
            Assert.Equal(InstanceAdmissionService.CapacityOf(dungeon), members.Count);
            Assert.Contains(members, member => member.Id == _alpha.CharacterId);
        });
        Assert.True(InstanceAdmissionService.CapacityOf(dungeon) < 7);
    }
}
