using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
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
/// Passives bound to one skill: the HaveBuffCheck passives of SKILL_SPECIAL_ABILITY (only while the caster carries the
/// buff), the skill's "on use" passives and the "This skill always hits" ability, which applies to that skill's attacks only.
/// </summary>
public sealed class SkillBoundPassiveTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Ghostly Flame: from level 5 its Asura-gated passive 660111 bashes a Cursed target.</summary>
    private const int GhostlyFlame = 6101;

    private const int Asura = 60001;

    /// <summary>Spinning Slash of the Warrior: "This skill always hits" from level 10.</summary>
    private const int AlwaysHittingSkill = 1601;

    private static readonly StatTableRegistry Tables = new(TestServer.Data);

    private static BuffPicture Carrying(int buffId) => BuffPicture.OfIds([buffId]);

    private static PlayerStrike Strike(int skillId, int skillLevel)
    {
        var stats = new CharacterStats(1, 50, new Dictionary<int, long> { [StatusId.PhysicalAttack] = 1000 }, 0);
        var session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance);
        var attacker = new PlayerEntity { Session = session, CharacterId = 1, ZoneUid = 0, Name = "Attacker" };

        return new PlayerStrike(
            attacker,
            skillId,
            SkillStep: 1,
            stats,
            FallbackAttack: 10,
            new SkillDamage(1.0, 0, 0, 0, true),
            [],
            skillLevel,
            BuffCaster.System,
            Blind: false);
    }

    [GameDataFact]
    public void Have_buff_check_passives_join_the_skill_only_while_the_caster_carries_the_buff()
    {
        var registry = new SkillPassiveRegistry(Tables);

        var asura = registry.SkillOnly(GhostlyFlame, 5, [], Carrying(Asura)).Select(passive => passive.PassiveId);
        var human = registry.SkillOnly(GhostlyFlame, 5, [], BuffPicture.Empty).Select(passive => passive.PassiveId);

        Assert.Contains(660111, asura);
        Assert.Contains(660112, asura);
        Assert.DoesNotContain(660111, human);
        Assert.Contains(660112, human);
    }

    [GameDataFact]
    public void On_use_passives_are_the_skill_family_four_rows_of_its_level()
    {
        var onUse = new SkillPassiveRegistry(Tables).OnUse(1101, 10).Select(passive => passive.PassiveId).ToList();

        Assert.Contains(611031, onUse);
        Assert.DoesNotContain(611036, onUse);
    }

    [GameDataFact]
    public void Always_hits_applies_from_the_level_whose_on_use_passive_says_so()
    {
        var registry = new SkillPassiveRegistry(Tables);

        Assert.True(registry.AlwaysHits(AlwaysHittingSkill, 10));
        Assert.False(registry.AlwaysHits(AlwaysHittingSkill, 8));
        Assert.False(registry.AlwaysHits(10010, 1));
    }

    [GameDataFact]
    public void An_always_hitting_skill_lands_a_roll_that_would_miss()
    {
        var constants = new CombatConstantsRegistry(TestServer.Data, new ServerConfig());
        var registry = new PlayerDamageRegistry(constants, new PassiveTriggerRegistry(), new SkillPassiveRegistry(Tables), Tables);
        var monster = TestMonsters.Entity(TestMonsters.Template(maxHp: 1_000_000) with { Dodge = 20_000 });

        var certain = registry.Resolve(Strike(AlwaysHittingSkill, 10), monster, null, Now, new FixedRandom(0.99, 0.99, 0.5));
        var plain = registry.Resolve(Strike(AlwaysHittingSkill, 8), monster, null, Now, new FixedRandom(0.99, 0.99, 0.5));

        Assert.True(certain.Roll.Hit);
        Assert.False(plain.Roll.Hit);
    }
}
