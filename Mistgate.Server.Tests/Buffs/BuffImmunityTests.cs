using Mistgate.Game.Buffs;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>ApplyType blockers and attach-time states.</summary>
public sealed class BuffImmunityTests
{
    private static readonly BuffDef Buff = Def(100, applyType: 0);
    private static readonly BuffDef Debuff = Def(101, applyType: 1);
    private static readonly BuffDef Fixed = Def(102, applyType: 2);

    private static BuffHolder With(params BuffDef[] defs)
    {
        var holder = new BuffHolder();
        foreach (var buffDef in defs)
        {
            Assert.Equal(BuffAttachOutcome.Attached, Put(holder, buffDef).Outcome);
        }

        return holder;
    }

    [Theory]
    [InlineData(BuffEffectId.ImmuneDebuff)]
    [InlineData(BuffEffectId.Invincible)]
    public void States4002And4003BlockDebuffsOnly(int immunity)
    {
        var holder = With(Def(1, applyType: 2, effects: State(immunity)));

        Assert.Equal(BuffAttachOutcome.Refused, Put(holder, Debuff).Outcome);
        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, Buff).Outcome);
        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, Fixed).Outcome);
    }

    [Fact]
    public void State4005DoesNotBlockDebuffs()
    {
        var holder = With(Def(1, applyType: 2, effects: State(BuffEffectId.ImmuneDamage)));

        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, Debuff).Outcome);
    }

    [Fact]
    public void Gaining4002CleansesDebuffsButNotBuffsOrApplyType2()
    {
        var holder = With(Buff, Debuff, Fixed);
        var removed = new List<ActiveBuff>();
        var immunity = Def(1, applyType: 0, effects: State(BuffEffectId.ImmuneDebuff));

        var result = Put(holder, immunity, removed: removed);

        Assert.Equal(BuffAttachOutcome.Attached, result.Outcome);
        Assert.Equal([Debuff.Id], removed.Select(buff => buff.Id));
        Assert.True(holder.Buffs.ContainsKey(Buff.Id));
        Assert.True(holder.Buffs.ContainsKey(Fixed.Id));
    }

    [Fact]
    public void Active4036BlocksNewBuffsAndDispelsOnlyApplyType0()
    {
        var holder = With(Buff, Debuff, Fixed);
        var removed = new List<ActiveBuff>();

        Put(holder, Def(1, applyType: 2, effects: State(BuffEffectId.Dispel)), removed: removed);

        Assert.Equal([Buff.Id], removed.Select(buff => buff.Id));
        Assert.True(holder.Buffs.ContainsKey(Debuff.Id) && holder.Buffs.ContainsKey(Fixed.Id));

        Assert.Equal(BuffAttachOutcome.Refused, Put(holder, Def(200, applyType: 0)).Outcome);
        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, Def(201, applyType: 1)).Outcome);
        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, Def(202, applyType: 2)).Outcome);
    }

    [Fact]
    public void State4032BlocksItsBuffIdForAnyApplyType()
    {
        var holder = With(Def(1, applyType: 0, effects: State(BuffEffectId.BlockBuff, Fixed.Id)));

        Assert.Equal(BuffAttachOutcome.Refused, Put(holder, Fixed).Outcome);
        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, Buff).Outcome);
    }

    [Fact]
    public void State4043BlocksBuffsCarryingThatEffect()
    {
        var holder = With(Def(1, applyType: 2, effects: State(BuffEffectId.BlockEffect, BuffEffectId.Invincible)));
        var invincible = Def(300, applyType: 2, effects: State(BuffEffectId.Invincible));
        var superArmor = Def(301, applyType: 0, effects: State(BuffEffectId.SuperArmor));

        Assert.Equal(BuffAttachOutcome.Refused, Put(holder, invincible).Outcome);
        Assert.Equal(BuffAttachOutcome.Attached, Put(holder, superArmor).Outcome);
    }

    [Fact]
    public void DetachBuffIdRemovesTheListedBuffs()
    {
        var holder = With(Buff);
        var removed = new List<ActiveBuff>();

        Put(holder, Def(1, detach: [Buff.Id]), removed: removed);

        Assert.Equal([Buff.Id], removed.Select(buff => buff.Id));
    }
}
