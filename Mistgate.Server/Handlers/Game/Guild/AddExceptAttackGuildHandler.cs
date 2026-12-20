using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_ADD_EXCEPT_ATTACK_GUILD (60355) -> GAME_CLIENT_ADD_EXCEPT_ATTACK_GUILD. Exclude a guild from our
/// attacks.
/// </summary>
[Packet(PacketType.ClientGameAddExceptAttackGuild)]
public sealed class AddExceptAttackGuildHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_GAME_ADD_EXCEPT_ATTACK_GUILD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ADD_EXCEPT_ATTACK_GUILD req)
    {
        var reply = new GAME_CLIENT_ADD_EXCEPT_ATTACK_GUILD { TargetGuildUid = req.TargetGuildUid };
        reply.Result = await AddAsync(ctx, req, reply);

        await ctx.SendAsync(PacketType.GameClientAddExceptAttackGuild, reply);
    }

    private async Task<int> AddAsync(
        PacketContext ctx,
        CLIENT_GAME_ADD_EXCEPT_ATTACK_GUILD req,
        GAME_CLIENT_ADD_EXCEPT_ATTACK_GUILD reply)
    {
        var targetId = (long)req.TargetGuildUid;
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_War"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (targetId == guild.Id || await guilds.FindAsync(targetId) is not { } target)
        {
            return GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }

        if (await diplomacy.FindAsync(guild.Id, targetId, GuildRelationKind.ExceptAttack) is not null)
        {
            return GuildService.ErrorCode(PacketError.GuildExceptAttackAlreadyAdd);
        }

        var exceptionCount = await diplomacy.CountFromAsync(guild.Id, GuildRelationKind.ExceptAttack);
        if (exceptionCount >= guilds.Info("ExceptAttack_Guild_MaxCount", 50))
        {
            return GuildService.ErrorCode(PacketError.GuildExceptAttackCountMax);
        }

        diplomacy.Add(guild.Id, targetId, GuildRelationKind.ExceptAttack);
        await guilds.SaveAsync();
        reply.TargetWorldId = target.WorldId;

        return 0;
    }
}
