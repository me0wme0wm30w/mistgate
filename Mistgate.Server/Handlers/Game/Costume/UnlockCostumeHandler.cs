using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_UNLOCK_COSTUME (60041) -> GAME_CLIENT_UNLOCK_COSTUME (7003). Legacy id of the costume purchase: the
/// current client never sends it and it has no message of its own, so it carries the live purchase message
/// (CLIENT_GAME_PURCHASE_COSTUME {costume_info}) and unlocks the costume exactly like CLIENT_GAME_PURCHASE_COSTUME
/// (COSTUME.PurchaseMoney* price, owned costume persisted).
/// </summary>
[Packet(PacketType.ClientGameUnlockCostume)]
public sealed class UnlockCostumeHandler(CostumeService costumes, CharacterStatsService stats)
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

        await ctx.SendAsync(PacketType.GameClientUnlockCostume, reply);

        if (result == ItemOpsService.Ok)
        {
            await stats.PushAsync(ctx, characterId);
        }
    }
}
