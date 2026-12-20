using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_CHANGE_PR -> WORLD_CLIENT_GUILD_CHANGE_PR. Change the guild introduction; all online members get
/// the update.
/// </summary>
[Packet(PacketType.ClientWorldGuildChangePr)]
public sealed class GuildChangePrHandler(GuildService guilds) : PacketHandler<CLIENT_WORLD_GUILD_CHANGE_PR>
{
    private const int MaxPrLength = 200;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_CHANGE_PR req)
    {
        var response = new WORLD_CLIENT_GUILD_CHANGE_PR { GuildPr = req.GuildPr };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Member"))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }
        else if (req.GuildPr.Length > MaxPrLength)
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildTooLongGuildPr);
        }
        else
        {
            guild.Pr = req.GuildPr;
            await guilds.SaveAsync();
            await guilds.BroadcastAsync(
                guild.Id,
                PacketType.WorldClientGuildChangePr,
                response,
                except: me.CharacterId);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildChangePr, response);
    }
}
