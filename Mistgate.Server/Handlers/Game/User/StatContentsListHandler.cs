using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_STAT_CONTENTS_LIST {stat_id_list} (sender: the clicked STATUS row's InfoViewRate ids) ->
/// GAME_CLIENT_STAT_CONTENTS_LIST {result, [stat_id, stat_contents_id, stat_value]}. stat_contents_id is a stat-source
/// id
/// from STATUS_INFO.InfoValueAdd (1 Level, 2 Equipment, 6 Spirit...), never STATUS_INFO.ContentsId (a CONTENTS_OPEN id
/// for the UI only). One entry per requested stat and source that raises it (<see cref="StatBreakdownService"/>).
/// </summary>
[Packet(PacketType.ClientGameStatContentsList)]
public sealed class StatContentsListHandler(StatBreakdownService breakdown)
    : PacketHandler<CLIENT_GAME_STAT_CONTENTS_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_STAT_CONTENTS_LIST req)
    {
        var reply = new GAME_CLIENT_STAT_CONTENTS_LIST();

        if (ctx.Session.CharacterId is not { } characterId
            || await breakdown.RowsAsync(characterId, req.StatIdList) is not { } rows)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            reply.StatContentsList.AddRange(rows);
        }

        await ctx.SendAsync(PacketType.GameClientStatContentsList, reply);
    }
}
