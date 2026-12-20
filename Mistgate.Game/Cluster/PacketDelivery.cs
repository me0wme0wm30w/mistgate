namespace Mistgate.Game.Cluster;

/// <summary>
/// A server-to-client packet another node must hand to its players (ClusterDeliveryRegistry). <see cref="Body"/> is the
/// serialized protobuf message of <see cref="PacketId"/>, sent as is; <see cref="Except"/> are characters that must not
/// get it (chat blockers).
/// </summary>
public sealed record PacketDelivery(
    string FromNode,
    DeliveryTarget Target,
    long[] CharacterIds,
    int WorldId,
    long[] Except,
    ushort PacketId,
    byte[] Body);
