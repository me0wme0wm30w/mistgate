
namespace Mistgate.Game.Combat.Monsters;

/// <summary>Monster FSM states, as named by MONSTER_FSM columns (OnSleep ... OnEventMsg).</summary>
public enum FsmState
{
    Sleep,
    Idle,
    Patrol,
    Battle,
    Trace,
    RunAway,
    ComeBack,
    Action,
    Dead,
}
