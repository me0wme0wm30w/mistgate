using Google.Protobuf;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars;

/// <summary>War-wide pushes: everyone online (optionally one world's players), on every node of a cluster.</summary>
public static class GuildWarBroadcast
{
    public static async Task SendAllAsync(this WorldService world, PacketType id, IMessage message, int worldId = 0)
    {
        var bytes = message.ToByteArray();

        foreach (var player in world.Online.ToList())
        {
            if (worldId != 0 && PresenceService.PlayWorld(player) != worldId)
            {
                continue;
            }

            try
            {
                await player.Session.SendAsync((ushort)id, bytes);
            }
            catch (Exception)
            {
                // The session is closing.
            }
        }

        await world.Delivery.BroadcastAsync(worldId, id, bytes);
    }
}
