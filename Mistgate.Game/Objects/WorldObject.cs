using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>
/// A gather/world object placed in a <see cref="Zone"/> (ore, plant, chest, energy/meditation spot...). Shown with the
/// appear-object packet, hidden with disappear-entity (entity type <see cref="EntityType"/>). Use count and casters are
/// guarded by locking the object. Times are unix milliseconds of the server clock (the clock of every server time sent
/// to the client: heartbeat, struck server time, casting start time).
/// </summary>
public sealed class WorldObject : IWorldEntity
{
    /// <summary>Wire entity type of a world object (see <see cref="EntityTypes"/>).</summary>
    public const int ObjectEntityType = EntityTypes.Object;

    /// <summary>
    /// Object state flag the client tests: (state &amp; 0x64) == 0x64 = disabled/used up; 0 = usable.
    /// </summary>
    public const uint StateUsable = 0, StateUsedUp = 0x64;

    private const int MillisecondsPerSecond = 1000;

    public required ulong Uid { get; init; }

    public required long ZoneUid { get; init; }

    public required WorldObjectDef Def { get; init; }

    public required ObjectSpawnPoint Spawn { get; init; }

    public required _vector3 Position { get; init; }

    public int ObjectId => Def.ObjectId;

    public int MaxUses { get; set; }

    public int RemainingUses { get; set; }

    /// <summary>Characters casting on it right now -> cast start (ms).</summary>
    public Dictionary<long, long> Casters { get; } = new();

    /// <summary>The goods of a death drop object (null for a regular gather object); such an object never respawns.</summary>
    public DeathDrop? Drop { get; init; }

    /// <summary>Unix ms when a used-up object comes back (0 = present).</summary>
    public long RespawnAtMs { get; set; }

    /// <summary>
    /// Unix ms when a placed one-use object (a drop that is not a death drop, such as a stat bead) disappears; 0 for the
    /// regular objects of the stage, which respawn instead.
    /// </summary>
    public long ExpiresAtMs { get; init; }

    /// <summary>A placed object (death drop or timed drop): it never respawns and leaves the zone once used or expired.</summary>
    public bool Placed => Drop is not null || ExpiresAtMs > 0;

    /// <summary>Object state on the wire (appear and change-state packets).</summary>
    public uint State => RemainingUses > 0 ? StateUsable : StateUsedUp;

    public int EntityType => ObjectEntityType;

    public bool IsVisible => RemainingUses > 0 && RespawnAtMs == 0;

    /// <summary>A marker nobody can use (a duel flag): casts on it are refused.</summary>
    public bool Inert { get; set; }

    /// <summary>A placed object goes now: the object clock takes it out of the zone within a tick.</summary>
    public void Retire()
    {
        lock (this)
        {
            RemainingUses = 0;
            RespawnAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }

    /// <summary>A placed object that was used up or whose time is over.</summary>
    public bool Spent(long nowMs)
    {
        if (RespawnAtMs != 0)
        {
            return true;
        }

        return Drop is { } drop ? DateTime.UtcNow >= drop.ExpiresAt : ExpiresAtMs > 0 && nowMs >= ExpiresAtMs;
    }

    public _packet_s_appear_object ToAppear(bool created)
    {
        var appear = new _packet_s_appear_object
        {
            Uid = Uid,
            ObjectId = ObjectId,
            Loc = Position,
            Rot = new _vector3 { Z = Spawn.Yaw },
            Degree = Spawn.Yaw,
            CreateAppear = created,
            ObjectState = State,
            RemainingUseCnt = (uint)RemainingUses,
            MaxUseCnt = (uint)MaxUses,
            ZoneUid = (ulong)ZoneUid,
        };

        lock (this)
        {
            appear.CastingInfo.AddRange(Casters.Values.Select(CastingInfo));
        }

        return appear;
    }

    public (PacketType Id, IMessage Msg) AppearPacket()
    {
        return (PacketType.GameClientAppearObject, ToAppear(created: false));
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

    private _object_casting_info CastingInfo(long startMs)
    {
        return new _object_casting_info
        {
            CastingTime = (uint)(Def.CastingSeconds * MillisecondsPerSecond),
            CastingStartTime = (ulong)startMs,
        };
    }
}
