using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>CLIENT_WORLD_UNSEALING_LIST -> WORLD_CLIENT_UNSEALING_LIST {unsealing slots}.</summary>
[Packet(PacketType.ClientWorldUnsealingList)]
public sealed class UnsealingListHandler(UnsealingService unsealing) : PacketHandler<CLIENT_WORLD_UNSEALING_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var slots = await unsealing.ListAsync(characterId);
        var reply = new WORLD_CLIENT_UNSEALING_LIST();
        reply.UnsealingDataList.AddRange(slots.Select(UnsealingService.View));

        await ctx.SendAsync(PacketType.WorldClientUnsealingList, reply);
    }
}
