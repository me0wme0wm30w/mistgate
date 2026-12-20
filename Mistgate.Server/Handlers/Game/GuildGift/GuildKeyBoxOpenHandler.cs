using Mistgate.Domain.Items;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildGift;

/// <summary>
/// CLIENT_GAME_GUILD_KEY_BOX_OPEN (60486) -> GAME_CLIENT_GUILD_KEY_BOX_OPEN. When the golden keys reach
/// GUILD_GIFT_LEVEL.ReqOpenKeyNum the key box opens: the opener gets its rewards (GuildGiftId) right away, every other
/// member receives the box as a gift, shown at once to those online.
/// </summary>
[Packet(PacketType.ClientGameGuildKeyBoxOpen)]
public sealed class GuildKeyBoxOpenHandler(GuildService guilds, GuildGiftService gifts)
    : PacketHandler<CLIENT_GAME_GUILD_KEY_BOX_OPEN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_KEY_BOX_OPEN req)
    {
        var reply = new GAME_CLIENT_GUILD_KEY_BOX_OPEN();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is (var guild, var member))
        {
            var levelRow = gifts.LevelRow(guild.GiftLevel);
            if (levelRow is not null && guild.GiftBoxKey >= Math.Max(1, levelRow.Int("ReqOpenKeyNum")))
            {
                var giftId = levelRow.Int("GuildGiftId");
                guild.GiftBoxKey -= Math.Max(1, levelRow.Int("ReqOpenKeyNum"));
                guild.LastBoxOpenTime = UnixTime.Now;

                var items = new List<InventoryItem>();
                var costs = new List<_cost_info>();
                var (type, subType, value) = gifts.Roll(giftId);
                await gifts.GrantAsync(member.CharacterId, type, subType, value, items, costs);
                reply.GuildGiftGainInfo.Add(new _guild_gift_gain_info
                {
                    GainGiftType = (uint)type,
                    GainGiftSubType = (uint)subType,
                    GainGiftValue = (uint)value,
                });

                var openerName = (await guilds.CharacterAsync(member.CharacterId))?.Name ?? "";
                var otherMembers = (await guilds.MembersAsync(guild.Id))
                    .Where(other => other.CharacterId != member.CharacterId);
                var given = otherMembers
                    .Select(other => gifts.Give(guild, other.CharacterId, giftId, member.CharacterId, openerName))
                    .ToList();

                await guilds.SaveAsync();
                await gifts.NotifyAsync(given);

                reply.UpdateItems.AddRange(items.Select(InventoryService.View));
                reply.CostInfos.AddRange(costs);
            }

            reply.LastBoxOpenTime = (ulong)guild.LastBoxOpenTime;
        }

        await ctx.SendAsync(PacketType.GameClientGuildKeyBoxOpen, reply);
    }
}
