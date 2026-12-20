using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarCommon;

/// <summary>
/// CLIENT_GAME_REQ_GUILD_WAR_COMMAND (60610) -> GAME_CLIENT_ACK_GUILD_WAR_COMMAND. A commander (war authority) places /
/// removes a command mark on the war map; every online guild member gets GAME_CLIENT_NTF_GUILD_WAR_COMMAND.
/// </summary>
[Packet(PacketType.ClientGameReqGuildWarCommand)]
public sealed class ReqGuildWarCommandHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_REQ_GUILD_WAR_COMMAND>
{
    private const int MaxMessageLength = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_WAR_COMMAND req)
    {
        var reply = new GAME_CLIENT_ACK_GUILD_WAR_COMMAND
        {
            CommandUpdateKind = req.CommandUpdateKind,
            CommandInfo = req.CommandInfo ?? new _guild_war_board_command_info(),
        };
        reply.Result = await Command(ctx, req, reply.CommandInfo);

        await ctx.SendAsync(PacketType.GameClientAckGuildWarCommand, reply);
    }

    private async Task<uint> Command(
        PacketContext ctx,
        CLIENT_GAME_REQ_GUILD_WAR_COMMAND req,
        _guild_war_board_command_info commandInfo)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorResult(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_War"))
        {
            return GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }

        if (commandInfo.Message.Length > MaxMessageLength)
        {
            return GuildService.ErrorResult(PacketError.GuildWrongString);
        }

        var notify = new GAME_CLIENT_NTF_GUILD_WAR_COMMAND
        {
            CommandUpdateKind = req.CommandUpdateKind,
            CommandInfo = commandInfo,
        };
        await guilds.BroadcastAsync(
            guild.Id,
            PacketType.GameClientNtfGuildWarCommand,
            notify,
            except: member.CharacterId);

        return 0;
    }
}
