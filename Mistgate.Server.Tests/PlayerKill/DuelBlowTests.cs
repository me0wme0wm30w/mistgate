using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.Duel;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// Every kind of damage from a duel opponent follows the duel rule: a hit sent back by a reflect state and a buff's damage
/// over time leave the loser at 1 HP and end the duel with the opponent as winner; a death between duel opponents costs
/// no death penalty.
/// </summary>
public sealed class DuelBlowTests : IAsyncLifetime
{
    /// <summary>A stage where players may not fight outside duels.</summary>
    private const int SafeStage = 1001;

    /// <summary>A field stage with experience loss, injury and steal.</summary>
    private const int PenaltyField = 300330;

    private const int FieldStage = 101003010;
    private const int Level = 50;
    private const long StartExp = 1_000_000;
    private const int HealthyHp = 1_000_000;
    private const int MaxTries = 60;

    private TestServer _server = null!;
    private TestClient _firstClient = null!;
    private TestClient _secondClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _firstClient = _server.Connect(await _server.CreateCharacterAsync(level: Level, exp: StartExp));
        _secondClient = _server.Connect(await _server.CreateCharacterAsync(classId: 3, level: Level, exp: StartExp));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static PlayerEntity Enter(Zone zone, TestClient client, int hp)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = zone.Uid,
            Name = $"P{client.CharacterId}",
            ClassId = 1,
            Level = Level,
            Hp = hp,
            MaxHp = Math.Max(hp, HealthyHp),
        };
        zone.Players[player.CharacterId] = player;

        return player;
    }

    private void StartDuel(PlayerEntity first, PlayerEntity second) =>
        _server.Get<DuelRegistry>().Start(first.CharacterId, second.CharacterId, DateTime.UtcNow.AddMinutes(3));

    private static PlayerStrike Strike(PlayerEntity attacker) => new(
        attacker,
        0,
        1,
        null,
        500,
        SkillDamage.None,
        [],
        1,
        new BuffCaster(EntityTypes.User, (ulong)attacker.CharacterId, 500),
        false);

    private void AssertDuelWon(PlayerEntity winner, PlayerEntity loser, TestClient loserClient)
    {
        Assert.False(_server.Get<DuelRegistry>().InDuel(loser.CharacterId));
        var end = Assert.Single(loserClient.Received<GAME_CLIENT_DUEL_END>(PacketType.GameClientDuelEnd));
        Assert.Equal(winner.CharacterId, end.WinnerUid);
        Assert.Equal(loser.CharacterId, end.LoserUid);
        Assert.Empty(loserClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
    }

    [GameDataFact]
    public async Task A_reflected_blow_leaves_the_attacking_duelist_at_one_hp_and_loses_it_the_duel()
    {
        var zone = new Zone(93_001, SafeStage);
        var attacker = Enter(zone, _firstClient, 2);
        var victim = Enter(zone, _secondClient, HealthyHp);
        var reflect = Def(9_001, time: 600, effects: State(BuffEffectId.Reflect, 10_000));
        Put(_server.Get<BuffStateRegistry>().Holder(BuffRegistry.Player(victim.CharacterId)), reflect, now: DateTime.UtcNow);
        StartDuel(attacker, victim);

        var target = new _attack_target_info { Targettype = EntityTypes.User, Targetid = (ulong)victim.CharacterId };
        for (var i = 0; i < MaxTries && victim.Hp == HealthyHp; i++)
        {
            await _firstClient.RunAsync<PlayerHitService>((hits, _) => hits.HitTargetsAsync(zone, Strike(attacker), [target]));
        }

        Assert.Equal(1, attacker.Hp);
        AssertDuelWon(victim, attacker, _firstClient);
    }

    [GameDataFact]
    public async Task Damage_over_time_from_the_duel_opponent_leaves_one_hp_and_decides_the_duel()
    {
        await _firstClient.EnterWorldAsync(FieldStage, 0, 0);
        await _secondClient.EnterWorldAsync(FieldStage, 100, 0);
        var world = _server.Get<WorldService>();
        var victim = world.Find(_firstClient.CharacterId)!;
        var opponent = world.Find(_secondClient.CharacterId)!;
        (victim.Hp, victim.MaxHp) = (10, HealthyHp);
        StartDuel(victim, opponent);

        var dot = new BuffEffect(BuffIndexType.Effect, BuffEffectId.DotFlat, HealthyHp, 0, 0, 0);
        var buff = new ActiveBuff
        {
            Def = Def(9_002, effects: dot),
            OwnerType = EntityTypes.User,
            OwnerUid = (ulong)opponent.CharacterId,
        };
        var key = BuffRegistry.Player(victim.CharacterId);
        await _server.Get<BuffEffectRegistry>().ApplyAsync(key, _server.Get<BuffStateRegistry>().Holder(key), buff);

        Assert.True(victim.Hp > 0);
        AssertDuelWon(opponent, victim, _firstClient);
    }

    [GameDataFact]
    public async Task A_death_to_the_duel_opponent_costs_no_death_penalty()
    {
        var zone = new Zone(93_003, PenaltyField);
        var victim = Enter(zone, _firstClient, 0);
        var opponent = Enter(zone, _secondClient, HealthyHp);
        StartDuel(victim, opponent);

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, victim, EntityTypes.User, (ulong)opponent.CharacterId);

        var exp = await _server.WithDbAsync(db =>
            db.Characters.Where(row => row.Id == victim.CharacterId).Select(row => row.Exp).FirstAsync());
        Assert.Equal(StartExp, exp);
        Assert.Empty(await _server.WithDbAsync(db => db.Set<DeathPenalty>().AsNoTracking().ToListAsync()));
        Assert.Empty(_firstClient.Received<GAME_CLIENT_DEATH_PENALTY_ADD>(PacketType.GameClientDeathPenaltyAdd));
    }

    [GameDataFact]
    public async Task The_blow_that_decides_a_duel_is_not_reflected_back_to_its_winner()
    {
        var zone = new Zone(93_004, SafeStage);
        var attacker = Enter(zone, _firstClient, 2);
        var victim = Enter(zone, _secondClient, 2);
        victim.MaxHp = 2;
        var reflect = Def(9_003, time: 600, effects: State(BuffEffectId.Reflect, 10_000));
        Put(_server.Get<BuffStateRegistry>().Holder(BuffRegistry.Player(victim.CharacterId)), reflect, now: DateTime.UtcNow);
        StartDuel(attacker, victim);

        var target = new _attack_target_info { Targettype = EntityTypes.User, Targetid = (ulong)victim.CharacterId };
        for (var i = 0; i < MaxTries && _server.Get<DuelRegistry>().InDuel(victim.CharacterId); i++)
        {
            await _firstClient.RunAsync<PlayerHitService>((hits, _) => hits.HitTargetsAsync(zone, Strike(attacker), [target]));
        }

        Assert.Equal(1, victim.Hp);
        Assert.Equal(2, attacker.Hp);
        AssertDuelWon(attacker, victim, _secondClient);
    }
}
