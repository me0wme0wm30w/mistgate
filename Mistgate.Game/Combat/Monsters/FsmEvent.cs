
namespace Mistgate.Game.Combat.Monsters;

/// <summary>Monster FSM events used in MONSTER_FSM transitions ("EventTarget / &lt;event&gt; / &lt;state&gt;").</summary>
public enum FsmEvent
{
    Struck,
    InSight,
    OutOfSight,
    InAttackRange,
    OutOfAttackRange,
    OutOfRegion,
    TargetEmpty,
    ArriveRegion,
    EndRunAway,
}
