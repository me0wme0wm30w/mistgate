using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_HOSTILITY_DEL -> WORLD_CLIENT_GUILD_HOSTILITY_DEL. Withdraw our hostility declaration.
/// </summary>
[Packet(PacketType.ClientWorldGuildHostilityDel)]
public sealed class GuildHostilityDelHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_HOSTILITY_DEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_HOSTILITY_DEL req)
    {
        var response = new WORLD_CLIENT_GUILD_HOSTILITY_DEL { TargetGuildUid = req.TargetGuildUid };
        var targetId = (long)req.TargetGuildUid;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Diplomacy"))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }
        else if (await diplomacy.FindAsync(guild.Id, targetId, GuildRelationKind.Hostility) is not { } declaration)
        {
            // Only the declaring side can withdraw; tell the receiving side why it cannot.
            var declaredOnUs = await diplomacy.FindAsync(targetId, guild.Id, GuildRelationKind.Hostility) is not null;
            var error = declaredOnUs ? PacketError.GuildHostilityIsDeclareGuild : PacketError.GuildHostilityNotExist;
            response.Result = GuildService.ErrorResult(error);
        }
        else
        {
            await WithdrawAsync(guild, targetId, declaration, response);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildHostilityDel, response);
    }

    private async Task WithdrawAsync(
        Domain.Guilds.Guild guild,
        long targetId,
        GuildRelation declaration,
        WORLD_CLIENT_GUILD_HOSTILITY_DEL response)
    {
        diplomacy.Remove(declaration);
        await guilds.SaveAsync();

        var target = await guilds.FindAsync(targetId);
        if (target is not null)
        {
            response.TargetNameUiInfo = GuildService.NameUi(target);
        }

        var withdrawnByUs = new GAME_CLIENT_GUILD_HOSTILITY_DEL_MEMBER_BROADCAST
        {
            TargetGuildUid = (ulong)targetId,
            TargetNameUiInfo = response.TargetNameUiInfo ?? new _guild_name_ui_info(),
            DeclareGuildUid = (ulong)guild.Id,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildHostilityDelMemberBroadcast, withdrawnByUs);

        var withdrawnFromTarget = new GAME_CLIENT_GUILD_HOSTILITY_DEL_MEMBER_BROADCAST
        {
            TargetGuildUid = (ulong)guild.Id,
            TargetNameUiInfo = GuildService.NameUi(guild),
            DeclareGuildUid = (ulong)guild.Id,
        };
        await guilds.BroadcastAsync(
            targetId,
            PacketType.GameClientGuildHostilityDelMemberBroadcast,
            withdrawnFromTarget);
    }
}
