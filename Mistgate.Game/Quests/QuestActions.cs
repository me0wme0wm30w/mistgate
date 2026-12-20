using Microsoft.Extensions.Logging;
using Mistgate.Domain.Quests;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Quests;

/// <summary>
/// The client's own quest reports (QUEST_ACTION, QUEST_TRACKER) for the current row of a quest: completes the rows they
/// finish through <see cref="QuestService.ProgressAsync"/> and serves Warp rows.
/// </summary>
internal sealed class QuestActions(QuestService quests, QuestLogService questLog, QuestTable table, WorldService world, WarpService warps)
{
    /// <summary>
    /// QUEST_ACTION: completes action, NPC-talk and warp rows; for position rows it only (re)registers and checks the
    /// arrival target, because those complete when the server sees the player arrive.
    /// </summary>
    public async Task ActionAsync(PacketContext ctx, long characterId, int questIndex, int action, int flag = 0)
    {
        var quest = await questLog.FindAsync(characterId, questIndex);
        var questDef = table.Get(questIndex);
        if (quest is null || questDef is null || quest.State != QuestState.InProgress)
        {
            return;
        }

        var mission = questDef.MissionAt(quest.CurrentCount);
        if (mission.CompletesOnAction && (action == 0 || action == mission.MissionType))
        {
            await quests.ProgressAsync(ctx, characterId, questIndex);
            return;
        }

        // TalkNPC rows: the client reports the finished conversation as QUEST_ACTION {type, flag = NPC id}.
        var npcMatches = flag == 0 || mission.MissionTarget == 0 || flag == mission.MissionTarget;
        if (mission.IsNpcTalk && action == mission.MissionType && npcMatches)
        {
            await quests.ProgressAsync(ctx, characterId, questIndex);
            return;
        }

        if (mission.IsWarp && action == mission.MissionType)
        {
            await WarpRowAsync(ctx, quest, questDef, mission);
            return;
        }

        await quests.OnStageEnteredAsync(ctx, characterId);
        await quests.CheckLevelMissionsAsync(ctx, characterId);
    }

    /// <summary>QUEST_TRACKER: the client's tracker says the current row's objective is reached; completes it when it matches.</summary>
    public async Task TrackerAsync(PacketContext ctx, long characterId, int questIndex, int action, int flag)
    {
        var quest = await questLog.FindAsync(characterId, questIndex);
        var questDef = table.Get(questIndex);
        if (quest is null || questDef is null || quest.State != QuestState.InProgress)
        {
            return;
        }

        var row = questDef.RowAt(quest.CurrentCount);
        var mission = questDef.Missions[row];
        var targetMatches = flag == 0 || mission.MissionTarget == 0 || flag == mission.MissionTarget;

        if (action != mission.MissionType || !targetMatches)
        {
            ctx.Log.LogInformation(
                "quest: {Char} tracker {Quest} action {Action} flag {Flag} does not match row {Row} ({Type} {Target})",
                characterId, questIndex, action, flag, row + 1, mission.MissionType, mission.MissionTarget);
            return;
        }

        await quests.ProgressAsync(ctx, characterId, questIndex, questDef.RowEnd(row) - quest.CurrentCount);
    }

    /// <summary>
    /// QUEST_ACTION on a Warp row: the client asks to be put at the row's destination (it only asks when it is not
    /// already there). WARP_READY now (same-stage or cross-stage); the row completes on CLIENT_GAME_END_LOADING at the
    /// destination (<see cref="QuestService.OnStageEnteredAsync"/>) so the client stands in MissionStageId when it plays the row's
    /// EndScript and the next StartScript (both are skipped by the client when the stage differs).
    /// </summary>
    private async Task WarpRowAsync(PacketContext ctx, CharacterQuest quest, QuestDef questDef, QuestMission mission)
    {
        var player = world.Find(quest.CharacterId);
        var stageId = player is null ? 0 : world.ZoneOf(player)?.StageId ?? 0;
        var isNear = player is not null && QuestMissionChecks.IsNear(player, mission);

        if (stageId == mission.MissionStageId && isNear)
        {
            var rowEnd = questDef.RowEnd(questDef.RowAt(quest.CurrentCount));
            await quests.ProgressAsync(ctx, quest.CharacterId, quest.QuestIndex, rowEnd - quest.CurrentCount);
            return;
        }

        // The row stays an arrival target: END_LOADING after the warp completes it (OnStageEnteredAsync), and a later
        // movement sync at the spot is the fallback.
        var destination = new WarpTarget(mission.MissionStageId, mission.X, mission.Y, mission.Z, mission.WarpYaw);
        var warpResult = await warps.WarpAsync(ctx, destination);

        ctx.Log.LogInformation(
            "quest: {Char} {Quest} warp row -> stage {Stage} ({X:0},{Y:0},{Z:0}) yaw {Yaw} result {R}",
            quest.CharacterId, quest.QuestIndex, mission.MissionStageId, mission.X, mission.Y, mission.Z,
            mission.WarpYaw, warpResult);
    }
}
