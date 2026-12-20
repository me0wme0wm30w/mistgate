using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COMMAND_MARK_SET (60570) -> GAME_CLIENT_GUILD_COMMAND_MARK_SET. A commander marks a target player
/// for the whole guild (idx 0 clears); the result is broadcast to every online member.
/// </summary>
[Packet(PacketType.ClientGameGuildCommandMarkSet)]
public sealed class GuildCommandMarkSetHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_GUILD_COMMAND_MARK_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COMMAND_MARK_SET req)
    {
        var reply = new GAME_CLIENT_GUILD_COMMAND_MARK_SET
        {
            CommandMarkIdx = req.CommandMarkIdx,
            TargetUid = req.TargetUid,
        };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            await FailAsync(ctx, reply, PacketError.GuildNotMember);
            return;
        }

        if (!guilds.Can(member, "Can_War"))
        {
            await FailAsync(ctx, reply, PacketError.GuildNotAuthority);
            return;
        }

        var targetId = (long)req.TargetUid;
        var target = req.TargetUid == 0 ? null : await guilds.CharacterAsync(targetId);
        if (req.TargetUid != 0 && target is null)
        {
            await FailAsync(ctx, reply, PacketError.GuildNotExistUser);
            return;
        }

        var sameMark = req.CommandMarkIdx != 0
            && guild.CommandMarkIdx == req.CommandMarkIdx
            && guild.CommandMarkTargetId == targetId;
        if (sameMark)
        {
            await FailAsync(ctx, reply, PacketError.GuildCommandMarkAlreadyTarget);
            return;
        }

        reply.GuildUid = (ulong)guild.Id;
        reply.DelCommandMarkIdx = guild.CommandMarkIdx != req.CommandMarkIdx ? guild.CommandMarkIdx : 0;
        reply.TargetName = target?.Name ?? "";

        guild.CommandMarkIdx = req.CommandMarkIdx;
        guild.CommandMarkTargetId = targetId;
        guild.CommandMarkTargetName = reply.TargetName;
        await guilds.SaveAsync();

        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildCommandMarkSet, reply);
    }

    private static Task FailAsync(PacketContext ctx, GAME_CLIENT_GUILD_COMMAND_MARK_SET reply, PacketError error)
    {
        reply.Result = GuildService.ErrorCode(error);

        return ctx.SendAsync(PacketType.GameClientGuildCommandMarkSet, reply);
    }
}
