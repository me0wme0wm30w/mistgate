using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DragonGearBless;

/// <summary>
/// CLIENT_GAME_DRAGON_BLESS_GROW {slot_id, bless_upgrade_item_list}: feed bless materials ->
/// GAME_CLIENT_DRAGON_BLESS_GROW.
/// </summary>
[Packet(PacketType.ClientGameDragonBlessGrow)]
public sealed class DragonBlessGrowHandler(DragonBlessService bless, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DRAGON_BLESS_GROW>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRAGON_BLESS_GROW req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        int result = await bless.GrowAsync(characterId, req.SlotId, req.BlessUpgradeItemList, changes);
        if (result == ItemOpsService.Ok)
        {
            await bless.SaveAsync();
        }

        var reply = new GAME_CLIENT_DRAGON_BLESS_GROW { Result = result };
        var blessings = await bless.ListAsync(characterId);
        reply.DragonGearBlessInfoList.AddRange(blessings.Where(blessing => blessing.SlotId == req.SlotId));
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientDragonBlessGrow, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
