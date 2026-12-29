using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Characters;
using Mistgate.Domain.PlayerKill;
using Mistgate.Domain.Progress;
using Mistgate.Game.Combat;
using Mistgate.Game.Fame;
using Mistgate.Game.Items;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Fame;
using Mistgate.Server.Handlers.Game.Pk;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// Reputation for bounty hunting: the hunter who defeats a bounty target earns the PK_GRADE.WantedFamePoint of the
/// target's grade on the fame quest PK_SYSTEM.FameQuestId, with the reputation-earned message, and the wanted list shows
/// those points on each poster.
/// </summary>
public sealed class WantedFameTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int DefeatUsersQuest = 20101;

    private TestServer _server = null!;
    private TestClient _registrant = null!;
    private TestClient _target = null!;
    private TestClient _hunter = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _registrant = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _target = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _hunter = _server.Connect(await _server.CreateCharacterAsync(level: 50));

        await _registrant.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddCurrencyAsync(_registrant.CharacterId, Rules.PrizeType, 1_000_000);
            await inventory.AddCurrencyAsync(_registrant.CharacterId, Rules.RegistrationCostType, 1_000_000);
            await inventory.SaveAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private WantedRulesRegistry Rules => _server.Get<WantedRulesRegistry>();

    [GameDataFact]
    public void Each_grade_pays_its_table_reputation_to_the_bounty_fame_quest()
    {
        Assert.Equal(DefeatUsersQuest, Rules.FameQuestId);
        Assert.Equal(new long[] { 0, 10, 20, 30, 40 }, Enumerable.Range(1, 5).Select(Rules.FamePoints));
        Assert.Equal(20, Rules.FamePointsAt(-600));
    }

    [GameDataFact]
    public async Task The_wanted_list_shows_the_reputation_of_the_target_grade()
    {
        await CreateProfilesAsync(targetAlignment: -600);
        await RegisterAsync();

        await _hunter.SendAsync<PkWantedListHandler>(new CLIENT_GAME_PK_WANTED_LIST());

        var list = Assert.Single(_hunter.Received<GAME_CLIENT_PK_WANTED_LIST>(PacketType.GameClientPkWantedList));
        var poster = Assert.Single(list.WantedList);
        Assert.Equal(Rules.FamePoints(3), poster.FramPoint);
    }

    [GameDataFact]
    public async Task Defeating_a_bounty_target_earns_the_hunter_its_reputation()
    {
        await CreateProfilesAsync(targetAlignment: 0);
        await RegisterAsync();

        var victim = await KillTargetAsync();
        var points = Rules.FamePoints(victim.PkGrade);
        Assert.True(points > 0);

        var update = Assert.Single(_hunter.Received<GAME_CLIENT_FAME_DATA>(PacketType.GameClientFameData));
        Assert.Equal((ulong)points, update.AddScore);
        var quest = Assert.Single(update.FameData.FameQuestList, entry => entry.FameQuestId == DefeatUsersQuest);
        Assert.True(quest.FameScore >= (ulong)points);

        var messages = _hunter.Received<GAME_CLIENT_SYSTEM_MESSAGE>(PacketType.GameClientSystemMessage);
        Assert.Contains(messages, message => message.MessageStringId == WantedRulesRegistry.FameEarnedMessage);

        var stored = await _server.WithDbAsync(db => db.Set<CharacterFameScore>().AsNoTracking().SingleAsync());
        Assert.Equal(points, stored.Score);

        _hunter.ClearSent();
        await _hunter.SendAsync<FameListHandler>(new CLIENT_GAME_FAME_LIST());
        var rank = Assert.Single(_hunter.Received<GAME_CLIENT_FAME_RANK>(PacketType.GameClientFameRank));
        Assert.True(rank.Score >= (ulong)points);
    }

    [GameDataFact]
    public async Task A_target_of_a_grade_without_reputation_earns_none()
    {
        await CreateProfilesAsync(targetAlignment: 5500);
        await RegisterAsync();

        var victim = await KillTargetAsync(grade: 1);

        Assert.Equal(0, Rules.FamePoints(victim.PkGrade));
        Assert.Empty(_hunter.Received<GAME_CLIENT_FAME_DATA>(PacketType.GameClientFameData));
        Assert.Empty(await _server.WithDbAsync(db => db.Set<CharacterFameScore>().AsNoTracking().ToListAsync()));
    }

    [GameDataFact]
    public async Task Awards_to_one_hunter_at_the_same_time_all_count()
    {
        await CreateProfilesAsync(targetAlignment: 0);
        await _hunter.EnterWorldAsync(FieldStage, 100, 0);
        var hunter = _server.Get<WorldService>().Find(_hunter.CharacterId)!;
        const int Awards = 8;
        const long Points = 10;

        async Task AwardAsync()
        {
            await using var scope = _server.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<FameService>().AwardAsync(hunter, Rules.FameQuestId, Points);
        }

        await Task.WhenAll(Enumerable.Range(0, Awards).Select(_ => Task.Run(AwardAsync)));

        var stored = await _server.WithDbAsync(db => db.Set<CharacterFameScore>().AsNoTracking().SingleAsync());
        Assert.Equal(Awards * Points, stored.Score);
    }

    [GameDataFact]
    public async Task A_wanted_player_killed_by_its_own_effect_keeps_its_bounty()
    {
        await CreateProfilesAsync(targetAlignment: 0);
        await RegisterAsync();
        await _target.EnterWorldAsync(FieldStage, 0, 0);

        var world = _server.Get<WorldService>();
        var victim = world.Find(_target.CharacterId)!;
        victim.Hp = 0;

        await _server.Get<PlayerDeathRegistry>()
            .PlayerDiedAsync(world.ZoneOf(victim)!, victim, EntityTypes.User, (ulong)_target.CharacterId);

        Assert.Single(await _server.WithDbAsync(db => db.Set<PlayerKillWanted>().AsNoTracking().ToListAsync()));
        Assert.Empty(await _server.WithDbAsync(db => db.Set<CharacterFameScore>().AsNoTracking().ToListAsync()));
    }

    private async Task RegisterAsync()
    {
        await _registrant.RunAsync<WantedBountyService>(async (bounties, _) =>
        {
            var result = await bounties.RegisterAsync(_registrant.CharacterId, _target.CharacterId, Rules.PrizeType, Rules.MinPrize);
            Assert.Equal(0, result.Error);
        });
    }

    // the kill and the world entry's background work both read the profiles: create them up front
    private Task CreateProfilesAsync(int targetAlignment) =>
        _server.WithDbAsync(db =>
        {
            db.Set<CharacterProfile>().AddRange(
                new CharacterProfile { CharacterId = _target.CharacterId, AlignmentPoints = targetAlignment },
                new CharacterProfile { CharacterId = _hunter.CharacterId });

            return db.SaveChangesAsync();
        });

    /// <summary>The hunter kills the target on a field stage; returns the target.</summary>
    private async Task<PlayerEntity> KillTargetAsync(int? grade = null)
    {
        await _target.EnterWorldAsync(FieldStage, 0, 0);
        await _hunter.EnterWorldAsync(FieldStage, 100, 0);

        var world = _server.Get<WorldService>();
        var victim = world.Find(_target.CharacterId)!;
        victim.PkGrade = grade ?? victim.PkGrade;
        victim.Hp = 0;
        _hunter.ClearSent();

        await _server.Get<PlayerDeathRegistry>()
            .PlayerDiedAsync(world.ZoneOf(victim)!, victim, EntityTypes.User, (ulong)_hunter.CharacterId);

        return victim;
    }
}
