using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Casting conditions without a tooltip of their own, read from the skill-level tooltips of the skills that list them:
/// target index, back attack, crowd control on the target, monster grade, buff categories, buff pairs and buff stacks,
/// the owner's own buffs, and the "on use" family. The rows named here are real SKILL_PASSIVE rows.
/// </summary>
public sealed class InferredConditionTests
{
    private static readonly AttackTrigger Hit = new(false, false, 1000, 1000, 100, []);

    private static ConditionalPassive Passive(PassiveCondition condition, int value1 = 0, int value2 = 0) =>
        new(1, 1, 1, (int)condition, value1, value2, 100, 0, 0, []);

    private static BuffPicture Buffs(params (int Id, int Stacks)[] buffs) =>
        new(buffs.ToDictionary(buff => buff.Id, buff => buff.Stacks), new HashSet<int>());

    private static BuffPicture Categories(params int[] categories) => new(new Dictionary<int, int>(), categories.ToHashSet());

    private static ConditionalPassive Row(int passiveId)
    {
        var row = new StatTableRegistry(TestServer.Data).PassiveRow(passiveId)!;

        return PassiveRows.Triggered(row, passiveId, 1);
    }

    [Fact]
    public void The_nth_target_passive_fires_on_that_target_only()
    {
        var third = Passive(PassiveCondition.OnAttackNthTarget, 3);

        Assert.True(PassiveProcs.MatchesAttack(third, Hit with { TargetIndex = 3 }));
        Assert.False(PassiveProcs.MatchesAttack(third, Hit with { TargetIndex = 1 }));
        Assert.False(PassiveProcs.MatchesAttack(third, Hit));
    }

    [GameDataFact]
    public void The_back_attack_passive_needs_the_attacker_behind_the_target()
    {
        var back = Row(641053);

        Assert.Equal(PassiveCondition.OnBackAttack, back.Condition);
        Assert.True(PassiveProcs.MatchesAttack(back, Hit with { FromBehind = true }));
        Assert.False(PassiveProcs.MatchesAttack(back, Hit));

        // a target facing +X (0 degrees): an attacker at -X stands behind it, one at +X in front
        Assert.True(AttackConditions.IsBehind(0, 0, 0, -100, 0));
        Assert.False(AttackConditions.IsBehind(0, 0, 0, 100, 0));
        Assert.True(AttackConditions.IsBehind(0, 0, 90, 0, -100));
    }

    [GameDataFact]
    public void The_controlled_target_passive_needs_its_crowd_control_type()
    {
        var whenStunned = Row(610923);

        Assert.Equal(2, whenStunned.ConditionValue1);
        Assert.True(PassiveProcs.MatchesAttack(whenStunned, Hit with { TargetControl = 2 }));
        Assert.False(PassiveProcs.MatchesAttack(whenStunned, Hit with { TargetControl = 6 }));
        Assert.False(PassiveProcs.MatchesAttack(whenStunned, Hit));
    }

    [GameDataFact]
    public void Boss_and_monster_passives_split_by_monster_grade()
    {
        var onBosses = Row(620344);
        var onMonsters = Row(620345);

        Assert.True(PassiveProcs.MatchesAttack(onBosses, Hit with { TargetGrade = 4 }));
        Assert.False(PassiveProcs.MatchesAttack(onBosses, Hit with { TargetGrade = 3 }));
        Assert.True(PassiveProcs.MatchesAttack(onMonsters, Hit with { TargetGrade = 3 }));
        Assert.False(PassiveProcs.MatchesAttack(onMonsters, Hit with { TargetGrade = 4 }));
        Assert.False(PassiveProcs.MatchesAttack(onMonsters, Hit with { TargetIsCharacter = true }));
    }

    [GameDataFact]
    public void The_buff_category_passive_reads_the_target_buff_categories()
    {
        var onBlinded = Row(204030);

        Assert.Equal(PassiveCondition.OnAttackTargetBuffCategory, onBlinded.Condition);
        Assert.True(PassiveProcs.MatchesAttack(onBlinded, Hit with { TargetBuffs = Categories(4) }));
        Assert.False(PassiveProcs.MatchesAttack(onBlinded, Hit with { TargetBuffs = Categories(3) }));
    }

