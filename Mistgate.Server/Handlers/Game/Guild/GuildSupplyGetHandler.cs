using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_SUPPLY_GET (60354) -> no client reply (GAME_CLIENT_GUILD_SUPPLY_GET is not client-receivable).
/// Claim guild supplies (GUILD_SUPPLY): once per RewardTime, when the guild's development unlocks the row; the reward
/// is a guild gift (RewardGiftId) put into the member's gift list and shown there at once, or the item reward, sent to
/// the bag as an item update.
/// </summary>
[Packet(PacketType.ClientGameGuildSupplyGet)]
public sealed class GuildSupplyGetHandler(
    GuildService guilds,
    GuildDevelopService develop,
    GuildGiftService gifts,
    InventoryService inventory) : PacketHandler<CLIENT_GAME_GUILD_SUPPLY_GET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_SUPPLY_GET req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return;
        }

        if (guilds.Data.Table("GUILD_SUPPLY").Find("RowId", req.Index) is not { } row || row.Int("Enable") == 0)
        {
            return;
        }

        var development = await develop.FindAsync(guild.Id, row.Int("OpenConditionValueType"));
        var developmentLevel = development?.Level ?? 0;
        if (developmentLevel < row.Int("OpenConditionValue"))
        {
            return;
        }

        if (member.LastSupplyAt is { } lastClaim && (DateTime.UtcNow - lastClaim).TotalSeconds < row.Int("RewardTime"))
        {
            return;
        }

        member.LastSupplyAt = DateTime.UtcNow;

        var giftId = row.Int("RewardGiftId");
        var given = new List<Domain.Guilds.GuildGift>();
        if (giftId > 0)
        {
            given.Add(gifts.Give(guild, member.CharacterId, giftId, 0, ""));
        }

        var itemId = row.Int("RewardItemId");
        var rewards = new ItemChanges();
        if (itemId > 0)
        {
            var count = Math.Max(1, row.Int("RewardItemCnt"));
            rewards.Granted.Add(await inventory.AddItemAsync(member.CharacterId, itemId, count));
        }

        await guilds.SaveAsync();
        await gifts.NotifyAsync(given);
        await ItemOpsService.PushAsync(ctx, rewards);
    }
}
