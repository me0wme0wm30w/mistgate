using Mistgate.Domain.Growth;
using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_SUPPORT: support every listed slot of other players once (SupportDecreaseTime off each); the
/// supporter's count / last time are kept in <see cref="GrowthKind.UnsealingSupport"/> ->
/// WORLD_CLIENT_UNSEALING_SUPPORT.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingSupport)]
public sealed class UnsealingSupportHandler(UnsealingService unsealing, GrowthService growth)
    : PacketHandler<CLIENT_WORLD_UNSEALING_SUPPORT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_SUPPORT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var slots = await unsealing.SupportableAsync(characterId);

        // The growth row stores the support count in Level and the last support time in Exp.
        var supporter = await growth.GetAsync(characterId, GrowthKind.UnsealingSupport, 0);

        foreach (var slot in slots)
        {
            unsealing.Support(slot);
        }

        if (slots.Count > 0)
        {
            supporter.Level += slots.Count;
            supporter.Exp = UnixTime.Now;
        }

        await unsealing.SaveAsync();

        var reply = new WORLD_CLIENT_UNSEALING_SUPPORT
        {
            Result = slots.Count > 0 ? ItemOpsService.Ok : ItemOpsService.ErrState,
            SupportCount = supporter.Level,
            LastSupportTime = supporter.Exp,
        };
        reply.UnsealingSupportDataList.AddRange(slots.Select(UnsealingService.SupportView));

        await ctx.SendAsync(PacketType.WorldClientUnsealingSupport, reply);
    }
}
