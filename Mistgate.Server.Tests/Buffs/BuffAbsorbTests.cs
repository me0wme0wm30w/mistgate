using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.Buffs;
using Mistgate.Game.World;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>
/// Incoming damage through the victim's states (BuffAbsorbRegistry): immunities, Magic Shield with its 90 % cap,
/// Ricochet, Immortal and the one-shot Undying. The victim is a monster outside any zone, so nothing is sent.
/// </summary>
public sealed class BuffAbsorbTests
{
    private static readonly AoiKey Victim = BuffRegistry.Monster(5);

    private readonly BuffStateRegistry _state = new();

    private readonly BuffAbsorbRegistry _absorb;

    public BuffAbsorbTests()
    {
        var world = new WorldService(NullLogger<WorldService>.Instance, new ServiceCollection().BuildServiceProvider());
        _absorb = new BuffAbsorbRegistry(_state, new BuffBroadcastRegistry(world));
    }

    private void Give(BuffDef buffDef, int stacks = 1)
    {
        var holder = _state.Holder(Victim);
        Put(holder, buffDef);
        holder.Buffs[buffDef.Id].Stacks = stacks;
    }

    private long Absorb(long damage, int currentHp = 1_000_000) => _absorb.AbsorbDamage(Victim, damage, currentHp, out _);

    [Fact]
    public void Without_buffs_the_full_damage_goes_through()
    {
        Assert.Equal(700, Absorb(700));
    }

    [Theory]
    [InlineData(BuffEffectId.Invincible)]
    [InlineData(BuffEffectId.ImmuneDamage)]
    [InlineData(BuffEffectId.Sealed)]
    public void Invincible_damage_immune_and_sealed_take_no_damage(int state)
    {
        Give(Def(1, applyType: 2, effects: State(state)));

        Assert.Equal(0, Absorb(700));
    }

    [Fact]
    public void Magic_shield_cuts_its_value_in_ten_thousandths_times_stacks()
    {
        Give(Def(1, effects: State(BuffEffectId.DamageShield, 2000)), stacks: 2);

        Assert.Equal(600, Absorb(1000));
    }

    [Fact]
    public void Magic_shield_never_cuts_more_than_ninety_percent()
    {
        Give(Def(1, effects: State(BuffEffectId.DamageShield, 20_000)));

        Assert.Equal(100, Absorb(1000));
    }

    [Fact]
    public void Ricochet_reflects_a_share_of_the_damage_left_after_the_shield()
    {
        Give(Def(1, effects: State(BuffEffectId.DamageShield, 5000)));
        Give(Def(2, effects: State(BuffEffectId.Reflect, 1000)));

        var taken = _absorb.AbsorbDamage(Victim, 1000, 1_000_000, out var reflected);

        Assert.Equal(500, taken);
        Assert.Equal(50, reflected);
    }

    [Fact]
    public void Immortal_keeps_one_hp_and_stays()
    {
        Give(Def(1, effects: State(BuffEffectId.Immortal)));

        var first = Absorb(500, currentHp: 100);
        var second = Absorb(500, currentHp: 1);

        Assert.Equal(99, first);
        Assert.Equal(0, second);
        Assert.True(_state.Has(Victim, 1));
    }

    [Fact]
    public void Undying_saves_from_one_fatal_blow_and_is_used_up()
    {
        Give(Def(1, effects: State(BuffEffectId.Undying)));

        var saved = Absorb(500, currentHp: 100);
        var fatal = Absorb(500, currentHp: 99);

        Assert.Equal(99, saved);
        Assert.Equal(500, fatal);
        Assert.False(_state.Has(Victim, 1));
    }

    [Fact]
    public void Undying_is_not_used_up_by_a_blow_that_is_not_fatal()
    {
        Give(Def(1, effects: State(BuffEffectId.Undying)));

        var taken = Absorb(50, currentHp: 100);

        Assert.Equal(50, taken);
        Assert.True(_state.Has(Victim, 1));
    }

    [Fact]
    public void Fatal_blows_read_together_leave_an_immortal_player_at_one_hp()
    {
        var key = BuffRegistry.Player(5);
        Put(_state.Holder(key), Def(1, effects: State(BuffEffectId.Immortal)));
        var player = new PlayerEntity { Session = null!, CharacterId = 5, ZoneUid = 0, Name = "P", Hp = 2, MaxHp = 100 };

        var first = _absorb.AbsorbPlayerDamage(key, 50, player.Hp, out _, out var firstKeepsOneHp);
        var second = _absorb.AbsorbPlayerDamage(key, 50, player.Hp, out _, out var secondKeepsOneHp);
        player.TakeDamage(first, firstKeepsOneHp ? 1 : 0);
        player.TakeDamage(second, secondKeepsOneHp ? 1 : 0);

        Assert.Equal(1, player.Hp);
    }
}
