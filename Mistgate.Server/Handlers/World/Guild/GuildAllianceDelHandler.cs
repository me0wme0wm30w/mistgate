using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_ALLIANCE_DEL -> WORLD_CLIENT_GUILD_ALLIANCE_DEL. Break an alliance (both sides).
/// </summary>
[Packet(PacketType.ClientWorldGuildAllianceDel)]
public sealed class GuildAllianceDelHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_ALLIANCE_DEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_ALLIANCE_DEL req)
    {
        var response = new WORLD_CLIENT_GUILD_ALLIANCE_DEL { TargetGuildUid = req.TargetGuildUid };
        var targetId = (long)req.TargetGuildUid;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Diplomacy"))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }
        else if (!await diplomacy.IsAlliedAsync(guild.Id, targetId))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildAllianceNotAlliance);
        }
        else
        {
            await BreakAllianceAsync(guild, targetId);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildAllianceDel, response);
    }

    private async Task BreakAllianceAsync(Domain.Guilds.Guild guild, long targetId)
    {
        if (await diplomacy.FindAsync(guild.Id, targetId, GuildRelationKind.Alliance) is { } ourSide)
        {
            diplomacy.Remove(ourSide);
        }

        if (await diplomacy.FindAsync(targetId, guild.Id, GuildRelationKind.Alliance) is { } theirSide)
        {
            diplomacy.Remove(theirSide);
        }

        await guilds.SaveAsync();

        var target = await guilds.FindAsync(targetId);

        var brokenForUs = new GAME_CLIENT_GUILD_ALLIANCE_DEL_BROADCAST
        {
            TargetGuildUid = (ulong)targetId,
            AllianceGuildName = target?.Name ?? "",
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildAllianceDelBroadcast, brokenForUs);

        var brokenForTarget = new GAME_CLIENT_GUILD_ALLIANCE_DEL_BROADCAST
        {
            TargetGuildUid = (ulong)guild.Id,
            AllianceGuildName = guild.Name,
        };
        await guilds.BroadcastAsync(targetId, PacketType.GameClientGuildAllianceDelBroadcast, brokenForTarget);
    }
}
