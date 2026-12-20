using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// Request quests (QUEST_REQUEST): a known request is accepted from its client NPC (the side-quest accept), counted by
/// the same mission objectives as any quest, and handed in once its objective is done for its EXP, gold, currency and
/// per-class item rewards (GAME_CLIENT_ENDQUEST_REQUEST). Only <see cref="Slots"/> request can be in progress at a time:
/// accepting another abandons the one in progress. A request whose objective is done is no longer in progress: it waits
/// for its reward ("Claim the request reward") and is kept until it is handed in. An abandoned request stays known and can be accepted again; a
/// finished one is done for good (the table has no repeat or reset column).
/// </summary>
public sealed class RequestQuestService(
    GameDbContext db,
    RequestQuestRegistry requests,
    QuestLogService questLog,
    QuestService quests,
    RequestDiscoveryService discovery)
{
    /// <summary>
    /// Requests in progress at once. The in-game guide says requests, unlike missions, are carried out one at a time;
    /// no table row raises the "requests simultaneously in progress" stat.
    /// </summary>
    public const int Slots = 1;

    /// <summary>Accept a known request. Returns false when it is unknown, not yet known, taken or finished.</summary>
    public async Task<bool> AcceptAsync(PacketContext ctx, long characterId, int requestId)
    {
        if (requests.Get(requestId) is not { } request)
        {
            return false;
        }

        await discovery.DiscoverAsync(ctx, characterId, announce: false);
        var known = await discovery.KnownAsync(characterId);
        if (!known.Contains(requestId) || await questLog.FindAsync(characterId, requestId) is not null)
        {
            return false;
        }

        await AbandonToMakeRoomAsync(ctx, characterId);

        if (!await questLog.AcceptAsync(characterId, requestId, QuestTable.RequestQuestType))
        {
            return false;
        }

        await ctx.SendAsync(RequestDiscoveryService.Added(request, (int)QuestState.InProgress));

        // A position objective may already be met where the player stands.
        await quests.OnStageEnteredAsync(ctx, characterId);

        return true;
    }

    /// <summary>Hand a request in: only once its objective is done. Replies GAME_CLIENT_ENDQUEST_REQUEST.</summary>
    public async Task TurnInAsync(PacketContext ctx, long characterId, int requestId)
    {
        QuestEndResult? result = null;
        if (await questLog.IsObjectiveDoneAsync(characterId, requestId))
        {
            result = await quests.CompleteAsync(ctx, characterId, requestId, pushEnd: false);
        }

        await ctx.SendAsync(RequestReplies.End(requestId, result));
    }

    /// <summary>
    /// The request part of the quest list: every known or taken request with its state (0 known, 1 in progress,
    /// 2 objective done), the finished ones by index and the open ones with their progress.
    /// </summary>
    public async Task FillAsync(PacketContext ctx, long characterId, GAME_CLIENT_CHARACTER_SUB_QUEST reply)
    {
        await discovery.DiscoverAsync(ctx, characterId, announce: false);

        var known = await discovery.KnownAsync(characterId);
        var taken = await TakenAsync(characterId);
        var takenIds = taken.Select(quest => quest.QuestIndex).ToHashSet();

        reply.EndReqquestIndexs.AddRange(taken
            .Where(quest => quest.State == QuestState.Completed)
            .Select(quest => quest.QuestIndex));

        var open = taken.Where(quest => quest.State != QuestState.Completed).ToList();
        reply.ActiveQuestinfos.AddRange(open.Select(questLog.ToWire));
        reply.RequestQuestInfos.AddRange(open.Select(quest => Info(quest.QuestIndex, (int)quest.State)));
        reply.RequestQuestInfos.AddRange(known
            .Where(requestId => !takenIds.Contains(requestId))
            .Select(requestId => Info(requestId, RequestDiscoveryService.KnownState)));
    }

    private _request_quest_info Info(int requestId, int state)
    {
        return new _request_quest_info
        {
            QuestIndex = requestId,
            State = state,
            Seq = requests.Get(requestId)?.RequestIndex ?? 1,
        };
    }

    private Task<List<CharacterQuest>> TakenAsync(long characterId)
    {
        return db.Quests
            .AsNoTracking()
            .Where(quest => quest.CharacterId == characterId && quest.QuestType == QuestTable.RequestQuestType)
            .ToListAsync();
    }

    /// <summary>
    /// Changing requests abandons the one in progress ("the existing one will automatically be abandoned"); a request
    /// whose objective is done keeps its unclaimed reward and is not abandoned.
    /// </summary>
    private async Task AbandonToMakeRoomAsync(PacketContext ctx, long characterId)
    {
        var inProgress = await db.Quests
            .Where(quest => quest.CharacterId == characterId
                && quest.QuestType == QuestTable.RequestQuestType
                && quest.State == QuestState.InProgress)
            .OrderBy(quest => quest.UpdatedAt)
            .ToListAsync();

        var abandoned = inProgress.Take(Math.Max(0, inProgress.Count - Slots + 1)).ToList();
        if (abandoned.Count == 0)
        {
            return;
        }

        db.Quests.RemoveRange(abandoned);
        await db.SaveChangesAsync();
        await quests.RefreshArrivalsAsync(characterId);

        foreach (var quest in abandoned)
        {
            await ctx.SendAsync(PacketType.GameClientCancelSubquest, RequestReplies.Abandoned(quest.QuestIndex));
        }
    }
}
