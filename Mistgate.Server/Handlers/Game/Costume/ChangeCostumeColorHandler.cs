using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_CHANGE_COSTUME_COLOR {change_costume_info}: re-dye an owned costume (COSTUME.DyeingCost*) ->
/// GAME_CLIENT_CHANGE_COSTUME_COLOR.
/// </summary>
[Packet(PacketType.ClientGameChangeCostumeColor)]
public sealed class ChangeCostumeColorHandler(CostumeService costumes) : PacketHandler<CLIENT_GAME_CHANGE_COSTUME_COLOR>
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

        await ctx.SendAsync(PacketType.GameClientChangeCostumeColor, reply);
    }
}
