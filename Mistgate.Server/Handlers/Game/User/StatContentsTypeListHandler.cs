using Mistgate.Game.Stats;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_STAT_CONTENTS_TYPE_LIST {stat_contents_type_list} -> GAME_CLIENT_STAT_CONTENTS_TYPE_LIST. Unused by the
/// current
/// client (it never sends the request and ignores the reply). Kept as a harmless read: every stat each requested
/// stat-source id (STATUS_INFO.InfoValueAdd, <see cref="StatContentsMap.SourceIds"/>) contributes, from
/// <see cref="StatBreakdownService"/>.
/// </summary>
[NoServerEffect("The client never sends 60211 and ignores the reply 17536; a read-only answer.")]
[Packet(PacketType.ClientGameStatContentsTypeList)]
public sealed class StatContentsTypeListHandler(StatBreakdownService breakdown, GameTables data)
    : PacketHandler<CLIENT_GAME_STAT_CONTENTS_TYPE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_STAT_CONTENTS_TYPE_LIST req)
    {
        var reply = new GAME_CLIENT_STAT_CONTENTS_TYPE_LIST();

        if (ctx.Session.CharacterId is not { } characterId
            || await breakdown.SharesAsync(characterId) is not { } shares)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
            await ctx.SendAsync(PacketType.GameClientStatContentsTypeList, reply);
            return;
        }

        var wantedSources = req.StatContentsTypeList
            .Intersect(StatContentsMap.SourceIds(data))
            .ToHashSet();

        var stats = shares.BySource.Keys
            .Where(key => wantedSources.Contains(key.Source))
            .Select(key => key.StatusId)
            .Distinct();

        if (await breakdown.RowsAsync(characterId, stats) is { } rows)
        {
            reply.StatContentsList.AddRange(rows.Where(row => wantedSources.Contains(row.StatContentsId)));
        }

        await ctx.SendAsync(PacketType.GameClientStatContentsTypeList, reply);
    }
}
