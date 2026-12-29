using Mistgate.Domain.Costumes;
using Mistgate.Game.Stats;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.User;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Stats;

/// <summary>
/// STAT_CONTENTS_LIST: stat_contents_id is a stat-source id (STATUS_INFO.InfoValueAdd, 1 Level ... 45), one entry per
/// requested stat and source, and the entries add up to the stat's total. Costume 101001 (owned) gives physical attack
/// 20 +5 and 22 +5 (Wearable, 25).
/// </summary>
public sealed class StatBreakdownTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private long _characterId;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync(level: 10);
        _client = _server.Connect(_characterId);

        await _server.WithDbAsync(db =>
        {
            db.Set<CharacterCostume>().Add(new CharacterCostume { CharacterId = _characterId, CostumeId = 101001 });

            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<IReadOnlyList<_stat_contents_info>> AskAsync(params int[] stats)
    {
        var request = new CLIENT_GAME_STAT_CONTENTS_LIST();
        request.StatIdList.AddRange(stats);

        await _client.SendAsync<StatContentsListHandler>(request);

        var responses = _client.Received<GAME_CLIENT_STAT_CONTENTS_LIST>(PacketType.GameClientStatContentsList);
        var response = Assert.Single(responses);
        Assert.Equal(0, response.Result);

        return response.StatContentsList;
    }

    [GameDataFact]
    public async Task Every_entry_carries_a_stat_source_id_and_the_sources_add_up_to_the_total()
    {
        var rows = await AskAsync(StatusId.MaxHp, StatusId.PhysicalAttack);

        CharacterStats? stats = null;
        await _client.RunAsync<CharacterStatsService>(async (service, _) =>
        {
            stats = await service.ComputeAsync(_characterId);
        });
        var knownSources = StatContentsMap.SourceIds(TestServer.Data).ToHashSet();

        Assert.All(rows, row => Assert.Contains(row.StatContentsId, knownSources));

        foreach (var stat in new[] { StatusId.MaxHp, StatusId.PhysicalAttack })
        {
            var statRows = rows.Where(row => row.StatId == stat).ToList();
            var distinctSources = statRows.Select(row => row.StatContentsId).Distinct().Count();

            Assert.Equal(statRows.Count, distinctSources);
            Assert.Equal(stats!.Get(stat), statRows.Sum(row => (long)row.StatValue));
        }
    }

    [GameDataFact]
    public async Task Level_and_costume_are_reported_under_their_own_sources()
    {
        var rows = await AskAsync(StatusId.PhysicalAttack);

        Assert.Contains(rows, row => row.StatContentsId == StatSourceId.Level && row.StatValue > 0);
        var costume = Assert.Single(rows, row => row.StatContentsId == StatSourceId.Wearable);
        Assert.Equal(5, costume.StatValue);
    }

    [GameDataFact]
    public void Source_ids_are_the_info_value_add_ids()
    {
        var ids = StatContentsMap.SourceIds(TestServer.Data);

        Assert.Equal(1, ids[0]);
        Assert.Equal(45, ids[^1]);

        // 2400 is a CONTENTS_OPEN id, never on the wire.
        Assert.DoesNotContain(2400, ids);
    }
}
