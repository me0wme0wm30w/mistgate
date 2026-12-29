using Mistgate.Domain.Characters;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Costs;
using Mistgate.Game.PlayerKill;
using Mistgate.GameData;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Death penalty experience (PlayerKillService, DEATHPENALTY_EXP rates per 10000): free and paid recovery, all or
/// nothing, once per penalty and only by its owner.
/// </summary>
public sealed class DeathPenaltyRecoveryTests : IAsyncLifetime
{
    private const int FreeRecovery = 0;
    private const int GeneralRecovery = 1;
    private const int PenaltyLevel = 20;
    private const long LostExp = 10_000;
    private const long StartExp = 500;

    private TestServer _server = null!;

    private long _characterId;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync(level: PenaltyLevel, exp: StartExp);
        _client = _server.Connect(_characterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>The DEATHPENALTY_EXP row of <see cref="PenaltyLevel"/> (null when the tables are not populated).</summary>
    private static CsvRow? PenaltyRow()
    {
        return TestServer.Data.Table("DEATHPENALTY_EXP").Find("MaxLv", PenaltyLevel);
    }

    private Task<long> AddPenaltyAsync(long characterId, DateTime? createdAt = null)
    {
        return _server.WithDbAsync(async db =>
        {
            var penalty = new DeathPenalty
            {
                CharacterId = characterId,
                Exp = LostExp,
                Level = PenaltyLevel,
                CreatedAt = createdAt ?? DateTime.UtcNow,
            };
            db.Set<DeathPenalty>().Add(penalty);
            await db.SaveChangesAsync();

            return penalty.Id;
        });
    }

    private Task GiveCopperAsync(long amount)
    {
        return _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency
            {
                CharacterId = _characterId,
                CostSubType = MoneyId.Copper,
                Amount = amount,
            });

            return db.SaveChangesAsync();
        });
    }

    private async Task<DeathPenaltyRecovery> RecoverAsync(long penaltyId, int type, TestClient? client = null)
    {
        var owner = client ?? _client;
        DeathPenaltyRecovery? recovery = null;

        await owner.RunAsync<PlayerKillService>(async (service, _) =>
        {
            recovery = await service.RecoverAsync(owner.CharacterId, penaltyId, type);
        });

        return recovery!;
    }

    private async Task<long> ExpAsync() => (await _server.CharacterAsync(_characterId)).Exp;

    [GameDataFact]
    public async Task Free_recovery_returns_the_free_share_of_the_lost_experience()
    {
        if (PenaltyRow() is not { } row) return;

        var penaltyId = await AddPenaltyAsync(_characterId);

        var recovery = await RecoverAsync(penaltyId, FreeRecovery);

        var expected = LostExp * row.Int("FreeRecovery_EXPRate") / 10000;
        Assert.Equal(0, recovery.Error);
        Assert.Equal(expected, recovery.AddExp);
        Assert.Equal(StartExp + expected, await ExpAsync());
    }

    [GameDataFact]
    public async Task General_recovery_charges_its_cost_and_returns_the_general_share()
    {
        if (PenaltyRow() is not { } row || row.Int("GeneralRecovery_CostType") != MoneyId.Copper) return;

        var cost = row.Long("GeneralRecovery_CostCnt");
        await GiveCopperAsync(cost + 5);
        var penaltyId = await AddPenaltyAsync(_characterId);

        var recovery = await RecoverAsync(penaltyId, GeneralRecovery);

        Assert.Equal(0, recovery.Error);
        Assert.Equal(LostExp * row.Int("GeneralRecovery_EXPRate") / 10000, recovery.AddExp);
        var copper = Assert.Single(recovery.Costs);
        Assert.Equal(5, copper.CurrentValue);
    }

    [GameDataFact]
    public async Task General_recovery_without_the_cost_changes_nothing()
    {
        if (PenaltyRow() is not { } row || row.Long("GeneralRecovery_CostCnt") <= 1) return;

        await GiveCopperAsync(row.Long("GeneralRecovery_CostCnt") - 1);
        var penaltyId = await AddPenaltyAsync(_characterId);

        var recovery = await RecoverAsync(penaltyId, GeneralRecovery);

        Assert.Equal((int)PacketError.CommonSmallCostValue, recovery.Error);
        Assert.Equal(StartExp, await ExpAsync());
        Assert.Single(await PenaltiesAsync());
    }

    [GameDataFact]
    public async Task A_penalty_can_be_recovered_only_once()
    {
        var penaltyId = await AddPenaltyAsync(_characterId);
        await RecoverAsync(penaltyId, FreeRecovery);
        var expAfterFirst = await ExpAsync();

        var second = await RecoverAsync(penaltyId, FreeRecovery);

        Assert.Equal((int)PacketError.DeathPenaltyNotExistData, second.Error);
        Assert.Equal(expAfterFirst, await ExpAsync());
    }

    [GameDataFact]
    public async Task Another_character_cannot_recover_someone_elses_penalty()
    {
        var penaltyId = await AddPenaltyAsync(_characterId);
        var stranger = _server.Connect(await _server.CreateCharacterAsync(level: PenaltyLevel));

        var recovery = await RecoverAsync(penaltyId, FreeRecovery, stranger);

        Assert.Equal((int)PacketError.DeathPenaltyNotExistData, recovery.Error);
        Assert.Single(await PenaltiesAsync());
    }

    [GameDataFact]
    public async Task Another_character_cannot_delete_someone_elses_penalty()
    {
        var penaltyId = await AddPenaltyAsync(_characterId);
        var stranger = _server.Connect(await _server.CreateCharacterAsync());
        var deleted = true;

        await stranger.RunAsync<PlayerKillService>(async (service, _) =>
        {
            deleted = await service.DeletePenaltyAsync(stranger.CharacterId, penaltyId);
        });

        Assert.False(deleted);
        Assert.Single(await PenaltiesAsync());
    }

    [GameDataFact]
    public async Task The_penalty_list_holds_only_unrecovered_penalties_newest_first()
    {
        var older = await AddPenaltyAsync(_characterId, DateTime.UtcNow.AddHours(-2));
        var newer = await AddPenaltyAsync(_characterId, DateTime.UtcNow.AddHours(-1));
        var recovered = await AddPenaltyAsync(_characterId);
        await RecoverAsync(recovered, FreeRecovery);

        var penalties = await PenaltiesAsync();

        Assert.Equal([newer, older], penalties.Select(penalty => penalty.Id));
    }

    [GameDataTheory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(99)]
    public async Task An_unknown_recovery_type_is_refused_and_recovers_nothing(int type)
    {
        var penaltyId = await AddPenaltyAsync(_characterId);

        var recovery = await RecoverAsync(penaltyId, type);

        Assert.Equal((int)PacketError.DeathPenaltyNotExistData, recovery.Error);
        Assert.Equal(StartExp, await ExpAsync());
        Assert.Single(await PenaltiesAsync());
    }

    [GameDataFact]
    public async Task An_expired_penalty_cannot_be_recovered()
    {
        var lifetime = _server.Get<DeathPenaltyRulesRegistry>().Lifetime;
        var penaltyId = await AddPenaltyAsync(_characterId, DateTime.UtcNow - lifetime - TimeSpan.FromHours(1));

        var recovery = await RecoverAsync(penaltyId, FreeRecovery);

        Assert.Equal((int)PacketError.DeathPenaltyNotExistData, recovery.Error);
        Assert.Equal(StartExp, await ExpAsync());
    }

    private async Task<List<DeathPenalty>> PenaltiesAsync()
    {
        var penalties = new List<DeathPenalty>();

        await _client.RunAsync<PlayerKillService>(async (service, _) =>
        {
            penalties = await service.PenaltiesAsync(_characterId);
        });

        return penalties;
    }
}
