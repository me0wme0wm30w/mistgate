using Google.Protobuf;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Target selection of the monster FSM (<see cref="MonsterStateMachineRegistry"/>): struck / lost / acquired target events,
/// aggro on the nearest living player in sight and inside the activity region, then the range events against the target.
/// </summary>
internal static class MonsterTargeting
{
    private const float MaxSightRange = 1500;
    private const float DefaultSightRange = 1000;
    private const float MinActivityRegion = 1500;
    private const float MaxActivityRegion = 6000;
    private const float AttackRangeTolerance = 50;
    private const float LoseSightFactor = 1.5f;

    /// <summary>
    /// Struck / lost / acquired target events, then the range events against the target. Returns the target to act on.
    /// </summary>
    public static PlayerEntity? UpdateTarget(
        Zone zone,
        MonsterEntity monster,
        MonsterFsm fsm,
        DateTime now,
        List<(PacketType, IMessage)> outbox)
    {
        var template = monster.Template;
        var sight = template.ViewRange > 0 ? Math.Min(template.ViewRange, MaxSightRange) : DefaultSightRange;
        var region = Math.Clamp(template.ActivityRange, MinActivityRegion, MaxActivityRegion);

        var target = monster.TargetCharacterId > 0 ? zone.Players.GetValueOrDefault(monster.TargetCharacterId) : null;
        if (target is { Hp: <= 0 })
        {
            target = null;
        }

        if (monster.Struck)
        {
            monster.Struck = false;

            if (target is not null)
            {
                MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.Struck, now, outbox);
            }
        }

        if (target is null && monster.TargetCharacterId > 0)
        {
            LoseTarget(monster, fsm, now, outbox);
        }

        var canNotice = monster.Fsm is FsmState.Idle or FsmState.Patrol or FsmState.Sleep;
        if (target is null && canNotice && fsm.Handles(monster.Fsm, FsmEvent.InSight))
        {
            target = Acquire(zone, monster, sight, region);

            if (target is not null)
            {
                monster.TargetCharacterId = target.CharacterId;
                MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.InSight, now, outbox);
            }
        }

        if (target is not null)
        {
            target = ReactToRange(monster, fsm, target, sight, region, now, outbox);
        }

        return target;
    }

    private static void LoseTarget(MonsterEntity monster, MonsterFsm fsm, DateTime now, List<(PacketType, IMessage)> outbox)
    {
        monster.TargetCharacterId = 0;

        var handled = MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.TargetEmpty, now, outbox);
        if (!handled && monster.Fsm is FsmState.Battle or FsmState.Trace or FsmState.RunAway)
        {
            MonsterFsmTransitions.Enter(monster, FsmState.ComeBack, now, outbox);
        }
    }

    /// <summary>Aggro: the nearest living player in sight of the monster and inside its activity region.</summary>
    private static PlayerEntity? Acquire(Zone zone, MonsterEntity monster, float sight, float region)
    {
        PlayerEntity? nearest = null;
        var nearestDistance = float.MaxValue;

        foreach (var player in zone.Players.Values)
        {
            if (player.Hp <= 0)
            {
                continue;
            }

            var distance = PlanarMath.Dist(player.Position, monster.Position);
            if (distance > sight || PlanarMath.Dist(player.Position, monster.Home) > region)
            {
                continue;
            }

            if (nearest is null || distance < nearestDistance)
            {
                nearest = player;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>
    /// OutOfRegion / InAttackRange / OutOfAttackRange / OutOfSight. Returns null when the monster gave the target up.
    /// </summary>
    private static PlayerEntity? ReactToRange(
        MonsterEntity monster,
        MonsterFsm fsm,
        PlayerEntity target,
        float sight,
        float region,
        DateTime now,
        List<(PacketType, IMessage)> outbox)
    {
        var distance = PlanarMath.Dist(monster.Position, target.Position);
        var inAttackRange = distance <= monster.Template.AttackRange + AttackRangeTolerance;

        if (PlanarMath.Dist(monster.Position, monster.Home) > region)
        {
            if (!MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.OutOfRegion, now, outbox))
            {
                MonsterFsmTransitions.Enter(monster, FsmState.ComeBack, now, outbox);
            }
        }
        else if (inAttackRange && monster.Fsm is FsmState.Trace or FsmState.Idle or FsmState.Patrol)
        {
            MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.InAttackRange, now, outbox);
        }
        else if (!inAttackRange && monster.Fsm == FsmState.Battle)
        {
            MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.OutOfAttackRange, now, outbox);
        }
        else if (monster.Fsm == FsmState.Trace
                 && distance > sight * LoseSightFactor
                 && fsm.Handles(FsmState.Trace, FsmEvent.OutOfSight))
        {
            MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.OutOfSight, now, outbox);
        }

        var calmedDown = monster.Fsm is FsmState.ComeBack or FsmState.Idle or FsmState.Patrol or FsmState.Sleep;

        return calmedDown && monster.TargetCharacterId == 0 ? null : target;
    }
}
