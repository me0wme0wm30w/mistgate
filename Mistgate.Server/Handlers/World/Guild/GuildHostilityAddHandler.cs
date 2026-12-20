using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_HOSTILITY_ADD -> WORLD_CLIENT_GUILD_HOSTILITY_ADD. Declare hostility (costs guild funds, lasts
/// GuildHostilityDeclareTimeHour).
/// </summary>
[Packet(PacketType.ClientWorldGuildHostilityAdd)]
public sealed class GuildHostilityAddHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_HOSTILITY_ADD>
{
    private const int DefaultDeclareCostType = 91;
    private const int DefaultDeclareCost = 1000;
    private const int DefaultDeclareHours = 168;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_HOSTILITY_ADD req)
    {
        var response = new WORLD_CLIENT_GUILD_HOSTILITY_ADD { TargetGuildUid = req.TargetGuildUid };
        var targetId = (long)req.TargetGuildUid;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Diplomacy"))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }
        else if (targetId == guild.Id || await guilds.FindAsync(targetId) is not { } target)
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }
        else
        {
            var error = await ValidateAndPayAsync(guild, targetId);
            if (error != PacketError.None)
            {
                response.Result = GuildService.ErrorCode(error);
            }
            else
            {
                response.RemainTime = await DeclareAsync(guild, target);
            }
        }

        await ctx.SendAsync(PacketType.WorldClientGuildHostilityAdd, response);
    }

    /// <summary>Checks the relation rules in order; the guild funds are only spent once they all pass.</summary>
    private async Task<PacketError> ValidateAndPayAsync(Domain.Guilds.Guild guild, long targetId)
    {
        if (await diplomacy.IsAlliedAsync(guild.Id, targetId))
        {
            return PacketError.GuildHostilityTargetIsAlliance;
        }

        if (await diplomacy.HostilityAsync(guild.Id, targetId) is not null)
        {
            return PacketError.GuildAlreadyHostility;
        }

        if (await diplomacy.CountFromAsync(guild.Id, GuildRelationKind.Hostility) >= guilds.MaxDeclaration(guild.Level))
        {
            return PacketError.GuildHostilityDeclareCountMax;
        }

        var costType = guilds.Info("GuildHostilityDeclareGuildMoneyId", DefaultDeclareCostType);
        var cost = guilds.Info("GuildHostilityDeclareGuildMoneyValue", DefaultDeclareCost);
        if (await guilds.AddCurrencyAsync(guild.Id, costType, -cost) is null)
        {
            return PacketError.GuildNotEnoughCost;
        }

        return PacketError.None;
    }

    private async Task<int> DeclareAsync(Domain.Guilds.Guild guild, Domain.Guilds.Guild target)
    {
        var hours = guilds.Info("GuildHostilityDeclareTimeHour", DefaultDeclareHours);
        var relation = diplomacy.Add(guild.Id, target.Id, GuildRelationKind.Hostility, DateTime.UtcNow.AddHours(hours));
        await guilds.SaveAsync();

        var remainSeconds = GuildDiplomacyService.RemainSeconds(relation);

        var declaredByUs = new GAME_CLIENT_GUILD_HOSTILITY_ADD_MEMBER_BROADCAST
        {
            TargetNameUiInfo = GuildService.NameUi(target),
            IsMyGuildDeclare = true,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildHostilityAddMemberBroadcast, declaredByUs);

        var declaredOnTarget = new GAME_CLIENT_GUILD_HOSTILITY_ADD_MEMBER_BROADCAST
        {
            TargetNameUiInfo = GuildService.NameUi(guild),
            IsMyGuildDeclare = false,
        };
        await guilds.BroadcastAsync(target.Id, PacketType.GameClientGuildHostilityAddMemberBroadcast, declaredOnTarget);

        return remainSeconds;
    }
}
