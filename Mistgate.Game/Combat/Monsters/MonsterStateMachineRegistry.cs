using Google.Protobuf;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// One step of a monster's MONSTER_FSM (<see cref="MonsterFsm"/>): Idle/Patrol roam near home, InSight/Struck -> Trace,
/// InAttackRange -> Battle, OutOfRegion/TargetEmpty -> ComeBack, ArriveRegion -> Idle. Target selection (aggro) picks the nearest
/// living player in sight and inside the activity region. The caller holds the monster lock; packets go to the outbox.
/// </summary>
public sealed class MonsterStateMachineRegistry(MonsterFsmRegistry fsms, MonsterMovementRegistry movement)
{
    private const float MinRoamRadius = 250;
    private const float MaxRoamRadius = 600;
    private const float RoamArrivalDistance = 20;
    private const float HomeArrivalDistance = 30;
    private const float TraceResyncDistance = 150;
    private const float TraceStopFactor = 0.8f;
    private const float ComeBackSpeedFactor = 1.5f;
    private const int BlockedRoamRetrySeconds = 3;
    private static readonly TimeSpan MoveSyncInterval = TimeSpan.FromSeconds(1);

    public void StepFsm(
        Zone zone,
        MonsterEntity monster,
        DateTime now,
        float deltaSeconds,
        List<(PacketType, IMessage)> outbox)
    {
        var fsm = fsms.For(monster.Template.FsmIndex);
        var target = MonsterTargeting.UpdateTarget(zone, monster, fsm, now, outbox);

        switch (monster.Fsm)
        {
            case FsmState.Idle or FsmState.Patrol:
                StepRoam(zone, monster, now, deltaSeconds, outbox);
                break;
            case FsmState.Trace when target is not null:
                StepTrace(zone, monster, target, now, deltaSeconds, outbox);
                break;
            case FsmState.Battle when target is not null:
                StepBattle(zone, monster, fsm, target, now, outbox);
                break;
            case FsmState.RunAway when target is not null:
                StepRunAway(zone, monster, fsm, target, now, deltaSeconds, outbox);
                break;
            case FsmState.ComeBack:
                StepComeBack(zone, monster, fsm, now, deltaSeconds, outbox);
                break;
        }
    }

    /// <summary>
    /// The client EFSM_TYPE sent for a server FSM state: Trace, ComeBack, Sleep and Dead map directly; RunAway goes out as Move
    /// (the client ignores RUNAWAY, MOVE navigates to dest_pos); Battle stays Idle (the client ignores ATTACK, attacks
    /// come through ATTACK_NPC). Roaming is Walk, set by the roam step while the monster walks.
    /// </summary>
    public static MonsterActionState WireState(FsmState fsm) => fsm switch
    {
        FsmState.Trace => MonsterActionState.Trace,
        FsmState.ComeBack => MonsterActionState.ComeBack,
        FsmState.RunAway => MonsterActionState.Move,
        FsmState.Sleep => MonsterActionState.Sleep,
        FsmState.Dead => MonsterActionState.Die,
        _ => MonsterActionState.Idle,
    };

    private void StepRoam(
        Zone zone,
        MonsterEntity monster,
        DateTime now,
        float deltaSeconds,
        List<(PacketType, IMessage)> outbox)
    {
        var template = monster.Template;

        if (monster.State == MonsterActionState.Walk)
        {
            movement.MoveTowards(zone, monster, monster.Destination, template.WalkSpeed * deltaSeconds, 0);

            if (PlanarMath.Dist(monster.Position, monster.Destination) < RoamArrivalDistance)
            {
                monster.State = MonsterActionState.Idle;
                var idleSeconds = MonsterRolls.Between(template.ActivityDelayMin, template.ActivityDelayMax);
                monster.NextRoamAt = now.AddSeconds(idleSeconds);
                MonsterFsmTransitions.Sync(monster, now, outbox);
            }

            return;
        }

        if (now < monster.NextRoamAt || monster.Spawn.Radius <= 0)
        {
            return;
        }

        var destination = PickRoamPoint(monster);
        if (!movement.Raycast(zone.StageId, monster.Position, destination))
        {
            monster.NextRoamAt = now.AddSeconds(BlockedRoamRetrySeconds);
            return;
        }

        monster.State = MonsterActionState.Walk;
        monster.Destination = destination;
        monster.Degree = PlanarMath.Yaw(monster.Position, destination);
        MonsterFsmTransitions.Sync(monster, now, outbox);
    }

    private static _vector3 PickRoamPoint(MonsterEntity monster)
    {
        var radius = Math.Clamp(Math.Max(monster.Spawn.Radius * 0.5f, MinRoamRadius), MinRoamRadius, MaxRoamRadius);
        var angle = Random.Shared.NextDouble() * Math.PI * 2;

        return new _vector3
        {
            X = monster.Home.X + (float)(Math.Cos(angle) * radius * Random.Shared.NextDouble()),
            Y = monster.Home.Y + (float)(Math.Sin(angle) * radius * Random.Shared.NextDouble()),
            Z = monster.Home.Z,
        };
    }

