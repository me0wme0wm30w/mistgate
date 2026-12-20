using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>CLIENT_WORLD_GUILD_OPTION_LIST -> WORLD_CLIENT_GUILD_OPTION_LIST. Stored guild settings.</summary>
[Packet(PacketType.ClientWorldGuildOptionList)]
public sealed class GuildOptionListHandler(GuildService guilds) : PacketHandler<CLIENT_WORLD_GUILD_OPTION_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_OPTION_LIST req)
    {
        var response = new WORLD_CLIENT_GUILD_OPTION_LIST();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else
        {
            var options = await guilds.Db.Set<GuildOption>()
                .Where(option => option.GuildId == guild.Id)
                .ToListAsync();

            response.GuildOptionList.AddRange(options.Select(option => new _guild_option
            {
                OptionType = (uint)option.OptionType,
                OptionValue = (uint)option.Value,
            }));
        }

        await ctx.SendAsync(PacketType.WorldClientGuildOptionList, response);
    }
}
