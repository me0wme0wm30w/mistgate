using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_SUPPORT_REGISTER {support_type, slot}: let other players support this slot ->
/// WORLD_CLIENT_UNSEALING_SUPPORT_REGISTER.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingSupportRegister)]
public sealed class UnsealingSupportRegisterHandler(UnsealingService unsealing)
    : PacketHandler<CLIENT_WORLD_UNSEALING_SUPPORT_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_SUPPORT_REGISTER req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var slot = await unsealing.FindAsync(characterId, req.Slot);
        var result = slot switch
        {
            null => ItemOpsService.ErrNotFound,
            { IsSupportable: true } => ItemOpsService.ErrState,
            _ => ItemOpsService.Ok,
        };

        if (result == ItemOpsService.Ok)
        {
            slot!.IsSupportable = true;
            await unsealing.SaveAsync();
        }

        var reply = new WORLD_CLIENT_UNSEALING_SUPPORT_REGISTER
        {
            Result = result,
            SupportType = req.SupportType,
            Slot = req.Slot,
        };
        await ctx.SendAsync(PacketType.WorldClientUnsealingSupportRegister, reply);
    }
}
