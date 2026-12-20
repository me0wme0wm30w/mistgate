using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary><see cref="IWorldEntity"/> view of a combat <see cref="MonsterEntity"/> (kept outside Game.Combat so the AOI needs no change there).</summary>
public sealed class MonsterWorldEntity(MonsterEntity monster) : IWorldEntity
{
    public MonsterEntity Monster { get; } = monster;

    public ulong Uid => Monster.Uid;

    public int EntityType => EntityTypes.Monster;

    public _vector3 Position => Monster.Position;

    public bool IsVisible => !Monster.Dead && !Monster.Despawned;

    public (PacketType Id, IMessage Msg) AppearPacket() =>
        (PacketType.GameClientAppearNpc, Monster.ToAppear(created: false));

    public (PacketType Id, IMessage Msg) DisappearPacket(uint reason) =>
        (PacketType.GameClientDisappearEntity, Monster.ToDisappear(reason));
}
