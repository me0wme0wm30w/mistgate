using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_COSTUME_UPGRADE (60043) -> GAME_CLIENT_COSTUME_UPGRADE (7007). Legacy costume upgrade (the current
/// client neither sends nor handles it, and it has no message of its own). Carries the costume as
/// CLIENT_GAME_PURCHASE_COSTUME {costume_info}; the owned costume climbs one COSTUME_ITEM step, paying that step's
/// NeedItem materials; the step is persisted (CharacterCostume.UpgradeLevel). Reply shape = the purchase reply (result,
/// costume, costs, consumed stacks). COSTUME_ITEM is not loaded by the client and its 110xxxxxx materials exist in no
/// table; this handler only answers legacy/modded clients (steps whose materials are not items are refused, nothing is
/// charged).
/// </summary>
[Packet(PacketType.ClientGameCostumeUpgrade)]
public sealed class CostumeUpgradeHandler(CostumeService costumes, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PURCHASE_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PURCHASE_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var info = req.PurchaseCostumeInfo ?? new _costume_info();
        int result = await costumes.UpgradeAsync(characterId, info.CostumeId, changes);
        if (result == ItemOpsService.Ok)
        {
            await costumes.SaveAsync();
        }

        var owned = await costumes.FindAsync(characterId, info.CostumeId);

        var reply = new GAME_CLIENT_PURCHASE_COSTUME
        {
            Result = (uint)result,
            PurchaseCostumeInfo = owned is null ? info : CostumeService.View(owned),
        };
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientCostumeUpgrade, reply);

        if (result == ItemOpsService.Ok)
        {
            await stats.PushAsync(ctx, characterId);
        }
    }
}
