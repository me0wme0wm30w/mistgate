using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_SUPPORT_LIST -> WORLD_CLIENT_UNSEALING_SUPPORT_LIST {other players' slots asking for
/// support}.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingSupportList)]
public sealed class UnsealingSupportListHandler(UnsealingService unsealing)
    : PacketHandler<CLIENT_WORLD_UNSEALING_SUPPORT_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_SUPPORT_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var supportable = await unsealing.SupportableAsync(characterId);
        var reply = new WORLD_CLIENT_UNSEALING_SUPPORT_LIST();
        reply.UnsealingSupportDataList.AddRange(supportable.Select(UnsealingService.SupportView));

        await ctx.SendAsync(PacketType.WorldClientUnsealingSupportList, reply);
    }
}
