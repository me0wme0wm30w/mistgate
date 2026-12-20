using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_PURCHASE_COSTUME {purchase_costume_info}: buy a COSTUME (PurchaseMoney* price) ->
/// GAME_CLIENT_PURCHASE_COSTUME.
/// </summary>
[Packet(PacketType.ClientGamePurchaseCostume)]
public sealed class PurchaseCostumeHandler(CostumeService costumes, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PURCHASE_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PURCHASE_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var info = req.PurchaseCostumeInfo ?? new _costume_info();
        int result = await costumes.PurchaseAsync(characterId, info, changes);
        if (result == ItemOpsService.Ok)
        {
            await costumes.SaveAsync();
        }

        var reply = new GAME_CLIENT_PURCHASE_COSTUME { Result = (uint)result, PurchaseCostumeInfo = info };
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientPurchaseCostume, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
