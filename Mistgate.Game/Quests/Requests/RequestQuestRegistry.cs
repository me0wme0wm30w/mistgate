using Mistgate.GameData;

namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// The request quests of QUEST_REQUEST (one per RequestId), by id and by the key other rows name them with
/// (RequestId + RequestIndex) and by the event that opens them.
/// </summary>
public sealed class RequestQuestRegistry(GameTables data)
{
    private readonly Lazy<Dictionary<int, RequestQuest>> _byId = new(() => Load(data));

    private readonly Lazy<Dictionary<long, RequestQuest>> _byKey = new(() => Load(data).Values
        .GroupBy(request => request.Key)
        .ToDictionary(group => group.Key, group => group.First()));

    private readonly Lazy<ILookup<(RequestOpenCondition, long), RequestQuest>> _byCondition = new(() => Load(data).Values
        .ToLookup(request => (request.OpenCondition, request.OpenValue)));

    public IReadOnlyCollection<RequestQuest> All => _byId.Value.Values;

    public RequestQuest? Get(int requestId) => _byId.Value.GetValueOrDefault(requestId);

    /// <summary>The request a RequestId + RequestIndex key names (null when none does).</summary>
    public RequestQuest? ByKey(long key) => _byKey.Value.GetValueOrDefault(key);

    /// <summary>The requests an event opens: an item use, a gather or a kill of <paramref name="value"/>.</summary>
    public IReadOnlyList<RequestQuest> WaitingFor(RequestOpenCondition condition, long value) =>
        _byCondition.Value[(condition, value)].ToList();

    public bool IsRequest(int questIndex) => _byId.Value.ContainsKey(questIndex);

    private static Dictionary<int, RequestQuest> Load(GameTables data)
    {
        return data.Table("QUEST_REQUEST").Rows
            .Where(row => row.Int("RequestId") > 0)
            .Select(row => new RequestQuest(
                row.Int("RequestId"),
                Math.Max(1, row.Int("RequestIndex")),
                row.Int("RequestGetStageId"),
                (RequestOpenCondition)row.Int("RequestOpenCondition"),
                row.Long("RequestOpenConditionValue")))
            .GroupBy(request => request.RequestId)
            .ToDictionary(group => group.Key, group => group.First());
    }
}
