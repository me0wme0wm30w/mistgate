using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournament;

/// <summary>
/// CLIENT_WORLD_REQ_GUILD_TOURNAMENT_APPLICATION_INFO -> WORLD_CLIENT_ACK_GUILD_TOURNAMENT_APPLICATION_INFO: tournament
/// status and whether my guild is registered.
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentApplicationInfo)]
public sealed class ReqGuildTournamentApplicationInfoHandler(GuildService guilds, GuildTournamentEntryService entries)
    : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_APPLICATION_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_APPLICATION_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_APPLICATION_INFO
        {
            GuildTournamentStatus = entries.TournamentInfo().GuildTournamentStatus,
        };

        var mine = await guilds.MineAsync(ctx.Session.CharacterId);
        if (mine is (var guild, _) && await entries.EntryAsync(guild.Id) is { } entry)
        {
            reply.IsApplied = true;
            reply.Num = entry.Num;
        }

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentApplicationInfo, reply);
    }
}