    private void StepTrace(
        Zone zone,
        MonsterEntity monster,
        PlayerEntity target,
        DateTime now,
        float deltaSeconds,
        List<(PacketType, IMessage)> outbox)
    {
        var template = monster.Template;
        var distance = PlanarMath.Dist(monster.Position, target.Position);
        monster.Degree = PlanarMath.Yaw(monster.Position, target.Position);

        // ranged monsters shoot instead of closing in
        if (CanShoot(zone, monster, target, distance, now))
        {
            var attack = MonsterStrikeRegistry.PickAttack(
                monster,
                template.LongNormalAttacks,
                template.LongSkillAttacks,
                template.LongSkillRates);
            MonsterStrikeRegistry.StartAttack(monster, target, attack, now, outbox);
            return;
        }

        var stopAt = template.AttackRange * TraceStopFactor;
        if (!movement.MoveAlongPath(zone, monster, target.Position, template.RunSpeed * deltaSeconds, stopAt: stopAt))
        {
            // target not reachable on the navmesh (cliff, other floor): give up
            MonsterFsmTransitions.Enter(monster, FsmState.ComeBack, now, outbox);
            return;
        }

        monster.State = MonsterActionState.Trace;
        monster.Destination = target.Position.Clone();

        var syncDue = now - monster.LastSyncAt > MoveSyncInterval;
        if (syncDue || PlanarMath.Dist(monster.LastSyncDest, monster.Destination) > TraceResyncDistance)
        {
            MonsterFsmTransitions.Sync(monster, now, outbox);
        }
    }

    private bool CanShoot(Zone zone, MonsterEntity monster, PlayerEntity target, float distance, DateTime now)
    {
        var template = monster.Template;
        var hasRangedAttack = template.LongNormalAttacks.Length > 0 && template.LongAttackRange > 0;

        return hasRangedAttack
               && distance <= template.LongAttackRange
               && now >= monster.NextAttackAt
               && monster.StrikeAt is null
               && movement.Raycast(zone.StageId, monster.Position, target.Position);
    }

    private void StepBattle(
        Zone zone,
        MonsterEntity monster,
        MonsterFsm fsm,
        PlayerEntity target,
        DateTime now,
        List<(PacketType, IMessage)> outbox)
    {
        var template = monster.Template;
        monster.Degree = PlanarMath.Yaw(monster.Position, target.Position);

        if (now < monster.NextAttackAt || monster.StrikeAt is not null)
        {
            return;
        }

        if (!movement.Raycast(zone.StageId, monster.Position, target.Position))
        {
            // in range but behind a wall: walk around it (Trace paths over the navmesh)
            if (!MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.OutOfAttackRange, now, outbox))
            {
                MonsterFsmTransitions.Enter(monster, FsmState.Trace, now, outbox);
            }

            return;
        }

        var attack = MonsterStrikeRegistry.PickAttack(
            monster,
            template.NormalAttacks,
            template.SkillAttacks,
            template.SkillRates);
        MonsterStrikeRegistry.StartAttack(monster, target, attack, now, outbox);
    }

    private void StepRunAway(
        Zone zone,
        MonsterEntity monster,
        MonsterFsm fsm,
        PlayerEntity target,
        DateTime now,
        float deltaSeconds,
        List<(PacketType, IMessage)> outbox)
    {
        var away = new _vector3
        {
            X = monster.Position.X * 2 - target.Position.X,
            Y = monster.Position.Y * 2 - target.Position.Y,
            Z = monster.Position.Z,
        };

        movement.MoveTowards(zone, monster, away, monster.Template.RunSpeed * deltaSeconds, 0);
        monster.Destination = away;
        monster.Degree = PlanarMath.Yaw(monster.Position, away);

        // shown as MOVE towards dest_pos
        if (now - monster.LastSyncAt > MoveSyncInterval)
        {
            MonsterFsmTransitions.Sync(monster, now, outbox);
        }

        if (now >= monster.StateUntil && !MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.EndRunAway, now, outbox))
        {
            MonsterFsmTransitions.Enter(monster, FsmState.Trace, now, outbox);
        }
    }

    private void StepComeBack(
        Zone zone,
        MonsterEntity monster,
        MonsterFsm fsm,
        DateTime now,
        float deltaSeconds,
        List<(PacketType, IMessage)> outbox)
    {
        var step = monster.Template.RunSpeed * ComeBackSpeedFactor * deltaSeconds;
        if (!movement.MoveAlongPath(zone, monster, monster.Home, step, stopAt: 0))
        {
            // no path home: go straight
            movement.MoveTowards(zone, monster, monster.Home, step, stopAt: 0, guard: false);
        }

        if (PlanarMath.Dist(monster.Position, monster.Home) >= HomeArrivalDistance)
        {
            return;
        }

        // leashed monsters reset
        monster.Hp = monster.MaxHp;
        monster.DamageBy.Clear();
        outbox.Add((PacketType.GameClientChangeInfo, monster.ToHpInfo()));
        monster.NormalsLeft = MonsterRolls.NormalBurst(monster.Template);
        monster.NextRoamAt = now.AddSeconds(
            MonsterRolls.Between(monster.Template.ActivityDelayMin, monster.Template.ActivityDelayMax));

        if (!MonsterFsmTransitions.Fire(monster, fsm, FsmEvent.ArriveRegion, now, outbox))
        {
            MonsterFsmTransitions.Enter(monster, FsmState.Idle, now, outbox);
        }
    }
}
