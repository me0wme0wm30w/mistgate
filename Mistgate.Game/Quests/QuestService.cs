using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Quests;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Items;
using Mistgate.Game.Quests.Requests;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// Quest state machine for the story line. A quest is one or more DataTable rows (its own row + the QuestId-0 rows
/// after it); the client runs them one at a time:
///   row r InProgress --count reaches Parameter1--> CHANGE_QUEST_COUNTER {count inside row} + COMPLETE_QUEST
///     client: plays row r's EndScript (skipped when empty or off-stage), then CLIENT_GAME_COMPLETE_QUEST
///   more rows: UPDATE_QUEST {quest, state = r + 2} -> the client moves on to row state-1 and plays row r+1's
///     StartScript.  Last row: END_QUEST rewards + next quest.
/// CharacterQuest.State is the server lifecycle (Completable = current row done, waiting for CLIENT_GAME_COMPLETE_QUEST);
/// CharacterQuest.CurrentCount is cumulative over the rows (see <see cref="QuestDef"/>). On the wire _character_quest
/// carries State = row + 1 and CurrentCount = count inside the row (<see cref="QuestLogService.ToWire"/>).
/// Request quests (<see cref="RequestQuestService"/>) are quests of this machine too; what finishes, advances or reaches
/// something here may make new requests known (<see cref="RequestDiscoveryService"/>).
/// </summary>
public sealed class QuestService(GameDbContext db, QuestTable table, QuestLogService questLog, ProgressionService progression,
    QuestArrivalRegistry arrivals, WorldService world, WarpService warps, MonsterDataRegistry monsters)
{
    private QuestTriggers? _triggers;

    private QuestActions? _actions;

    private QuestTriggers Triggers => _triggers ??= new QuestTriggers(this, db, table, arrivals, world, monsters);

    private QuestActions Actions => _actions ??= new QuestActions(this, questLog, table, world, warps);

    /// <summary>Add progress to the current row of an in-progress quest; the row completes when its count is reached.</summary>
    public async Task ProgressAsync(PacketContext ctx, long characterId, int questIndex, int amount = 1)
    {
        var quest = await questLog.FindAsync(characterId, questIndex);
        var questDef = table.Get(questIndex);
        if (quest is null || questDef is null || quest.State != QuestState.InProgress)
        {
            return;
        }

        var row = questDef.RowAt(quest.CurrentCount);
        var rowStart = questDef.RowStart(row);
        var rowEnd = questDef.RowEnd(row);

        // Progress never spills into the next row.
        quest.CurrentCount = Math.Clamp(quest.CurrentCount + Math.Max(1, amount), rowStart, rowEnd);
        quest.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var counter = new _packet_s_change_quest_counter
        {
            QuestIndex = questIndex,
            Count = quest.CurrentCount - rowStart,
            QuestType = quest.QuestType,
        };
        await ctx.SendAsync(PacketType.GameClientChangeQuestCounter, counter);

        if (quest.CurrentCount >= rowEnd)
        {
            await RowDoneAsync(ctx, quest, questDef, row);
        }
    }

    /// <summary>
    /// Objective of the current row done: Completable + GAME_CLIENT_COMPLETE_QUEST. The client plays the row's EndScript
    /// and answers CLIENT_GAME_COMPLETE_QUEST (-> <see cref="TurnInAsync"/>: next row or END_QUEST).
    /// </summary>
    public async Task MarkCompletableAsync(PacketContext ctx, long characterId, int questIndex)
    {
        var quest = await questLog.FindAsync(characterId, questIndex);
        var questDef = table.Get(questIndex);
        if (quest is null || questDef is null || quest.State == QuestState.Completed)
        {
            return;
        }

        await RowDoneAsync(ctx, quest, questDef, QuestLogService.CurrentRow(questDef, quest));
    }

    /// <summary>Mark a step complete, grant its rewards and start the next one.</summary>
    /// <param name="pushEnd">true when the server ends the step itself (push ENDQUEST_REQUEST); false when answering the
    /// client's own END_QUEST request (caller replies with END_QUEST).</param>
    public async Task<QuestEndResult?> CompleteAsync(PacketContext ctx, long characterId, int questIndex, bool pushEnd)
    {
        var quest = await questLog.FindAsync(characterId, questIndex);
        var questDef = table.Get(questIndex);
        var character = await db.Characters
            .Include(row => row.Currencies)
            .FirstOrDefaultAsync(row => row.Id == characterId);
        if (quest is null || questDef is null || character is null || quest.State == QuestState.Completed)
        {
            return null;
        }

        quest.State = QuestState.Completed;
        quest.CurrentCount = questDef.RequiredCount;
        quest.UpdatedAt = DateTime.UtcNow;

        var (costs, items) = QuestRewards.Grant(db, character, questDef);
        var next = await StartNextQuestAsync(characterId, questIndex);
        await db.SaveChangesAsync();
        await RefreshArrivalsAsync(characterId);

        // EXP is granted after saving: ProgressionService handles level-ups and pushes exp, level and stats.
        if (questDef.RewardExp > 0)
        {
            await progression.AddExpAsync(ctx, characterId, questDef.RewardExp);
        }

        await Triggers.OnQuestCompletedAsync(ctx, characterId, questIndex);
        await ctx.Services.GetRequiredService<GuildCoopProgressService>().OnQuestCompletedAsync(characterId, quest.QuestType);
        await ctx.Services.GetRequiredService<PlayDataService>()
            .QuestCompletedAsync(ctx, characterId, character.ClassId, quest.QuestType, questDef);
        await DiscoverRequestsAsync(ctx, characterId);

        var rewardItems = items.Select(ItemViews.Item).ToList();
        var result = new QuestEndResult(questDef, character.Level, (ulong)character.Exp, costs, rewardItems, next);

        if (pushEnd)
        {
            await QuestEndReplies.PushAsync(ctx, questLog, questIndex, result);
        }

        return result;
    }

    /// <summary>
    /// Client turns a row in (CLIENT_GAME_COMPLETE_QUEST after the row's EndScript, or CLIENT_GAME_END_QUEST): a finished
    /// non-last row moves on to the next row (UPDATE_QUEST); the last row completes the quest, grants rewards and replies
    /// GAME_CLIENT_END_QUEST carrying the next quest (GAME_CLIENT_ENDQUEST_RELATION for a Mystery quest). Only a main
    /// story quest is completed on the client's word; any other quest only once its objective is done.
    /// </summary>
    public async Task TurnInAsync(PacketContext ctx, long characterId, int questIndex)
    {
        if (await questLog.FindAsync(characterId, questIndex) is { } current
            && table.Get(questIndex) is { Missions.Count: > 1 } questDef
            && await TryTurnInRowAsync(ctx, current, questDef))
        {
            // A finished Mystery step may open a request.
            await DiscoverRequestsAsync(ctx, characterId);
            return;
        }

        var result = await questLog.MayHandInAsync(characterId, questIndex)
            ? await CompleteAsync(ctx, characterId, questIndex, pushEnd: false)
            : null;
        await QuestEndReplies.ReplyAsync(ctx, questLog, questIndex, result, RelationQuestService.IsRelation(table.Get(questIndex)));

        if (result is not null)
        {
            await CheckLevelMissionsAsync(ctx, characterId);
        }
    }

    /// <summary>
    /// Login repair: a row left Completable (objective done but never acknowledged, e.g. client closed mid-EndScript)
    /// can't be resumed by the client: move on to the next row, or turn the quest in when it was the last row. A request
    /// whose objective is done is not stuck: it waits for the player to claim its reward.
    /// </summary>
    public async Task RepairAsync(PacketContext ctx, long characterId)
    {
        var stuck = await db.Quests
            .Where(quest => quest.CharacterId == characterId
                && quest.State == QuestState.Completable
                && quest.QuestType != QuestTable.RequestQuestType)
            .ToListAsync();

        foreach (var quest in stuck)
        {
            var questDef = table.Get(quest.QuestIndex);
            var row = questDef is null ? 0 : QuestLogService.CurrentRow(questDef, quest);

            if (questDef is not null && !questDef.IsLastRow(row))
            {
                await AdvanceRowAsync(null, quest, questDef, row);
            }
            else
            {
                await CompleteAsync(ctx, characterId, quest.QuestIndex, pushEnd: false);
            }
        }

        await RefreshArrivalsAsync(characterId);
    }

    /// <summary>
    /// A monster died to this character: advance every in-progress quest whose current row is a kill row it counts for
    /// (<see cref="QuestMission.KillMatches"/>: monster id, MONSTER.GroupId, MonGrade, stage...).
    /// </summary>
    public async Task OnMonsterKilledAsync(PacketContext ctx, long characterId, int monsterId)
    {
        await Triggers.OnMonsterKilledAsync(ctx, characterId, monsterId);
        await RequestDiscovery(ctx).OnEventAsync(ctx, characterId, RequestOpenCondition.MonsterKilled, monsterId);

        // Kill EXP may have levelled the character up.
        await CheckLevelMissionsAsync(ctx, characterId);
    }

    /// <summary>
    /// A gathering cast on a world object finished: advance every in-progress quest whose current row is a gather
    /// mission matching it (by OBJECT id, by the object's gather type, or any object).
    /// </summary>
    public async Task OnObjectGatheredAsync(PacketContext ctx, long characterId, int objectId, int gatherType)
    {
        await Triggers.OnObjectGatheredAsync(ctx, characterId, objectId, gatherType);
        await RequestDiscovery(ctx).OnEventAsync(ctx, characterId, RequestOpenCondition.ObjectGathered, objectId);
    }

    /// <summary>
    /// CLIENT_GAME_QUEST_ACTION {quest, action = mission type}: sent by the client for the current row. For ScriptPlay /
    /// TrackerClick / EmotionInPos / ItemUsage it means "done"; for MoveTo rows it is only a notice (on start, and as an
    /// echo of CHANGE_QUEST_COUNTER for row 0) - completion comes from the server seeing the player arrive, so the
    /// arrival target is registered and checked now.
    /// </summary>
    public Task ActionAsync(PacketContext ctx, long characterId, int questIndex, int action, int flag = 0) =>
        Actions.ActionAsync(ctx, characterId, questIndex, action, flag);

    /// <summary>
    /// CLIENT_GAME_QUEST_TRACKER {quest, action = mission type, flag = mission target}: the player's tracker says the
    /// current row's objective is reached (craft / unlock / labyrinth floor / play-data condition rows): complete a match.
    /// </summary>
    public Task TrackerAsync(PacketContext ctx, long characterId, int questIndex, int action, int flag) =>
        Actions.TrackerAsync(ctx, characterId, questIndex, action, flag);

    /// <summary>
    /// Level and CombatPoint rows, MissionTarget = required value: the client tracks them but never reports, so the server
    /// completes them whenever the character is (or becomes) high enough (on level-up, every stat push, quest events).
    /// </summary>
    public Task CheckLevelMissionsAsync(PacketContext ctx, long characterId) =>
        Triggers.CheckLevelMissionsAsync(ctx, characterId);

    /// <summary>
    /// CLIENT_GAME_END_LOADING done (player entered its zone): position / warp rows satisfied where it now stands.
    /// A PhaseQuestComplete row is deliberately NOT resumed here: after a (re)load the client re-runs the row itself and
    /// sends CLIENT_GAME_START_PHASING_QUEST once it is ready. An unsolicited phase result during the load puts
    /// the client into phase mode before it can spawn the fight, and it then ignores its own later start - phase mode
    /// without its boss, player stranded.
    /// </summary>
    public async Task OnStageEnteredAsync(PacketContext ctx, long characterId)
    {
        await RefreshArrivalsAsync(characterId);
        await DiscoverRequestsAsync(ctx, characterId);

        if (world.Find(characterId) is { } player)
        {
            await CheckArrivalAsync(ctx, characterId, player.Position.X, player.Position.Y);
        }
    }

    /// <summary>Player moved to (x, y): progress every position mission (MoveTo/ArrivePos*/Warp) it has arrived at.</summary>
    public Task CheckArrivalAsync(PacketContext ctx, long characterId, float x, float y) =>
        Triggers.CheckArrivalAsync(ctx, characterId, x, y);

    /// <summary>Rebuild the character's in-memory position-mission targets from its in-progress quests.</summary>
    public Task RefreshArrivalsAsync(long characterId) => Triggers.RefreshArrivalsAsync(characterId);

    /// <summary>
    /// Resolved from the request scope: the request services depend on this one.
    /// </summary>
    private static RequestDiscoveryService RequestDiscovery(PacketContext ctx) =>
        ctx.Services.GetRequiredService<RequestDiscoveryService>();

    private Task DiscoverRequestsAsync(PacketContext ctx, long characterId) =>
        RequestDiscovery(ctx).DiscoverAsync(ctx, characterId);

    private async Task RowDoneAsync(PacketContext ctx, CharacterQuest quest, QuestDef questDef, int row)
    {
        quest.State = QuestState.Completable;
        quest.CurrentCount = questDef.RowEnd(row);
        quest.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        ctx.Log.LogInformation(
            "quest: {Char} {Quest} row {Row}/{Rows} done -> COMPLETE_QUEST",
            quest.CharacterId, quest.QuestIndex, row + 1, questDef.Missions.Count);

        var complete = new _packet_s_completeQuest { QuestIndex = quest.QuestIndex, QuestType = quest.QuestType };
        await ctx.SendAsync(PacketType.GameClientCompleteQuest, complete);
        await RefreshArrivalsAsync(quest.CharacterId);
    }

    /// <summary>
    /// The client acknowledged a finished non-last row (CLIENT_GAME_COMPLETE_QUEST after its EndScript): start the next
    /// row and tell the client with UPDATE_QUEST {quest, state = next row + 1}. ctx null = login repair (no push; the
    /// quest list that follows carries the new row).
    /// </summary>
    private async Task AdvanceRowAsync(PacketContext? ctx, CharacterQuest quest, QuestDef questDef, int row)
    {
        quest.State = QuestState.InProgress;

        // The end of this row is the start of the next one.
        quest.CurrentCount = questDef.RowEnd(row);
        quest.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await RefreshArrivalsAsync(quest.CharacterId);

        if (ctx is null)
        {
            return;
        }

        var wireState = row + 2;
        ctx.Log.LogInformation(
            "quest: {Char} {Quest} -> row {Row}/{Rows} (UPDATE_QUEST state {State})",
            quest.CharacterId, quest.QuestIndex, wireState, questDef.Missions.Count, wireState);
        var update = new _packet_s_update_quest { QuestIndex = quest.QuestIndex, State = wireState };
        await ctx.SendAsync(PacketType.GameClientUpdateQuest, update);

        // A position row without StartScript may already be satisfied where the player stands.
        var nextMission = questDef.Missions[row + 1];
        if (nextMission.IsArrival && !nextMission.HasStartScript && world.Find(quest.CharacterId) is { } player)
        {
            await CheckArrivalAsync(ctx, quest.CharacterId, player.Position.X, player.Position.Y);
        }

        await CheckLevelMissionsAsync(ctx, quest.CharacterId);
    }

    /// <summary>
    /// Turn-in of a multi-row quest that is not on its last row: a finished row moves on; a row still in progress (e.g. a
    /// duplicate ack right after we moved on) is never skipped on a client ack. False = the quest should complete.
    /// </summary>
    private async Task<bool> TryTurnInRowAsync(PacketContext ctx, CharacterQuest quest, QuestDef questDef)
    {
        if (quest.State == QuestState.Completable)
        {
            var doneRow = QuestLogService.CurrentRow(questDef, quest);
            if (!questDef.IsLastRow(doneRow))
            {
                await AdvanceRowAsync(ctx, quest, questDef, doneRow);
                return true;
            }
        }

        if (quest.State != QuestState.InProgress)
        {
            return false;
        }

        var row = questDef.RowAt(quest.CurrentCount);
        var rowJustStarted = row > 0 && quest.CurrentCount == questDef.RowStart(row);
        if (questDef.IsLastRow(row) && !rowJustStarted)
        {
            return false;
        }

        ctx.Log.LogInformation(
            "quest: {Char} {Quest} turn-in ignored, row {Row}/{Rows} still in progress",
            quest.CharacterId, quest.QuestIndex, row + 1, questDef.Missions.Count);

        return true;
    }

    /// <summary>Adds the next quest of the chain unless the character already has it; null at the end of the chain.</summary>
    private async Task<CharacterQuest?> StartNextQuestAsync(long characterId, int questIndex)
    {
        if (table.Next(questIndex) is not { } nextDef || await questLog.FindAsync(characterId, nextDef.QuestId) is not null)
        {
            return null;
        }

        var next = new CharacterQuest
        {
            CharacterId = characterId,
            QuestIndex = nextDef.QuestId,
            State = QuestState.InProgress,
            QuestType = nextDef.QuestType,
        };
        db.Quests.Add(next);

        return next;
    }
}
