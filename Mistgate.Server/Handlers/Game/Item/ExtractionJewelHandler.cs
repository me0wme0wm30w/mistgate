using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_EXTRACTION_JEWEL {item_uid, jewel_slot}: take a jewel out (back to the backpack). No reply in this
/// client build.
/// </summary>
[Packet(PacketType.ClientGameExtractionJewel)]
public sealed class ExtractionJewelHandler(JewelService jewels) : PacketHandler<CLIENT_GAME_EXTRACTION_JEWEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EXTRACTION_JEWEL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var result = await jewels.ExtractAsync(characterId, req.ItemUid, (int)req.JewelSlot, changes);
        if (result != ItemOpsService.Ok)
        {
            return;
        }

        await jewels.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);
    }
}
