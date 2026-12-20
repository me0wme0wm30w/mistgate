using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// APPEAR_NPC / SYNCNPC as the client reads them: EFSM_TYPE states, SYNCNPC type 0, absolute move speed.
/// </summary>
public sealed class MonsterWireTests
{
    [Fact]
    public void SyncNpc_type_is_zero_and_appear_type_is_monster()
    {
        var monster = TestMonsters.Entity();

        Assert.Equal(0, monster.ToSync().Type);
        Assert.Equal(EntityTypes.Monster, monster.ToAppear(created: false).Type);
    }

    [Theory]
    [InlineData(FsmState.Idle, MonsterActionState.Idle, 2)]
    [InlineData(FsmState.Patrol, MonsterActionState.Idle, 2)]
    [InlineData(FsmState.Battle, MonsterActionState.Idle, 2)]
    [InlineData(FsmState.Trace, MonsterActionState.Trace, 7)]
    [InlineData(FsmState.RunAway, MonsterActionState.Move, 4)]
    [InlineData(FsmState.ComeBack, MonsterActionState.ComeBack, 25)]
    [InlineData(FsmState.Sleep, MonsterActionState.Sleep, 22)]
    [InlineData(FsmState.Dead, MonsterActionState.Die, 6)]
    public void Fsm_states_map_to_EFSM_TYPE(FsmState fsm, MonsterActionState wire, int value)
    {
        Assert.Equal(wire, MonsterStateMachineRegistry.WireState(fsm));
        Assert.Equal(value, (int)wire);
    }

    [Fact]
    public void Efsm_values_match_the_client_enum()
    {
        Assert.Equal(3, (int)MonsterActionState.Walk);
        Assert.Equal(16, (int)MonsterActionState.Stun);
        Assert.Equal(23, (int)MonsterActionState.Awake);
        Assert.Equal(31, (int)MonsterActionState.Fear);
    }

    [Theory]
    [InlineData(MonsterActionState.Walk, 120)]
    [InlineData(MonsterActionState.Trace, 400)]
    [InlineData(MonsterActionState.Move, 400)]
    [InlineData(MonsterActionState.ComeBack, 400)]
    [InlineData(MonsterActionState.Idle, 400)]
    public void Move_speed_is_walk_or_run_speed_in_cm_per_second(MonsterActionState state, int expected)
    {
        var monster = TestMonsters.Entity(TestMonsters.Template(walk: 120, run: 400));

        monster.State = state;

        Assert.Equal(expected, monster.ToAppear(created: false).MoveSpeed);
        Assert.Equal(expected, MonsterEntity.WireMoveSpeed(state, monster.Template));
    }
}
