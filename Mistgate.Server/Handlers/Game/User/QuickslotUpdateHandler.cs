using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_QUICKSLOT_UPDATE -> GAME_CLIENT_QUICKSLOT_UPDATE_RESULT: store quick slot bindings (the full list when
/// sent,
/// else the single slot; item 0 clears the slot).
/// </summary>
[Packet(PacketType.ClientGameQuickslotUpdate)]
public sealed class QuickslotUpdateHandler(GameDbContext db) : PacketHandler<CLIENT_GAME_QUICKSLOT_UPDATE>
{
    public const int MaxSlots = 32;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_QUICKSLOT_UPDATE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            await SendResultAsync(ctx, (int)PacketError.CommonNotExistsCharacter);
            return;
        }

        List<(int Slot, int Item)> updates = req.QuickSlotList.Count > 0
            ? req.QuickSlotList.Select(quickSlot => ((int)quickSlot.SlotIndex, (int)quickSlot.ItemIndex)).ToList()
            : [((int)req.SlotIndex, (int)req.ItemIndex)];

        if (updates.Any(update => update.Slot is < 0 or >= MaxSlots))
        {
            await SendResultAsync(ctx, (int)PacketError.UserWrongQuickSlotIndex);
            return;
        }

        var existing = await db.QuickSlots.Where(quickSlot => quickSlot.CharacterId == characterId).ToListAsync();
        foreach (var (slot, item) in updates)
        {
            ApplyUpdate(existing, characterId, slot, item);
        }

        await db.SaveChangesAsync();
        await SendResultAsync(ctx, 0);
    }

    private void ApplyUpdate(List<QuickSlot> existing, long characterId, int slot, int item)
    {
        var row = existing.FirstOrDefault(quickSlot => quickSlot.SlotIndex == slot);

        if (item == 0)
        {
            if (row is not null)
            {
                db.QuickSlots.Remove(row);
            }
        }
        else if (row is null)
        {
            db.QuickSlots.Add(new QuickSlot { CharacterId = characterId, SlotIndex = slot, ItemIndex = item });
        }
        else
        {
            row.ItemIndex = item;
        }
    }

    private static Task SendResultAsync(PacketContext ctx, int result)
    {
        var reply = new GAME_CLIENT_QUICKSLOT_UPDATE_RESULT { Result = result };

        return ctx.SendAsync(PacketType.GameClientQuickslotUpdateResult, reply);
    }
}
