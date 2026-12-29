using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Costs;
using Mistgate.Game.Objects;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Rewards;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Combat;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// The penalties of any death by the stage's death columns: experience loss (raised for chaotic grades) kept as a
/// recoverable death penalty with a free recovery limit, and PK_STEAL losses dropped as a drop object for the killer.
/// </summary>
public sealed class DeathPenaltyTests : IAsyncLifetime
{
    /// <summary>A field stage with experience loss, injury and steal group 1001.</summary>
    private const int PenaltyField = 300330;

    /// <summary>The siege castle: no death penalty.</summary>
    private const int SiegeStage = 101;

    private const int Level = 50;
    private const long StartExp = 1_000_000;

    /// <summary>A material of type 6 / 4, grade 1 (stealable by group 1001).</summary>
    private const int Material = 604100101;

    private TestServer _server = null!;
    private TestClient _victimClient = null!;
    private TestClient _killerClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _victimClient = _server.Connect(await _server.CreateCharacterAsync(level: Level, exp: StartExp));
        _killerClient = _server.Connect(await _server.CreateCharacterAsync(level: Level));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static PlayerEntity Enter(Zone zone, TestClient client, int grade = PvpRulesRegistry.NeutralGrade)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = zone.Uid,
            Name = $"P{client.CharacterId}",
            ClassId = 1,
            Level = Level,
            Hp = 0,
            MaxHp = 1000,
            PkGrade = grade,
        };
        zone.Players[player.CharacterId] = player;

        return player;
    }

    private Task DieToMonsterAsync(Zone zone, PlayerEntity victim)
    {
        var monster = new MonsterEntity
        {
            Uid = 9_001,
            ZoneUid = zone.Uid,
            Template = TestMonsters.Template(),
            Spawn = new MonsterSpawnPoint(1, 1, 0, 0, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
            Hp = 100,
        };
        zone.Monsters[monster.Uid] = monster;

        return _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, victim, monster);
    }

    private long ExpectedLoss(int gradePenaltyPercent)
    {
        var requiredExp = _server.Get<StatTableRegistry>().LevelRow(1, Level)!.Long("ReqExp");

        return _server.Get<DeathPenaltyRulesRegistry>().ExpLoss(Level, requiredExp, StartExp, gradePenaltyPercent);
    }

    private Task<long> ExpAsync() =>
        _server.WithDbAsync(db => db.Characters.Where(row => row.Id == _victimClient.CharacterId).Select(row => row.Exp).FirstAsync());

    [GameDataFact]
    public async Task A_death_to_a_monster_costs_experience_kept_as_a_recoverable_penalty()
    {
        var zone = new Zone(92_001, PenaltyField);
        var victim = Enter(zone, _victimClient);
        var expected = ExpectedLoss(0);
        Assert.True(expected > 0);

        await DieToMonsterAsync(zone, victim);

        Assert.Equal(StartExp - expected, await ExpAsync());
        var die = Assert.Single(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Equal(expected, die.PenaltyExp);
        Assert.Equal(1, die.ExpSaveLogCount);

        var added = Assert.Single(_victimClient.Received<GAME_CLIENT_DEATH_PENALTY_ADD>(PacketType.GameClientDeathPenaltyAdd));
        Assert.Equal(expected, added.DeathPenaltyAdd.Exp);
        Assert.Single(_victimClient.Received<GAME_CLIENT_DEATH_PENALTY_INFO>(PacketType.GameClientDeathPenaltyInfo));
    }

    [GameDataFact]
    public async Task A_chaotic_player_loses_more_experience()
    {
        var zone = new Zone(92_002, PenaltyField);
        var grade = _server.Get<PvpRulesRegistry>().Grade(4)!;
        var victim = Enter(zone, _victimClient, grade.Grade);

        await DieToMonsterAsync(zone, victim);

        Assert.True(grade.ExpPenaltyPercent > 0);
        Assert.Equal(StartExp - ExpectedLoss(grade.ExpPenaltyPercent), await ExpAsync());
        Assert.True(ExpectedLoss(grade.ExpPenaltyPercent) > ExpectedLoss(0));
    }

    [GameDataFact]
    public async Task A_stage_without_penalties_costs_nothing()
    {
        var zone = new Zone(92_003, SiegeStage);

        await DieToMonsterAsync(zone, Enter(zone, _victimClient));

        Assert.Equal(StartExp, await ExpAsync());
        Assert.Equal(0, Assert.Single(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie)).PenaltyExp);
    }

    [GameDataFact]
    public async Task Free_recoveries_stop_at_the_daily_limit()
    {
        var characterId = _victimClient.CharacterId;
        var limit = _server.Get<DeathPenaltyRulesRegistry>().FreeRecoveryLimit(Level);
        var ids = await _server.WithDbAsync(async db =>
        {
            var penalties = Enumerable.Range(0, limit + 1)
                .Select(_ => new DeathPenalty { CharacterId = characterId, PenaltyType = 1, Exp = 10, Level = Level })
                .ToList();
            db.Set<DeathPenalty>().AddRange(penalties);
            await db.SaveChangesAsync();

            return penalties.Select(penalty => penalty.Id).ToList();
        });

        var results = new List<int>();
        foreach (var id in ids)
        {
            await _victimClient.RunAsync<PlayerKillService>(async (playerKill, _) =>
                results.Add((await playerKill.RecoverAsync(characterId, id, 0)).Error));
        }

        Assert.All(results.Take(limit), error => Assert.Equal(0, error));
        Assert.Equal((int)PacketError.DeathPenaltyFreeRecoveryLimit, results[^1]);
    }

    [GameDataFact]
    public async Task A_chaotic_victim_drops_money_and_materials_for_its_killer_to_pick_up()
    {
        var zone = new Zone(92_004, PenaltyField);
        var victim = Enter(zone, _victimClient, grade: 5);
        var killer = Enter(zone, _killerClient);
        killer.Hp = 1000;
        await _victimClient.RunAsync<RewardService>(async (rewards, _) =>
        {
            var bag = new RewardBag();
            await rewards.GrantAsync(victim.CharacterId, MoneyId.Copper, 10_000_000, bag);
            await rewards.GrantAsync(victim.CharacterId, Material, 1000, bag);
            await rewards.SaveAsync();
        });

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, victim, EntityTypes.User, (ulong)killer.CharacterId);

        var die = Assert.Single(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.NotNull(die.Costinfo);
        Assert.NotEmpty(die.StealItemInfoList);

        var dropObject = Assert.Single(zone.Objects.Values.OfType<WorldObject>(), item => item.Drop is not null);
        var drop = dropObject.Drop!;
        Assert.Equal(killer.CharacterId, drop.OwnerId);
        Assert.Contains(drop.Goods, good => good.Id == MoneyId.Copper && good.Count > 0);
        Assert.Contains(drop.Goods, good => good.Id == Material && good.Count > 0);

        var drops = _server.Get<DeathDropRegistry>();
        Assert.Equal(0, drops.Check(killer.CharacterId, drop, DateTime.UtcNow));
        Assert.Equal((int)PacketError.CastingDropObjectNotOwnership, drops.Check(victim.CharacterId + 999, drop, DateTime.UtcNow));
        Assert.Equal(drop.Goods, drops.Claim(killer.CharacterId, drop, DateTime.UtcNow));
    }

    [GameDataFact]
    public void Strangers_get_the_non_owner_share_after_the_protection_and_only_so_often()
    {
        var rules = _server.Get<DeathPenaltyRulesRegistry>();
        var drops = _server.Get<DeathDropRegistry>();
        var now = DateTime.UtcNow;
        var drop = new DeathDrop(1, now.AddSeconds(-1), now.AddMinutes(5), [(MoneyId.Copper, 1000)]);

        var share = drops.Claim(2, drop, now);

        Assert.Equal(1000L * rules.NonOwnerPercent / 100, Assert.Single(share).Count);
        Assert.Equal(1, drops.PickupsOf(2, now));
    }
}
