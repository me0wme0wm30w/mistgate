using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>Triggered passives that only react to characters: on attack character (27), on hit by character (110 / 109), reflect.</summary>
public sealed class PvpPassiveTests
{
    private static readonly AttackTrigger MonsterHit = new(false, false, 1000, 1000, 100, []);

    private static readonly DefenseTrigger Struck = new(true, false, 100, 900, 1000);

    private static ConditionalPassive Passive(PassiveCondition condition, int value1 = 0, params (int Type, long Value)[] abilities) =>
        new(1, 1, 1, (int)condition, value1, 0, 100, 0, 0, abilities);

    [Fact]
    public void Character_and_monster_attack_passives_split_by_target_kind()
    {
        var onCharacter = Passive(PassiveCondition.OnAttackCharacter);
        var onMonster = Passive(PassiveCondition.OnAttackMonster);
        var characterHit = MonsterHit with { TargetIsCharacter = true };

        Assert.True(PassiveProcs.MatchesAttack(onCharacter, characterHit));
        Assert.False(PassiveProcs.MatchesAttack(onCharacter, MonsterHit));
        Assert.True(PassiveProcs.MatchesAttack(onMonster, MonsterHit));
        Assert.False(PassiveProcs.MatchesAttack(onMonster, characterHit));
    }

    [Fact]
    public void Hit_by_character_passives_ignore_monsters_and_the_buff_variant_needs_its_buff()
    {
        var byCharacter = Passive(PassiveCondition.OnHitByCharacter);
        var withShield = Passive(PassiveCondition.OnHitByCharacterWithBuff, 24012);
        var characterHit = Struck with { ByCharacter = true };

        Assert.False(PassiveProcs.MatchesDefense(byCharacter, Struck));
        Assert.True(PassiveProcs.MatchesDefense(byCharacter, characterHit));
        Assert.False(PassiveProcs.MatchesDefense(withShield, characterHit));
        Assert.True(PassiveProcs.MatchesDefense(withShield, characterHit with { OwnBuffIds = [24012] }));
        Assert.False(PassiveProcs.MatchesDefense(byCharacter, characterHit with { Hit = false }));
    }

    [Fact]
    public void Reflect_ability_sends_back_its_share_of_the_damage()
    {
        var reflect = Passive(PassiveCondition.OnHitByCharacter, 0, (PassiveProcs.ReflectAbility, 20000));

        Assert.Equal(2.0, PassiveProcs.Reflect([reflect]));
        Assert.Equal(0.0, PassiveProcs.Reflect([Passive(PassiveCondition.OnHitByCharacter)]));
    }
}
