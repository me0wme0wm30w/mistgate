using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_PK_HISTORY_LIST -> GAME_CLIENT_PK_HISTORY_LIST: one page of PvP history plus today's kill/death counts.
/// </summary>
[Packet(PacketType.ClientGamePkHistoryList)]
public sealed class PkHistoryListHandler(PlayerKillService playerKill) : PacketHandler<CLIENT_GAME_PK_HISTORY_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_HISTORY_LIST req)
    {
        var reply = new GAME_CLIENT_PK_HISTORY_LIST
        {
            HistoryPage = (uint)Math.Max(0, req.HistoryPage),
            MaxNumPerPage = PlayerKillService.HistoryPageSize,
        };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var (page, profile) = await playerKill.HistoryAsync(characterId, req.HistoryPage);
            reply.PkHistoryInfo.AddRange(page);
            reply.DailyKillCount = (uint)profile.DailyKillCount;
            reply.DailyDeathCount = (uint)profile.DailyDeathCount;
        }

        await ctx.SendAsync(PacketType.GameClientPkHistoryList, reply);
    }
}
