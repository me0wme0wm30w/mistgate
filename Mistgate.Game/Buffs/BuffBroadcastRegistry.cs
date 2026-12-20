using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>Sends buff packets about an entity: to the entity itself (players) and everyone who sees it.</summary>
public sealed class BuffBroadcastRegistry(WorldService world)
{
    public async Task SendDetachAsync(AoiKey key, BuffHolder holder, int buffId)
    {
        var detach = new _packet_s_detach_buff { Type = key.EntityType, Uid = key.Uid, BuffId = buffId };

        await SendAboutAsync(key, holder, PacketType.GameClientDetachBuff, detach);
    }

    /// <summary>To the entity (players) and everyone who sees it.</summary>
    public async Task SendAboutAsync(AoiKey key, BuffHolder holder, PacketType id, IMessage message)
    {
        if (key.EntityType != EntityTypes.User)
        {
            if (world.FindZone(holder.ZoneUid) is { } zone)
            {
                await zone.SendAllAsync(id, message);
            }

            return;
        }

        if (world.Find((long)key.Uid) is not { } player)
        {
            return;
        }

        await player.SendToAsync(id, message);
        await world.BroadcastAsync(player, id, message);
    }
}
