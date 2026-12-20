using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_COSTUME_COLOR_CHANGE (60042) -> GAME_CLIENT_COSTUME_COLOR_CHANGE (7005). Legacy id of the costume dye:
/// the current client never sends it and it has no message of its own, so it carries the live
/// CLIENT_GAME_CHANGE_COSTUME_COLOR {costume_info} and re-dyes the owned costume like it (COSTUME.DyeingCost*, palette
/// persisted).
/// </summary>
[Packet(PacketType.ClientGameCostumeColorChange)]
public sealed class CostumeColorChangeHandler(CostumeService costumes) : PacketHandler<CLIENT_GAME_CHANGE_COSTUME_COLOR>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_COSTUME_COLOR req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var info = req.ChangeCostumeInfo ?? new _costume_info();
        int result = await costumes.DyeAsync(characterId, info, changes);
        if (result == ItemOpsService.Ok)
        {
            await costumes.SaveAsync();
        }

        var owned = await costumes.FindAsync(characterId, info.CostumeId);

        var reply = new GAME_CLIENT_CHANGE_COSTUME_COLOR
        {
            Result = (uint)result,
            ChangeCostumeInfo = owned is null ? info : CostumeService.View(owned),
        };
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientCostumeColorChange, reply);
    }
}
