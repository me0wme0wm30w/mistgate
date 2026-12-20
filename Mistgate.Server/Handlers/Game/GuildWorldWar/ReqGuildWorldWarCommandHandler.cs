using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWorldWar;

/// <summary>
/// CLIENT_GAME_REQ_GUILD_WORLD_WAR_COMMAND (62002) -> GAME_CLIENT_ACK_GUILD_WORLD_WAR_COMMAND (59503): a commander
/// (Can_War authority) places / removes a command mark on the world-war map; the other online clan members get
/// GAME_CLIENT_NTF_GUILD_WORLD_WAR_COMMAND (59504). Same rules as REQ_GUILD_WAR_COMMAND (60463): marks only need the clan.
/// The world war (cross-server guild tournament) exists in the protocol only as packet ids: no messages of its own, the
/// client neither sends nor handles them and no table defines it. The request carries its guild-war twin's message
/// (CLIENT_GAME_REQ_GUILD_WAR_COMMAND) and the reply goes out on the world-war ack id with the twin's reply message. No
/// world war is scheduled (Game.GuildWars has no world-war kind), so it answers as a world war that is not running.
/// </summary>
[Packet(PacketType.ClientGameReqGuildWorldWarCommand)]
public sealed class ReqGuildWorldWarCommandHandler(GuildService guilds)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_WAR_COMMAND>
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

        await ctx.SendAsync(PacketType.GameClientAckGuildWorldWarCommand, reply);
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
            PacketType.GameClientNtfGuildWorldWarCommand,
            notify,
            except: member.CharacterId);

        return 0;
    }
}