    [Fact]
    public void Either_buff_passives_bash_and_both_buff_passives_need_the_pair()
    {
        var either = Passive(PassiveCondition.OnAttackTargetEitherBuff, 10020, 20020);
        var both = Passive(PassiveCondition.OnAttackTargetBothBuffs, 30514, 30515);

        Assert.True(PassiveProcs.IsTargetBuff(either));
        Assert.True(AttackConditions.BashBuffPresent(either, Buffs((20020, 1))));
        Assert.False(AttackConditions.BashBuffPresent(either, Buffs((30010, 1))));
        Assert.False(PassiveProcs.MatchesAttack(both, Hit with { TargetBuffs = Buffs((30514, 1)) }));
        Assert.True(PassiveProcs.MatchesAttack(both, Hit with { TargetBuffs = Buffs((30514, 1), (30515, 1)) }));
    }

    [Fact]
    public void Stack_passives_count_at_least_or_exactly()
    {
        var atLeastTwo = Passive(PassiveCondition.OnAttackTargetStacksAtLeast, 20020, 2);
        var exactlyTwo = Passive(PassiveCondition.OnAttackTargetStacks, 20020, 2);
        var characterTwo = Passive(PassiveCondition.OnAttackCharacterStacks, 20020, 2);
        var threeStacks = Hit with { TargetBuffs = Buffs((20020, 3)) };
        var twoStacks = Hit with { TargetBuffs = Buffs((20020, 2)) };

        Assert.True(PassiveProcs.MatchesAttack(atLeastTwo, threeStacks));
        Assert.False(PassiveProcs.MatchesAttack(atLeastTwo, Hit with { TargetBuffs = Buffs((20020, 1)) }));
        Assert.False(PassiveProcs.MatchesAttack(exactlyTwo, threeStacks));
        Assert.True(PassiveProcs.MatchesAttack(exactlyTwo, twoStacks));
        Assert.False(PassiveProcs.MatchesAttack(characterTwo, twoStacks));
        Assert.True(PassiveProcs.MatchesAttack(characterTwo, twoStacks with { TargetIsCharacter = true }));
    }

    [GameDataFact]
    public void Own_buff_passives_read_the_attacker_buffs()
    {
        var whileSilenced = Row(611036);
        var fifthStack = Passive(PassiveCondition.OnAttackWithOwnStacks, 60107, 5);

        Assert.True(PassiveProcs.MatchesAttack(whileSilenced, Hit with { OwnBuffs = Categories(3) }));
        Assert.False(PassiveProcs.MatchesAttack(whileSilenced, Hit));
        Assert.True(PassiveProcs.MatchesAttack(fifthStack, Hit with { OwnBuffs = Buffs((60107, 5)) }));
        Assert.False(PassiveProcs.MatchesAttack(fifthStack, Hit with { OwnBuffs = Buffs((60107, 4)) }));
    }

    [GameDataFact]
    public void Damage_dealt_passives_steal_life_on_every_hit()
    {
        var drain = Row(651101);

        Assert.True(PassiveProcs.MatchesAttack(drain, Hit));
        Assert.Equal(1.0, PassiveProcs.LifeSteal([drain]));
    }

    [GameDataFact]
    public void Character_kills_join_the_kill_family_and_death_delay_stays_unhandled()
    {
        Assert.True(PassiveProcs.IsCharacterKill(Row(151129)));
        Assert.False(PassiveProcs.IsKill(Row(151129)));
        Assert.False(PassiveProcs.IsFatalDamage(Row(131226)));
    }

    [GameDataFact]
    public void On_use_passives_follow_ultimates_crowd_control_and_own_buffs()
    {
        var plain = new SkillUseTrigger(false, 0, BuffPicture.Empty);
        var whenStunned = Row(611225);
        var inFullBlood = Row(661211);
        var onUltimate = Passive(PassiveCondition.OnUltimate);

        Assert.True(SkillUseConditions.IsSkillUse(Row(611031)));
        Assert.True(SkillUseConditions.Matches(Row(611031), plain));
        Assert.False(SkillUseConditions.Matches(whenStunned, plain));
        Assert.True(SkillUseConditions.Matches(whenStunned, plain with { OwnControl = 2 }));
        Assert.False(SkillUseConditions.Matches(inFullBlood, plain));
        Assert.True(SkillUseConditions.Matches(inFullBlood, plain with { OwnBuffs = Buffs((60030, 1)) }));
        Assert.False(SkillUseConditions.Matches(onUltimate, plain));
        Assert.True(SkillUseConditions.Matches(onUltimate, plain with { Ultimate = true }));
        Assert.Equal(0.1, SkillUseConditions.Heal([Row(610725)]), 6);
    }
}
