using Mistgate.Game.Combat;
using Mistgate.Game.Quests;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_START_PHASING_QUEST {QuestIndex}: a PhaseQuestComplete (84) row asks to enter its solo phasing fight.
/// The client only starts phase mode (PHASING -> TriggerGroup spawns, local monster AI/combat) when it gets
/// GAME_CLIENT_QUEST_ACTION_RESULT {QuestIndex, Result = 110}. The fight then runs
/// client-side and ends with CLIENT_GAME_END_PHASING_QUEST (see <see cref="EndPhasingQuestHandler"/>).
/// 110 is only ever an answer to this request (an unrequested 110 can leave the client stuck in phase mode), and every
/// start is a new fight: phasing monster HP left from an earlier attempt is forgotten.
/// The row's phasing id (MissionTarget) must name a PHASING row; otherwise the answer is 111, on which the client
/// rebuilds the story quest at row 0 and the server restarts it the same way
/// (<see cref="QuestLogService.RestartAsync"/>).
/// </summary>
[Packet(PacketType.ClientGameStartPhasingQuest)]
public sealed class StartPhasingQuestHandler(
    PhasingRegistry phasing,
    GameTables data,
    QuestTable table,
    QuestService quests,
    QuestLogService questLog) : PacketHandler<CLIENT_GAME_START_PHASING_QUEST>
{
    private const int PhaseStartResult = 110;
    private const int PhaseStartFailed = 111;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_START_PHASING_QUEST req)
    {
        ctx.Log.LogDebug("phasing start {Quest}", req.QuestIndex);
        if (ctx.Session.CharacterId is not { } characterId) return;

        phasing.Clear(characterId);

        var phasingRow = await PhasingRowAsync(characterId, req.QuestIndex);
        bool known = phasingRow is not null
            && data.Table("PHASING").Find("PhasingID", phasingRow.MissionTarget) is not null;

        var reply = new GAME_CLIENT_QUEST_ACTION_RESULT
        {
            QuestIndex = req.QuestIndex,
            Result = known ? PhaseStartResult : PhaseStartFailed,
        };
        await ctx.SendAsync(reply);

        if (!known && await questLog.RestartAsync(characterId, req.QuestIndex))
        {
            await quests.RefreshArrivalsAsync(characterId);
        }
    }

    /// <summary>The row the quest stands on when it is a phasing row, else the quest's first phasing row.</summary>
    private async Task<QuestMission?> PhasingRowAsync(long characterId, int questIndex)
    {
        var progress = await questLog.FindAsync(characterId, questIndex);
        var definition = table.Get(questIndex);
        if (definition is null)
        {
            return null;
        }

        if (progress is not null
            && definition.MissionAt(progress.CurrentCount) is { Type: QuestMissionType.PhaseQuestComplete } current)
        {
            return current;
        }

        return definition.Missions.FirstOrDefault(mission => mission.Type == QuestMissionType.PhaseQuestComplete);
    }
}
