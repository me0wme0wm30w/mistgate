using Google.Protobuf;
using Microsoft.Extensions.Logging;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>Best-effort sends of guild notifications to players on this node; a failed send only gets logged.</summary>
internal sealed class GuildMessenger(WorldService world, ILogger log)
{
    public async Task SendHereAsync(PlayerEntity player, PacketType id, IMessage message)
    {
        try
        {
            await player.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "guild: send {Id} to {Char} failed", id, player.CharacterId);
        }
    }

    /// <summary>Send to a player and everyone who can see them.</summary>
    public async Task SendToObserversAsync(PlayerEntity player, PacketType id, IMessage message)
    {
        var bytes = message.ToByteArray();

        foreach (var receiver in world.Observers(player).Append(player))
        {
            try
            {
                await receiver.Session.SendAsync((ushort)id, bytes);
            }
            catch (Exception exception)
            {
                log.LogDebug(exception, "guild: field send to {Name} failed", receiver.Name);
            }
        }
    }
}
