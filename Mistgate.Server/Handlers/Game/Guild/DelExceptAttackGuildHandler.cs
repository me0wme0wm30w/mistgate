using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_DEL_EXCEPT_ATTACK_GUILD (60356) -> GAME_CLIENT_DEL_EXCEPT_ATTACK_GUILD. Remove an attack exception.
/// </summary>
[Packet(PacketType.ClientGameDelExceptAttackGuild)]
public sealed class DelExceptAttackGuildHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_GAME_DEL_EXCEPT_ATTACK_GUILD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEL_EXCEPT_ATTACK_GUILD req)
    {
        var reply = new GAME_CLIENT_DEL_EXCEPT_ATTACK_GUILD();
        reply.Result = await RemoveAsync(ctx, req, reply);

        await ctx.SendAsync(PacketType.GameClientDelExceptAttackGuild, reply);
    }

    private async Task<int> RemoveAsync(
        PacketContext ctx,
        CLIENT_GAME_DEL_EXCEPT_ATTACK_GUILD req,
        GAME_CLIENT_DEL_EXCEPT_ATTACK_GUILD reply)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_War"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        var targetId = (long)req.TargetGuildUid;
        if (await diplomacy.FindAsync(guild.Id, targetId, GuildRelationKind.ExceptAttack) is not { } relation)
        {
            return GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }

        diplomacy.Remove(relation);
        await guilds.SaveAsync();
        reply.TargetGuildUidList.Add(req.TargetGuildUid);

        return 0;
    }
}
