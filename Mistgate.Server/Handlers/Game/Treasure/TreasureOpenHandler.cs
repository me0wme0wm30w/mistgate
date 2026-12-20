using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Treasure;

/// <summary>
/// CLIENT_GAME_TREASURE_OPEN {treasure_id}: open a found treasure once; GREAT_BUILDING_TREASURE (RowId = treasure id)
/// pays TreasureRewardItem x TreasureRewardValue. No reply; the reward goes to the bag as an item update, a new item
/// included.
/// </summary>
[Packet(PacketType.ClientGameTreasureOpen)]
public sealed class TreasureOpenHandler(GrowthService growth, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_TREASURE_OPEN>
{
    private const int Opened = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_TREASURE_OPEN req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        if (characterId == 0 || req.TreasureId == 0) return;

        var treasure = await growth.GetAsync(characterId, GrowthKind.Treasure, req.TreasureId);
        if (treasure.Grade >= Opened) return;

        treasure.Grade = Opened;

        var row = itemOps.Table("GREAT_BUILDING_TREASURE").Find("RowId", req.TreasureId);
        var rewards = new ItemChanges();
        if (row is not null)
        {
            var count = Math.Max(1, row.Int("TreasureRewardValue"));
            await itemOps.GiveItemAsync(characterId, row.Int("TreasureRewardItem"), count, rewards);
        }

        await itemOps.SaveAsync();
        await ItemOpsService.PushAsync(ctx, rewards);
    }
}
