using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COST_GIVE (60582) -> GAME_CLIENT_GUILD_COST_GIVE. Pay guild funds out to one member.
/// </summary>
[Packet(PacketType.ClientGameGuildCostGive)]
public sealed class GuildCostGiveHandler(GuildService guilds, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_GUILD_COST_GIVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COST_GIVE req)
    {
        var result = await Give(ctx, req);

        await ctx.SendAsync(PacketType.GameClientGuildCostGive, new GAME_CLIENT_GUILD_COST_GIVE { Result = result });
    }

    private async Task<int> Give(PacketContext ctx, CLIENT_GAME_GUILD_COST_GIVE req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Inventory"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (req.CostValue <= 0)
        {
            return GuildService.ErrorCode(PacketError.GuildWrongData);
        }

        if (await guilds.MemberAsync((long)req.TargetUserUid) is not { } target || target.GuildId != guild.Id)
        {
            return GuildService.ErrorCode(PacketError.GuildNotExistMember);
        }

        if (await guilds.AddCurrencyAsync(guild.Id, req.CostType, -req.CostValue) is null)
        {
            return GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
        }

        await inventory.AddCurrencyAsync(target.CharacterId, req.CostType, req.CostValue);
        target.CostGiveCount++;

        var targetName = (await guilds.CharacterAsync(target.CharacterId))?.Name ?? "";
        guilds.History(
            guild.Id,
            GuildService.HistoryCostGive,
            target.CharacterId,
            targetName,
            req.CostValue,
            req.CostType,
            req.CostValue);
        await guilds.SaveAsync();

        return 0;
    }
}
