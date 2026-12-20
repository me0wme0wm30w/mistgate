using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournament;

/// <summary>
/// CLIENT_WORLD_REQ_GUILD_TOURNAMENT_BATTLE_INFO -> WORLD_CLIENT_ACK_GUILD_TOURNAMENT_BATTLE_INFO: my guild's running
/// match (guilds, combat points, scores, fighters inside).
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentBattleInfo)]
public sealed class ReqGuildTournamentBattleInfoHandler(GuildTournamentViewService views)
    : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_BATTLE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_BATTLE_INFO req)
    {
        var battleInfo = await views.BattleInfoAsync(ctx.Session.CharacterId);

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentBattleInfo, battleInfo);
    }
}
