namespace Mistgate.Game.Cluster;

/// <summary>Who a <see cref="PacketDelivery"/> is for on the receiving node.</summary>
public enum DeliveryTarget
{
    /// <summary>The listed characters that play on the receiving node.</summary>
    Characters,

    /// <summary>Everyone playing on <see cref="PacketDelivery.WorldId"/> (the world whose zones they are in).</summary>
    World,

    /// <summary>Everyone online.</summary>
    Everyone,
}
