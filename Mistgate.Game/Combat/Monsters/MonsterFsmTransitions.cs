using Google.Protobuf;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// MONSTER_FSM transitions of one monster: entering a state sets its client state and destination and sends SYNCNPC.
/// The caller holds the monster lock.
/// </summary>
internal static class MonsterFsmTransitions
{
    private const int RunAwaySeconds = 3;

    /// <summary>Apply a table transition. Returns false when the FSM has none for this event in the current state.</summary>
    public static bool Fire(
        MonsterEntity monster,
        MonsterFsm fsm,
        FsmEvent fsmEvent,
        DateTime now,
        List<(PacketType, IMessage)> outbox)
    {
        if (fsm.Next(monster.Fsm, fsmEvent) is not { } next)
        {
            return false;
        }

        Enter(monster, next, now, outbox);

        return true;
    }

    public static void Enter(MonsterEntity monster, FsmState next, DateTime now, List<(PacketType, IMessage)> outbox)
    {
        if (monster.Fsm == next)
        {
            return;
        }

        if (monster.Fsm == FsmState.Sleep && next != FsmState.Dead)
        {
            // waking up plays the client's AWAKE state first
            monster.State = MonsterActionState.Awake;
            Sync(monster, now, outbox);
        }

        monster.Fsm = next;
        monster.State = MonsterStateMachineRegistry.WireState(next);

        switch (next)
        {
            case FsmState.ComeBack:
                monster.TargetCharacterId = 0;
                monster.StrikeAt = null;
                monster.Destination = monster.Home.Clone();
                monster.Degree = PlanarMath.Yaw(monster.Position, monster.Home);
                break;
            case FsmState.RunAway:
                monster.StateUntil = now.AddSeconds(RunAwaySeconds);
                // the flee step syncs MOVE with the flee point at once
                monster.LastSyncAt = DateTime.MinValue;
                return;
            case FsmState.Trace or FsmState.Sleep or FsmState.Dead:
                break;
            default:
                // idle / battle: stand (ATTACK_NPC drives the attack animation)
                monster.Destination = monster.Position.Clone();
                break;
        }

        Sync(monster, now, outbox);
    }

    public static void Sync(MonsterEntity monster, DateTime now, List<(PacketType, IMessage)> outbox)
    {
        monster.LastSyncAt = now;
        monster.LastSyncDest = monster.Destination.Clone();
        outbox.Add((PacketType.GameClientSyncnpc, monster.ToSync()));
    }
}
