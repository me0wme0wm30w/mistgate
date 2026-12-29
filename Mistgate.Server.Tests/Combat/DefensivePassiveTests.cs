using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Passives of a player struck by a monster (PlayerDefenseRegistry) and what fired passives do (PassiveEffectRegistry):
/// fatal-damage protection, hit / evade triggers with their cooldown, buffs on the owner or the monster, life steal.
/// </summary>
public sealed class DefensivePassiveTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>"Does not die after taking fatal DMG" (204021): 90 s cooldown, Immortal buff 704003 on the owner.</summary>
    private static readonly ConditionalPassive FatalGuard =
        new(204021, 1, 2, (int)PassiveCondition.OnFatalDamage, 0, 0, 100, 90, 704003, []) { BuffTargetType = 2 };

    /// <summary>"Upon evading an enemy's attack, +100 ATK for 5 s" (1100004): 20 s cooldown.</summary>
    private static readonly ConditionalPassive OnEvade =
        new(1100004, 1, 2, (int)PassiveCondition.OnEvade, 0, 0, 100, 20, 10008010, []) { BuffTargetType = 2 };

    /// <summary>"Upon a CRIT Hit, +CRIT EVA for 5 s" (706003): 60 s cooldown.</summary>
    private static readonly ConditionalPassive OnCritHit =
        new(706003, 1, 2, (int)PassiveCondition.OnCritHit, 0, 0, 100, 60, 801003, []) { BuffTargetType = 2 };

    private static PlayerEntity Player(int hp = 1000)
    {
        var session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance);

        return new PlayerEntity { Session = session, CharacterId = 7, ZoneUid = 0, Name = "Victim", Hp = hp, MaxHp = 1000 };
    }

    private static void GivePassives(TestServer server, params ConditionalPassive[] passives)
    {
        var stats = new CharacterStats(1, 50, new Dictionary<int, long>(), 0) { ConditionalPassives = passives };
        server.Get<PlayerCombatProfileRegistry>().SetProfile(7, stats);
    }

    [GameDataFact]
    public async Task A_fatal_damage_passive_leaves_one_hp_then_cools_down()
    {
        await using var server = await TestServer.StartAsync();
        GivePassives(server, FatalGuard);
        var defense = server.Get<PlayerDefenseRegistry>();
        var victim = Player(hp: 300);

        var fired = new List<ConditionalPassive>();
        var saved = defense.SurviveFatal(victim, 500, Now, new FixedRandom(0.5), fired);
        var later = defense.SurviveFatal(victim, 500, Now.AddSeconds(10), new FixedRandom(0.5), []);

        Assert.Equal(299, saved);
        Assert.Single(fired);
        Assert.Equal(500, later);
    }

    [GameDataFact]
    public async Task A_survivable_hit_does_not_use_the_fatal_damage_passive()
    {
        await using var server = await TestServer.StartAsync();
        GivePassives(server, FatalGuard);
        var fired = new List<ConditionalPassive>();

        var damage = server.Get<PlayerDefenseRegistry>().SurviveFatal(Player(hp: 300), 299, Now, new FixedRandom(0.5), fired);

        Assert.Equal(299, damage);
        Assert.Empty(fired);
    }

    [GameDataFact]
    public async Task Evade_and_crit_hit_passives_follow_the_monster_roll()
    {
        await using var server = await TestServer.StartAsync();
        GivePassives(server, OnEvade, OnCritHit);
        var defense = server.Get<PlayerDefenseRegistry>();
        var victim = Player();

        var evaded = defense.OnStruck(victim, DamageRoll.Miss, 0, Now, new FixedRandom(0.5));
        var crit = defense.OnStruck(victim, new DamageRoll(100, true, true), 100, Now, new FixedRandom(0.5));
        var evadedAgain = defense.OnStruck(victim, DamageRoll.Miss, 0, Now.AddSeconds(5), new FixedRandom(0.5));

        Assert.Equal([1100004], evaded.Select(passive => passive.PassiveId));
        Assert.Equal([706003], crit.Select(passive => passive.PassiveId));
        Assert.Empty(evadedAgain);
    }

    [GameDataFact]
    public async Task Fired_passives_attach_their_buffs_on_the_side_buff_target_type_names()
    {
        await using var server = await TestServer.StartAsync();
        var buffs = server.Get<BuffRegistry>();
        var owner = Player();
        var monster = TestMonsters.Entity(TestMonsters.Template());
        monster.Hp = monster.MaxHp;

        // 801005 is an owner buff (All ATK DMG Boost); 17001 an unconditional PHYS DEF cut on the target.
        var selfBuff = new ConditionalPassive(706005, 1, 1, 20, 0, 0, 100, 60, 801005, []) { BuffTargetType = 2 };
        var targetBuff = new ConditionalPassive(610257, 1, 1, 20, 0, 0, 100, 0, 17001, []) { BuffTargetType = 1 };

        await server.Get<PassiveEffectRegistry>().ApplyAsync(owner, monster, [selfBuff, targetBuff]);

        Assert.True(buffs.Has(BuffRegistry.Player(owner.CharacterId), 801005));
        Assert.True(buffs.Has(BuffRegistry.Monster(monster.Uid), 17001));
        Assert.False(buffs.Has(BuffRegistry.Player(owner.CharacterId), 17001));
    }

    [GameDataFact]
    public async Task A_life_steal_passive_heals_its_share_of_the_damage_dealt()
    {
        await using var server = await TestServer.StartAsync();
        var owner = Player(hp: 100);
        var monster = TestMonsters.Entity(TestMonsters.Template());
        var bashHeal = new ConditionalPassive(210221, 1, 13, 228, 0, 0, 100, 90, 0, [(29, 5000)]);

        await server.Get<PassiveEffectRegistry>().ApplyAsync(owner, monster, [bashHeal], 400);

        Assert.Equal(300, owner.Hp);
    }
}
