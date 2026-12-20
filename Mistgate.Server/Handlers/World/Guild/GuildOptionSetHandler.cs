using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_OPTION_SET -> WORLD_CLIENT_GUILD_OPTION_SET. Save guild settings (managers only).
/// </summary>
[Packet(PacketType.ClientWorldGuildOptionSet)]
public sealed class GuildOptionSetHandler(GuildService guilds) : PacketHandler<CLIENT_WORLD_GUILD_OPTION_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_OPTION_SET req)
    {
        var response = new WORLD_CLIENT_GUILD_OPTION_SET();
        response.OptionInfo.AddRange(req.OptionInfo);

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Member"))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }
        else if (req.OptionInfo.Any(option => option.OptionType == 0))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildInvalidGuildOptionType);
        }
        else
        {
            await SaveOptionsAsync(guild.Id, req);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildOptionSet, response);
    }

    private async Task SaveOptionsAsync(long guildId, CLIENT_WORLD_GUILD_OPTION_SET req)
    {
        var optionSet = guilds.Db.Set<GuildOption>();
        var existing = await optionSet.Where(option => option.GuildId == guildId).ToListAsync();

        foreach (var requested in req.OptionInfo)
        {
            var stored = existing.FirstOrDefault(option => option.OptionType == (int)requested.OptionType);
            if (stored is null)
            {
                optionSet.Add(new GuildOption
                {
                    GuildId = guildId,
                    OptionType = (int)requested.OptionType,
                    Value = (int)requested.OptionValue,
                });
            }
            else
            {
                stored.Value = (int)requested.OptionValue;
            }
        }

        await guilds.SaveAsync();
    }
}
