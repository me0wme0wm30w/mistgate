using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_WORLD_REQ_GUILD_TOURNAMENT_APPLICATION ->
/// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_APPLICATION: register the guild (master / vice, RequestValueGuildDevId level, only
/// while the application phase runs).
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentWorldwarApplication)]
public sealed class ReqGuildTournamentWorldwarApplicationHandler(
    GuildService guilds,
    GuildTournamentEntryService entries) : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_APPLICATION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_APPLICATION req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_APPLICATION
        {
            GuildTournamentStatus = entries.TournamentInfo().GuildTournamentStatus,
        };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else
        {
            reply.Result = GuildService.ErrorResult(await entries.ApplyAsync(guild, member));

            if (await entries.EntryAsync(guild.Id) is { } entry)
            {
                reply.IsApplied = true;
                reply.Num = entry.Num;
            }
        }

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentWorldwarApplication, reply);
    }
}
