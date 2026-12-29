using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// PlayerDamageRegistry.Resolve: blind attackers, the damage roll, then the on-attack target-HP procs on a hit.
/// </summary>
public sealed class PlayerDamageResolveTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Target HP at most 40 %, always fires, 55 s cooldown, +30 % DMG.</summary>
    private static readonly ConditionalPassive LowHpProc = new(209001, 1, 1, 17, 40, 0, 100, 55, 0, [(21, 3000)]);

    private static PlayerDamageRegistry Registry()
    {
        var tables = new StatTableRegistry(TestServer.Data);

        return new PlayerDamageRegistry(
            new CombatConstantsRegistry(TestServer.Data, new ServerConfig()),
            new PassiveTriggerRegistry(),
            new SkillPassiveRegistry(tables),
            tables);
    }

    private static PlayerStrike Strike(bool blind = false)
    {
        var stats = new CharacterStats(1, 50, new Dictionary<int, long> { [StatusId.PhysicalAttack] = 1000 }, 0)
        {
            ConditionalPassives = [LowHpProc],
        };
        var key = new PacketCipherKey(new byte[16]);
        var session = new Session(new MemoryStream(), "Test", "test", key, NullLogger.Instance);
        var attacker = new PlayerEntity { Session = session, CharacterId = 1, ZoneUid = 0, Name = "Attacker" };

        return new PlayerStrike(
            attacker,
            SkillId: 0,
            SkillStep: 0,
            stats,
            FallbackAttack: 10,
            new SkillDamage(1.0, 0, 0, 0, false),
            Effects: [],
            SkillLevel: 1,
            BuffCaster.System,
            blind);
    }

    private static MonsterEntity MonsterAt(int hp)
    {
        var monster = TestMonsters.Entity(TestMonsters.Template(maxHp: 1000));
        monster.Hp = hp;

        return monster;
    }

    [GameDataFact]
    public void A_blind_attacker_always_misses()
    {
        var hit = Registry().Resolve(Strike(blind: true), MonsterAt(1000), null, Now, new FixedRandom(0.0));

        Assert.False(hit.Roll.Hit);
        Assert.Equal(0, hit.Roll.Damage);
        Assert.Empty(hit.Procs);
    }

    [GameDataFact]
    public void A_proc_that_fires_adds_its_damage_bonus_to_the_hit()
    {
        var hit = Registry().Resolve(Strike(), MonsterAt(300), null, Now, new FixedRandom(0.5, 0.99, 0.5));

        Assert.Single(hit.Procs);
        Assert.Equal(1300, hit.Roll.Damage);
    }

    [GameDataFact]
    public void A_proc_whose_hp_threshold_is_not_met_leaves_the_hit_alone()
    {
        var hit = Registry().Resolve(Strike(), MonsterAt(900), null, Now, new FixedRandom(0.5, 0.99, 0.5));

        Assert.Empty(hit.Procs);
        Assert.Equal(1000, hit.Roll.Damage);
    }

    [GameDataFact]
    public void A_miss_neither_fires_a_proc_nor_starts_its_cooldown()
    {
        var registry = Registry();
        var strike = Strike();

        var miss = registry.Resolve(strike, MonsterAt(300), null, Now, new FixedRandom(0.99));
        var nextHit = registry.Resolve(strike, MonsterAt(300), null, Now, new FixedRandom(0.5, 0.99, 0.5));

        Assert.Empty(miss.Procs);
        Assert.Single(nextHit.Procs);
    }
}
