using Google.Protobuf;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>
/// Anything placed in a <see cref="Zone"/> that other players can see: players, monsters, NPCs, objects. The area of
/// interest (<see cref="AoiVisibility"/>) uses it to send APPEAR / DISAPPEAR when an entity enters or leaves a
/// player's view (own STAGE.BlockSize sector + the 8 neighbours).
/// </summary>
public interface IWorldEntity
{
    /// <summary>Wire uid (character id for players, entity uid for monsters/objects).</summary>
    ulong Uid { get; }

    /// <summary>ECharacterType on the wire: 1 PC, 2 monster, 3 NPC (see Game.Combat.EntityTypes).</summary>
    int EntityType { get; }

    _vector3 Position { get; }

    /// <summary>False while the entity must not be shown (dead/despawned monster, hidden object).</summary>
    bool IsVisible { get; }

    /// <summary>The packet a player receives when this entity comes into view.</summary>
    (PacketType Id, IMessage Msg) AppearPacket();

    /// <summary>The packet a player receives when this entity leaves its view (or the zone).</summary>
    (PacketType Id, IMessage Msg) DisappearPacket(uint reason);
}
