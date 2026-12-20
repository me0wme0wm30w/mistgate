using Microsoft.EntityFrameworkCore;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Notify;

/// <summary>
/// CLIENT_GAME_REQUEST_NOTIFY_ITEM_GAIN {item_tid}: announce a rare item the player owns — GAME_CLIENT_NOTIFY_ITEM_GAIN
/// to the player and everyone in its zone. Ignored when the player does not own the item.
/// </summary>
[Packet(PacketType.ClientGameRequestNotifyItemGain)]
public sealed class RequestNotifyItemGainHandler(GameDbContext db, WorldService world, CharacterService characters)
    : PacketHandler<CLIENT_GAME_REQUEST_NOTIFY_ITEM_GAIN>
{
    public const int GainTypeAcquire = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_NOTIFY_ITEM_GAIN req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;
        if (await characters.FindAsync(characterId) is not { } character) return;

        var item = await db.Items
            .AsNoTracking()
            .FirstOrDefaultAsync(owned => owned.CharacterId == characterId && owned.ItemIndex == req.ItemTid);
        if (item is null) return;

        var notice = new GAME_CLIENT_NOTIFY_ITEM_GAIN
        {
            GainType = GainTypeAcquire,
            UserName = character.Name,
            ItemTid = req.ItemTid,
            WorldId = character.WorldId,
            SmeltingLevel = item.SmeltingLevel,
        };
        await ctx.SendAsync(PacketType.GameClientNotifyItemGain, notice);

        if (world.Find(characterId) is { } player)
        {
            await world.BroadcastAsync(player, PacketType.GameClientNotifyItemGain, notice);
        }
    }
}
