using Mistgate.Game.Combat.Spawning;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>A server-side monster in a zone. Mutable state is guarded by locking the entity itself.</summary>
public sealed class MonsterEntity
{
    public required ulong Uid { get; init; }
    public required long ZoneUid { get; init; }
    public required MonsterTemplate Template { get; init; }
    public required MonsterSpawnPoint Spawn { get; init; }
    public required _vector3 Home { get; init; }

    public int MonsterId => Template.MonsterId;
    public int MaxHp => Template.MaxHp;

    public int Hp { get; set; }
    public _vector3 Position { get; set; } = new();
    public _vector3 Destination { get; set; } = new();
    public float Degree { get; set; }

    /// <summary>MONSTER_FSM state (server logic).</summary>
    public FsmState Fsm { get; set; } = FsmState.Idle;

    /// <summary>What the client is told (APPEAR_NPC / SYNCNPC state, the client's EFSM_TYPE).</summary>
    public MonsterActionState State { get; set; } = MonsterActionState.Idle;

    /// <summary>Character currently attacked (0 = none).</summary>
    public long TargetCharacterId { get; set; }

    /// <summary>Set by a hit; consumed by the tick as the FSM "Struck" event.</summary>
    public bool Struck { get; set; }

    /// <summary>Damage dealt per character (kill credit / aggro).</summary>
    public Dictionary<long, long> DamageBy { get; } = new();

    public bool Dead => Hp <= 0;

    /// <summary>The character whose blow took the last HP (the last hit; 0 = not killed by a player).</summary>
    public long KilledBy { get; set; }
    public DateTime DiedAt { get; set; }
    public bool Despawned { get; set; }

    public DateTime NextAttackAt { get; set; }

    /// <summary>Normal attacks left before the next skill (NormalAttackCntMin..Max).</summary>
    public int NormalsLeft { get; set; }

    /// <summary>Pending impact of an attack already shown with ATTACK_NPC.</summary>
    public DateTime? StrikeAt { get; set; }
    public long StrikeTarget { get; set; }
    public MonsterAttack? StrikeAttack { get; set; }

    public DateTime NextRoamAt { get; set; }
    public DateTime StateUntil { get; set; }
    public DateTime LastSyncAt { get; set; }
    public _vector3 LastSyncDest { get; set; } = new();

    public _packet_s_appearNpc ToAppear(bool created)
    {
        var inBattle = TargetCharacterId > 0;
        var appear = new _packet_s_appearNpc
        {
            Uid = Uid,
            Classid = MonsterId,
            Type = EntityTypes.Monster,
            Loc = Position,
            DestPos = Destination,
            Rot = new _vector3(),
            State = (int)State,
            TargetUid = (ulong)TargetCharacterId,
            TargetType = inBattle ? EntityTypes.User : 0,
            Hp = Hp,
            Degree = Degree,
            CreateAppear = created,
            MoveSpeed = WireMoveSpeed(State, Template),
            BattleState = inBattle ? 1 : 0,
            ZoneUid = (ulong)ZoneUid,
        };

        // active buffs / debuffs (Game.Buffs)
        appear.BuffList.AddRange(World.EntityBuffs.For(EntityTypes.Monster, Uid));

        return appear;
    }

    /// <summary>
    /// CHANGE_INFO with the monster's HP. It is what moves the monster's HP bar: sent after every hit and heal, next to the
    /// STRUCK that shows the damage.
    /// </summary>
    public _packet_s_change_info ToHpInfo() => new()
    {
        Uid = Uid,
        Type = EntityTypes.Monster,
        Hp = (uint)Math.Max(0, Hp),
        MaxHp = (uint)Math.Max(0, MaxHp),
    };

    /// <summary>
    /// SYNCNPC. <c>type</c> must be 0: the client drops a SYNCNPC whose type is not 0 (APPEAR_NPC on the other hand needs 2).
    /// move_speed is never read from SYNCNPC; it carries the same value as APPEAR_NPC for symmetry.
    /// </summary>
    public _packet_s_syncNpc ToSync()
    {
        var inBattle = TargetCharacterId > 0;

        return new _packet_s_syncNpc
        {
            NpcUid = Uid,
            State = (int)State,
            Type = 0,
            DestPos = Destination,
            Loc = Position,
            TargetUid = (ulong)TargetCharacterId,
            TargetType = inBattle ? EntityTypes.User : 0,
            MoveSpeed = WireMoveSpeed(State, Template),
            Degree = Degree,
            BattleState = inBattle ? 1 : 0,
            ZoneUid = (ulong)ZoneUid,
        };
    }

    /// <summary>
    /// APPEAR_NPC.move_speed: the absolute base speed in cm/s (no scaling; 0 = keep the current one). MONSTER.WalkSpeed while
    /// walking, RunSpeed otherwise (chase, flee, return home). The client adds the speed buffs itself.
    /// </summary>
    public static int WireMoveSpeed(MonsterActionState state, MonsterTemplate template)
    {
        var speed = state == MonsterActionState.Walk ? template.WalkSpeed : template.RunSpeed;

        return (int)MathF.Round(speed);
    }

    public _packet_s_disappear_entity ToDisappear(uint reason) => new()
    {
        Uid = Uid,
        EntityType = EntityTypes.Monster,
        DisappearReason = reason,
        ZoneUid = (ulong)ZoneUid,
    };
}
