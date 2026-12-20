using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.Buffs;
using Mistgate.Game.World;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;
namespace Mistgate.Server.Tests.Buffs;

/// <summary>
/// Buff state queries (STATUS modifiers, 40xx state values), the change marks the tick loop works off, and removal by
/// id or on death. Entities are outside any zone, so no packet is sent.
/// </summary>
public sealed class BuffStateTests
{
    private const long CharacterId = 77;

    private static readonly AoiKey Player = BuffRegistry.Player(CharacterId);
    private static readonly AoiKey Monster = BuffRegistry.Monster(9);

    private readonly BuffStateRegistry _state = new();

    private readonly BuffDetachRegistry _detach;

    public BuffStateTests()
    {
        var world = new WorldService(NullLogger<WorldService>.Instance, new ServiceCollection().BuildServiceProvider());
        _detach = new BuffDetachRegistry(_state, new BuffBroadcastRegistry(world));
    }

    private static BuffEffect Status(int statusId, long value) => new(BuffIndexType.Status, statusId, value, 0, 0, 0);

    private ActiveBuff Give(AoiKey key, BuffDef buffDef)
    {
        return Put(_state.Holder(key), buffDef).Buff!;
    }

    [Fact]
    public void Stat_modifiers_sum_over_buffs_and_stacks()
    {
        Give(Player, Def(1, effects: Status(20, 100))).Stacks = 3;
        Give(Player, Def(2, effects: Status(20, 50)));

        var stats = _state.StatsOf(Player);

        Assert.Equal(350, stats[20]);
    }

    [Fact]
    public void State_values_sum_only_that_state()
    {
        Give(Monster, Def(1, effects: State(BuffEffectId.DamageShield, 1000)));
        Give(Monster, Def(2, effects: State(BuffEffectId.DamageShield, 500)));
        Give(Monster, Def(3, effects: State(BuffEffectId.Reflect, 9000)));

        Assert.Equal(1500, _state.StateValue(Monster, BuffEffectId.DamageShield));
        Assert.True(_state.HasState(Monster, BuffEffectId.Reflect, BuffEffectId.Taunt));
        Assert.False(_state.HasState(Monster, BuffEffectId.Taunt));
    }

    [Fact]
    public void An_entity_without_buffs_has_no_stats_or_states()
    {
        Assert.Empty(_state.StatsOf(Player));
        Assert.Equal(0, _state.StateValue(Player, BuffEffectId.DamageShield));
        Assert.Empty(_state.List(Player));
    }

    [Fact]
    public void A_players_lost_stat_buff_marks_its_stats_for_a_refresh()
    {
        var gone = Give(Player, Def(1, effects: Status(20, 100)));

        _state.MarkChanged(Player, gone);

        Assert.Equal([CharacterId], _state.StatsDirty());
        Assert.Empty(_state.PersistDirty());
    }

    [Fact]
    public void A_players_lost_logout_surviving_buff_marks_its_saved_buffs()
    {
        var gone = Give(Player, Def(1, effects: State(BuffEffectId.Stealth)) with { KeepOnLogout = true });

        _state.MarkChanged(Player, gone);

        Assert.Empty(_state.StatsDirty());
        Assert.Equal([CharacterId], _state.PersistDirty());
    }

    [Fact]
    public void A_monsters_lost_buff_marks_nothing()
    {
        var gone = Give(Monster, Def(1, effects: Status(20, 100)) with { KeepOnLogout = true });

        _state.MarkChanged(Monster, gone);

        Assert.Empty(_state.StatsDirty());
        Assert.Empty(_state.PersistDirty());
    }

    [Fact]
    public async Task Detaching_an_active_buff_removes_it_and_marks_the_change()
    {
        Give(Player, Def(1, effects: Status(20, 100)));

        var detached = await _detach.DetachAsync(Player, 1);

        Assert.True(detached);
        Assert.False(_state.Has(Player, 1));
        Assert.Equal([CharacterId], _state.StatsDirty());
    }

    [Fact]
    public async Task Detaching_a_buff_that_is_not_active_reports_false()
    {
        Give(Player, Def(1));

        Assert.False(await _detach.DetachAsync(Player, 2));
        Assert.False(await _detach.DetachAsync(Monster, 1));
    }

    [Fact]
    public async Task A_dead_monster_loses_every_buff_even_those_kept_on_death()
    {
        Give(Monster, Def(1) with { KeepOnDie = true });

        await _detach.OnDiedAsync(Monster);

        Assert.False(_state.TryGet(Monster, out _));
    }

    [Fact]
    public async Task Death_clears_crowd_control()
    {
        _state.Disable(Player, TimeSpan.FromMinutes(5));

        await _detach.OnDiedAsync(Player);

        Assert.False(_state.IsDisabled(Player));
    }
}
