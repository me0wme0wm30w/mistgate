using Google.Protobuf;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>Send helpers on top of <see cref="WorldService"/> visibility (who sees whom).</summary>
public static class WorldBroadcast
{
    /// <summary>
    /// Send <paramref name="message"/> to everyone who can see <paramref name="player"/> (not to the player itself).
    /// </summary>
    public static async Task BroadcastAsync(
        this WorldService world,
        PlayerEntity player,
        PacketType id,
        IMessage message)
    {
        var body = message.ToByteArray();

        foreach (var other in world.Observers(player).ToList())
        {
            try
            {
                await other.Session.SendAsync((ushort)id, body);
            }
            catch
            {
                // The peer went away; its session close removes it from the world.
            }
        }
    }

    /// <summary>Send to one player if it is in the world (on another node of a cluster: through the cluster bus).</summary>
    public static async Task SendToAsync(this WorldService world, long characterId, PacketType id, IMessage message)
    {
        if (world.Find(characterId) is not { } player)
        {
            await world.Delivery.ForwardAsync(characterId, id, message);
            return;
        }

        try
        {
            await player.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch
        {
            // The peer went away; its session close removes it from the world.
        }
    }
}
