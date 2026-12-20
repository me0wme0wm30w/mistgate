using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_NAME_CHANGE -> WORLD_CLIENT_GUILD_NAME_CHANGE. The master renames the guild or changes its mark
/// (personal cost GuildNameChangeCost* / GuildIdentityChangeCost*); every online member's surroundings see the new
/// name.
/// </summary>
[Packet(PacketType.ClientWorldGuildNameChange)]
public sealed class GuildNameChangeHandler(
    GuildService guilds,
    GuildLifecycleService guildLifecycle,
    InventoryService inventory,
    FieldIdentityService fieldIdentity)
    : PacketHandler<CLIENT_WORLD_GUILD_NAME_CHANGE>
{
    private const int MinNameLength = 2;
    private const int MaxNameLength = 12;
    private const int DefaultChangeCost = 2000;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_NAME_CHANGE req)
    {
        var response = new WORLD_CLIENT_GUILD_NAME_CHANGE { IsChangeTypeMark = req.IsChangeTypeMark };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            await SendErrorAsync(ctx, response, PacketError.GuildNotMember);
            return;
        }

        if (me.Grade != GuildService.GradeMaster)
        {
            await SendErrorAsync(ctx, response, PacketError.GuildNotMaster);
            return;
        }

        var name = req.IsChangeTypeMark ? guild.Name : req.GuildName.Trim();

        var error = await ValidateAsync(req, guild, name);
        if (error != PacketError.None)
        {
            await SendErrorAsync(ctx, response, error);
            return;
        }

        var costTypeColumn = req.IsChangeTypeMark ? "GuildIdentityChangeCostType" : "GuildNameChangeCostType";
        var costValueColumn = req.IsChangeTypeMark ? "GuildIdentityChangeCostCount" : "GuildNameChangeCostCount";
        var costType = guilds.Info(costTypeColumn, MoneyId.Gold);
        var costValue = guilds.Info(costValueColumn, DefaultChangeCost);
        var cost = await inventory.AddCurrencyAsync(me.CharacterId, costType, -costValue);
        if (cost is null)
        {
            await SendErrorAsync(ctx, response, PacketError.GuildNotEnoughCost);
            return;
        }

        guild.Name = name;
        if (req.IsChangeTypeMark)
        {
            guild.Mark = (int)req.GuildMark;
            guild.MarkEdge = (int)req.GuildMarkEdge;
        }

        await guilds.SaveAsync();

        response.GuildInfo = GuildService.NameUi(guild);
        response.CostInfo = cost;
        await Send(ctx, response);

        var members = await guilds.MembersAsync(guild.Id);
        await fieldIdentity.GuildRenamedAsync(guild, members.Select(member => member.CharacterId));
    }

    private async Task<PacketError> ValidateAsync(
        CLIENT_WORLD_GUILD_NAME_CHANGE req,
        Domain.Guilds.Guild guild,
        string name)
    {
        if (req.IsChangeTypeMark)
        {
            var sameMark = req.GuildMark == guild.Mark && req.GuildMarkEdge == guild.MarkEdge;

            return sameMark ? PacketError.GuildNameChangeSameMark : PacketError.None;
        }

        if (name == guild.Name)
        {
            return PacketError.GuildNameChangeSameName;
        }

        if (name.Length < MinNameLength)
        {
            return PacketError.GuildTooShortGuildName;
        }

        if (name.Length > MaxNameLength)
        {
            return PacketError.GuildTooLongGuildName;
        }

        if (!GuildLifecycleService.ValidName(name))
        {
            return PacketError.GuildCanNotUseSpecialCharacter;
        }

        if (await guildLifecycle.NameTakenAsync(name, guild.Id))
        {
            return PacketError.GuildAlreadyExistGuildName;
        }

        return PacketError.None;
    }

    private static Task SendErrorAsync(PacketContext ctx, WORLD_CLIENT_GUILD_NAME_CHANGE response, PacketError error)
    {
        response.Result = GuildService.ErrorCode(error);

        return Send(ctx, response);
    }

    private static Task Send(PacketContext ctx, WORLD_CLIENT_GUILD_NAME_CHANGE response)
    {
        return ctx.SendAsync(PacketType.WorldClientGuildNameChange, response);
    }
}
