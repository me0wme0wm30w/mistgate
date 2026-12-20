using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Domain.Quests;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// Makes request quests known ("Found a new request"): a request becomes known once its open condition holds and stays
/// known (stored per character). Checked when the quest list is loaded and after what may open a request: a quest or
/// Mystery step finished, a level gained, a stage entered, and the item use / gather / kill a few requests wait for.
/// A request found during play is announced with GAME_CLIENT_ADD_QUEST_REQUEST {index, state 0, seq = RequestIndex}.
/// </summary>
public sealed class RequestDiscoveryService(
    GameDbContext db,
    RequestQuestRegistry requests,
    QuestTable table,
    ContentProgressService progress,
    WorldService world)
{
    /// <summary>The state a known but not yet accepted request is listed and announced with.</summary>
    public const int KnownState = (int)QuestState.None;

    /// <summary>Make every request whose open condition now holds known; announce the new ones when asked.</summary>
    public async Task<List<RequestQuest>> DiscoverAsync(PacketContext? ctx, long characterId, bool announce = true)
    {
        var facts = await FactsAsync(characterId);
        var rules = new RequestOpenRules(requests, table);

        var opened = requests.All
            .Where(request => !facts.Found.Contains(request.RequestId) && !facts.Taken(request.RequestId))
            .Where(request => rules.IsOpen(request, facts))
            .ToList();

        await RememberAsync(ctx, characterId, opened, announce);

        return opened;
    }

    /// <summary>An event a request may wait for (item used, object gathered, monster killed) happened.</summary>
    public async Task OnEventAsync(PacketContext? ctx, long characterId, RequestOpenCondition condition, long value)
    {
        var waiting = requests.WaitingFor(condition, value);
        if (waiting.Count == 0)
        {
            return;
        }

        var facts = await FactsAsync(characterId);
        var opened = waiting
            .Where(request => !facts.Found.Contains(request.RequestId) && !facts.Taken(request.RequestId))
            .ToList();

        await RememberAsync(ctx, characterId, opened, announce: true);
    }

    /// <summary>Ids of the requests known to the character.</summary>
    public async Task<HashSet<int>> KnownAsync(long characterId)
    {
        var rows = await progress.ListAsync(characterId, ContentKinds.RequestFound);

        return rows.Select(row => (int)row.Key).ToHashSet();
    }

    public static GAME_CLIENT_ADD_QUEST_REQUEST Added(RequestQuest request, int state)
    {
        return new GAME_CLIENT_ADD_QUEST_REQUEST
        {
            QuestIndex = request.RequestId,
            State = state,
            Seq = request.RequestIndex,
        };
    }

    private async Task<RequestFacts> FactsAsync(long characterId)
    {
        var level = await db.Characters
            .Where(character => character.Id == characterId)
            .Select(character => character.Level)
            .FirstOrDefaultAsync();

        var quests = await db.Quests
            .AsNoTracking()
            .Where(quest => quest.CharacterId == characterId)
            .ToListAsync();

        var stageId = world.Find(characterId) is { } player ? world.ZoneOf(player)?.StageId ?? 0 : 0;
        var byIndex = quests
            .GroupBy(quest => quest.QuestIndex)
            .ToDictionary(group => group.Key, group => group.First());

        return new RequestFacts(level, stageId, byIndex, await KnownAsync(characterId));
    }

    private async Task RememberAsync(PacketContext? ctx, long characterId, List<RequestQuest> opened, bool announce)
    {
        if (opened.Count == 0)
        {
            return;
        }

        var now = UnixTime.Now;
        foreach (var request in opened)
        {
            var found = await progress.GetAsync(characterId, ContentKinds.RequestFound, request.RequestId);
            found.Time = now;
            ContentProgressService.Touch(found);
        }

        await db.SaveChangesAsync();

        var session = ctx is not null && ctx.Session.CharacterId == characterId
            ? ctx.Session
            : world.Find(characterId)?.Session;
        if (!announce || session is null)
        {
            return;
        }

        foreach (var request in opened)
        {
            await session.SendAsync(Added(request, KnownState));
        }
    }
}
