using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using Founder = Mistgate.Domain.Characters.Character;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_CREATION (60307) -> GAME_CLIENT_GUILD_CREATION. Found a guild (GUILD_INFO: GuildCreationLevel,
/// creation cost); the creator becomes master and the surroundings see the new guild name.
/// </summary>
[Packet(PacketType.ClientGameGuildCreation)]
public sealed class GuildCreationHandler(
    GuildService guilds,
    GuildLifecycleService guildLifecycle,
    GuildViewService guildViews,
    InventoryService inventory,
    FieldIdentityService fieldIdentity) : PacketHandler<CLIENT_GAME_GUILD_CREATION>
{
    private const int MinNameLength = 2;
    private const int MaxNameLength = 12;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_CREATION req)
    {
        var reply = new GAME_CLIENT_GUILD_CREATION();

        var result = await TryCreateAsync(ctx, req, reply);
        if (result != 0)
        {
            reply.Result = result;
            await ctx.SendAsync(PacketType.GameClientGuildCreation, reply);
        }
    }

    /// <summary>Validates and founds the guild; on success the replies are already sent and 0 is returned.</summary>
    private async Task<uint> TryCreateAsync(
        PacketContext ctx,
        CLIENT_GAME_GUILD_CREATION req,
        GAME_CLIENT_GUILD_CREATION reply)
    {
        var name = req.GuildName.Trim();
        var costType = guilds.Info("GuildCreationCostType", MoneyId.Copper);
        var costValue = guilds.Info("GuildCreationCostCount", 50000);

        if (ctx.Session.CharacterId is not { } characterId)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        if (await guilds.CharacterAsync(characterId) is not { } founder)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        if (await guilds.MemberAsync(characterId) is not null)
        {
            return GuildService.ErrorResult(PacketError.GuildAlreadyExistGuild);
        }

        if (founder.Level < guilds.Info("GuildCreationLevel", 1))
        {
            return GuildService.ErrorResult(PacketError.GuildSmallLevel);
        }

        if (NameError(name) is { } nameError)
        {
            return GuildService.ErrorResult(nameError);
        }

        if (await guildLifecycle.NameTakenAsync(name))
        {
            return GuildService.ErrorResult(PacketError.GuildAlreadyExistGuildName);
        }

        if (await inventory.AddCurrencyAsync(characterId, costType, -costValue) is not { } cost)
        {
            return GuildService.ErrorResult(PacketError.GuildSmallCost);
        }

        await FoundAsync(ctx, founder, name, cost, req, reply);

        return 0;
    }

    private static PacketError? NameError(string name)
    {
        if (name.Length < MinNameLength)
        {
            return PacketError.GuildTooShortGuildName;
        }

        if (name.Length > MaxNameLength)
        {
            return PacketError.GuildTooLongGuildName;
        }

        return GuildLifecycleService.ValidName(name) ? null : PacketError.GuildCanNotUseSpecialCharacter;
    }

    private async Task FoundAsync(
        PacketContext ctx,
        Founder founder,
        string name,
        _cost_info cost,
        CLIENT_GAME_GUILD_CREATION req,
        GAME_CLIENT_GUILD_CREATION reply)
    {
        var guild = await guildLifecycle.CreateAsync(founder, name, (int)req.GuildMark, (int)req.GuildMarkEdge);
        await guilds.SaveAsync();
        var master = (await guilds.MemberAsync(founder.Id))!;

        reply.GuildInfo = await guildViews.InfoAsync(guild);
        reply.CostInfo = cost;
        reply.AuthList.AddRange(guilds.Authorities(master));
        await ctx.SendAsync(PacketType.GameClientGuildCreation, reply);

        await fieldIdentity.GuildJoinedAsync(founder.Id, guild);
    }
}
