using Google.Protobuf;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Totems;

/// <summary>
/// A totem or ground effect a passive raised: it stands at <see cref="Position"/> in its owner's zone until
/// <see cref="EndsAt"/> and strikes the steps of its plan when they fall due (<see cref="TakeDue"/>). Shown to the players
/// that can see its spot (GAME_CLIENT_APPEAR_TOTEM / DISAPPEAR_ENTITY, entity type 5).
/// </summary>
public sealed class PassiveTotem : IWorldEntity
{
    private readonly Queue<(DateTime At, TotemStep Step)> _pending = new();

    public PassiveTotem(ulong uid, PlayerEntity owner, TotemPlan plan, _vector3 position, int level, DateTime now)
    {
        Uid = uid;
        Owner = owner;
        Plan = plan;
        Position = position;
        Level = level;
        ZoneUid = owner.ZoneUid;
        EndsAt = now.AddSeconds(plan.Lifetime);

        foreach (var (at, step) in plan.Schedule())
        {
            _pending.Enqueue((now.AddSeconds(at), step));
        }
    }

    public ulong Uid { get; }

    public PlayerEntity Owner { get; }

    public TotemPlan Plan { get; }

    public _vector3 Position { get; }

    /// <summary>Level of the passive that raised it (the damage level of its attacks).</summary>
    public int Level { get; }

    public long ZoneUid { get; }

    public DateTime EndsAt { get; }

    public int EntityType => EntityTypes.Totem;

    public bool IsVisible => true;

    /// <summary>The steps due at <paramref name="now"/>, in order, removed from the plan.</summary>
    public List<TotemStep> TakeDue(DateTime now)
    {
        var due = new List<TotemStep>();

        lock (_pending)
        {
            while (_pending.Count > 0 && _pending.Peek().At <= now)
            {
                due.Add(_pending.Dequeue().Step);
            }
        }

        return due;
    }

    /// <summary>Whether it is over: its time ran out, or its owner left the zone or the game.</summary>
    public bool Expired(DateTime now, PlayerEntity? liveOwner) =>
        now >= EndsAt || liveOwner is null || liveOwner.ZoneUid != ZoneUid;

    public (PacketType Id, IMessage Msg) AppearPacket()
    {
        var appear = new _packet_s_appear_totem
        {
            TotemUid = Uid,
            TotemId = Plan.TotemId,
            OwnerType = EntityTypes.User,
            OwnerUid = (ulong)Owner.CharacterId,
            Loc = Position,
            OwnerName = Owner.Name,
        };

        return (PacketType.GameClientAppearTotem, appear);
    }

    public (PacketType Id, IMessage Msg) DisappearPacket(uint reason)
    {
        var disappear = new _packet_s_disappear_entity
        {
            Uid = Uid,
            EntityType = EntityType,
            DisappearReason = reason,
            ZoneUid = (ulong)ZoneUid,
        };

        return (PacketType.GameClientDisappearEntity, disappear);
    }
}
