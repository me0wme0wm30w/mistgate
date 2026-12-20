using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SELECTED_GUILD_INFO ->
/// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_SELECTED_GUILD_INFO: status + registered guild uids.
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentWorldwarSelectedGuildInfo)]
public sealed class ReqGuildTournamentWorldwarSelectedGuildInfoHandler(GuildTournamentEntryService entries)
    : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SELECTED_GUILD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SELECTED_GUILD_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_SELECTED_GUILD_INFO
        {
            GuildTournamentInfo = entries.TournamentInfo(),
        };

        var registered = await entries.EntriesAsync();
        var selectedGuilds = registered.Select(
            entry => new _guild_tournament_selected_guild_info { GuildUid = (ulong)entry.GuildId });
        reply.GuildTournamentSelectedGuildInfoList.AddRange(selectedGuilds);

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentWorldwarSelectedGuildInfo, reply);
    }
}
