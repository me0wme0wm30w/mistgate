using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.WorldServers;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Ranking;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Progression;

/// <summary>
/// The ranking window (CLIENT_GAME_RANKING_INFO): each RANKING_CATEGORY gets its own board and rank - power and level,
/// overall or one class, and clan power - within the asking session's world.
/// </summary>
public sealed class RankingBoardTests : IAsyncLifetime
{
    private const int Warrior = 1;
    private const int Sorcerer = 2;
    private const uint PowerAll = 10101;
    private const uint PowerWarrior = 10102;
    private const uint LevelAll = 10401;
    private const uint ClanPower = 20100;
    private const uint Codex = 10500;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<long> CharacterAsync(int classId, int level, int combatPoint)
    {
        var id = await _server.CreateCharacterAsync(classId, level);
        var worldId = _server.Get<WorldRegistry>().Default.Id;
        await _server.WithDbAsync(db => db.Characters
            .Where(character => character.Id == id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(character => character.CombatPoint, combatPoint)
                .SetProperty(character => character.WorldId, worldId)));

        return id;
    }

    private async Task<(TestClient Client, GAME_CLIENT_RANKING_INFO Info)> RequestAsync(long characterId, uint category)
    {
        var client = _server.Connect(characterId);
        await client.SendAsync<RankingInfoHandler>(new CLIENT_GAME_RANKING_INFO { Rankingtype = category });

        return (client, Assert.Single(client.Received<GAME_CLIENT_RANKING_INFO>(PacketType.GameClientRankingInfo)));
    }

    private static List<ulong> Board(TestClient client)
    {
        var board = Assert.Single(client.Received<GAME_CLIENT_CHARACTER_RANKING_INFO>(PacketType.GameClientCharacterRankingInfo));

        return board.RankingInfo.Select(row => row.CharacterUid).ToList();
    }

    [GameDataFact]
    public async Task A_class_power_board_ranks_only_that_class()
    {
        var strongWarrior = await CharacterAsync(Warrior, 10, 900);
        var weakWarrior = await CharacterAsync(Warrior, 10, 300);
        var sorcerer = await CharacterAsync(Sorcerer, 10, 2000);

        var (client, info) = await RequestAsync(weakWarrior, PowerWarrior);

        Assert.Equal([(ulong)strongWarrior, (ulong)weakWarrior], Board(client));
        Assert.Equal((2u, 300u), (info.Myrank, info.CurrentValue));

        var (_, sorcererInfo) = await RequestAsync(sorcerer, PowerWarrior);
        Assert.Equal(0u, sorcererInfo.Myrank);

        var (allClient, allInfo) = await RequestAsync(weakWarrior, PowerAll);
        Assert.Equal([(ulong)sorcerer, (ulong)strongWarrior, (ulong)weakWarrior], Board(allClient));
        Assert.Equal(3u, allInfo.Myrank);
    }

    [GameDataFact]
    public async Task The_level_board_ranks_by_level_not_power()
    {
        var high = await CharacterAsync(Warrior, 30, 100);
        var low = await CharacterAsync(Warrior, 5, 5000);

        var (client, info) = await RequestAsync(low, LevelAll);

        Assert.Equal([(ulong)high, (ulong)low], Board(client));
        Assert.Equal((2u, 5u), (info.Myrank, info.CurrentValue));
    }

    [GameDataFact]
    public async Task The_clan_board_ranks_clans_by_their_members_power()
    {
        var a1 = await CharacterAsync(Warrior, 10, 400);
        var a2 = await CharacterAsync(Warrior, 10, 400);
        var b1 = await CharacterAsync(Warrior, 10, 700);
        await _server.WithDbAsync(async db =>
        {
            var worldId = _server.Get<WorldRegistry>().Default.Id;
            var small = new Guild { Name = "Small", MasterId = b1, MasterName = "B", WorldId = worldId };
            var big = new Guild { Name = "Big", MasterId = a1, MasterName = "A", WorldId = worldId };
            db.Set<Guild>().AddRange(small, big);
            await db.SaveChangesAsync();

            db.Set<GuildMember>().AddRange(
                new GuildMember { CharacterId = a1, GuildId = big.Id },
                new GuildMember { CharacterId = a2, GuildId = big.Id },
                new GuildMember { CharacterId = b1, GuildId = small.Id });
            await db.SaveChangesAsync();
        });

        var (client, info) = await RequestAsync(b1, ClanPower);

        var board = Assert.Single(client.Received<GAME_CLIENT_GUILD_RANKING_INFO>(PacketType.GameClientGuildRankingInfo));
        var rows = board.GuildRankingInfo.Select(row => (row.GuildName, row.RankingValue, row.GuildMemberNum)).ToList();
        Assert.Equal([("Big", 800L, 2u), ("Small", 700L, 1u)], rows);
        Assert.Equal((2u, 700u), (info.Myrank, info.CurrentValue));
    }

    [GameDataFact]
    public async Task A_category_without_a_kept_score_has_an_empty_board_and_no_rank()
    {
        var me = await CharacterAsync(Warrior, 10, 400);

        var (client, info) = await RequestAsync(me, Codex);

        Assert.Empty(Board(client));
        Assert.Equal((0u, 0u), (info.Result, info.Myrank));
    }
}
