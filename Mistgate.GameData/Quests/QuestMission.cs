namespace Mistgate.GameData.Quests;

/// <summary>
/// One row of a quest: the quest's own row, followed by its continuation rows (QuestId 0) in table order. The client
/// runs one row at a time (StartScript on start, EndScript on quest completion) and has its own counter per row.
/// <see cref="HasStartScript"/>/<see cref="HasEndScript"/>: the row's script cell is not empty / "0".
/// <see cref="Radius"/> is Parameter2 for position missions (MoveTo/ArrivePos*: arrive within this many cm of
/// <see cref="X"/>/<see cref="Y"/>, the row's MissionCoordinate).
/// </summary>
public sealed record QuestMission(
    QuestMissionType Type,
    int MissionTarget,
    int Count,
    int MissionStageId,
    float X,
    float Y,
    float Z,
    int Radius,
    bool HasStartScript = false,
    bool HasEndScript = false)
{
    /// <summary>The client's own arrival check for warp rows: 20 m.</summary>
    private const float WarpArrivalRadius = 2000f;

    /// <summary>Arrival radius when a position row leaves Parameter2 empty.</summary>
    private const float DefaultArrivalRadius = 300f;

    public int MissionType => (int)Type;

    /// <summary>
    /// Completed by the client's quest action carrying the mission type (script played, tracker clicked, emote done).
    /// NPCToPos: the client sends the action when the escorted (client-side) NPC reaches the spot.
    /// </summary>
    public bool CompletesOnAction => Type is QuestMissionType.ScriptPlay
        or QuestMissionType.TrackerClick
        or QuestMissionType.EmotionInPos
        or QuestMissionType.EmotionInPosRelation
        or QuestMissionType.ItemUsage
        or QuestMissionType.NPCToPos;

    /// <summary>
    /// Completed by the client's quest tracker report: the client's own tracker decided the objective is reached
    /// (craft, manual unlock, labyrinth floor, play-data conditions...).
    /// </summary>
    public bool CompletesOnTracker => Type is QuestMissionType.ItemMake_SearchedTarget
        or QuestMissionType.CheckPlayDataForceOpened
        or QuestMissionType.CheckPlayDataForceUpgradeNLevel
        or QuestMissionType.CheckPlayDataSmeltingItemDefLev
        or QuestMissionType.CheckPlayDataEnterStage
        or QuestMissionType.CheckPlayDataCondition
        or QuestMissionType.Learn
        or QuestMissionType.UpgradeEnchantCount;

    /// <summary>Character level >= <see cref="MissionTarget"/>: the client tracks it but never reports it.</summary>
    public bool IsLevel => Type == QuestMissionType.Level;

    /// <summary>Completed when the player stands within <see cref="Radius"/> of the mission coordinate.</summary>
    public bool IsArrival => Type is >= QuestMissionType.MoveTo and <= QuestMissionType.NPCToPos;

    /// <summary>Completed by talking to NPC <see cref="MissionTarget"/>.</summary>
    public bool IsNpcTalk => Type is QuestMissionType.TalkNPCFind
        or QuestMissionType.TalkNPCFindToPos
        or >= QuestMissionType.TalkNPC_Chance and <= QuestMissionType.TalkCheck_WithRequest
        or >= QuestMissionType.TalkNPC_DeliveryCost and <= QuestMissionType.TalkNPC_WithItem;

    /// <summary>
    /// Monster-kill missions counted by the server (MissionTarget = MONSTER id, or a group/grade for group/grade kills).
    /// </summary>
    public bool IsKill => IsKillType(Type);

    /// <summary>Gathering/object missions (MissionTarget = OBJECT id).</summary>
    public bool IsGather => Type
        is >= QuestMissionType.ObjectQuestItemGet and <= QuestMissionType.GatherAllObjectOnAllStage
        or >= QuestMissionType.Gathering_Chance and <= QuestMissionType.Gathering_WithRelation;

    /// <summary>
    /// Warp row: put the player in <see cref="MissionStageId"/> at (X, Y, Z) facing Parameter2 degrees. After the
    /// StartScript the client asks for the warp unless the player already stands in that stage within 20 m; on
    /// completion it turns the player to Parameter2. The server performs the warp and completes the row once the
    /// player is there.
    /// </summary>
    public bool IsWarp => Type == QuestMissionType.Warp;

    /// <summary>Facing after a warp row (Parameter2, degrees).</summary>
    public float WarpYaw => IsWarp ? Radius : 0f;

    /// <summary>
    /// Arrival radius in cm: 20 m for warp rows (the client's own check), else Parameter2 (300 when 0).
    /// </summary>
    public float ArrivalRadius
    {
        get
        {
            if (IsWarp)
            {
                return WarpArrivalRadius;
            }

            return Radius > 0 ? Radius : DefaultArrivalRadius;
        }
    }

    public static bool IsKillType(QuestMissionType type)
    {
        return type is >= QuestMissionType.MonsterKill and <= QuestMissionType.KillMonsterPartyAllLastAttackStageType
            or QuestMissionType.MonsterKill_Relation
            or QuestMissionType.GroupMonsterKill_Relation
            or QuestMissionType.QuestItemGetFromMonster;
    }

    /// <summary>Group kills: MissionTarget = MONSTER.GroupId.</summary>
    public static bool IsGroupKillType(QuestMissionType type)
    {
        return type is >= QuestMissionType.MonsterGroupKill and < QuestMissionType.StageMonsterKill;
    }

    /// <summary>Grade kills: MissionTarget = MONSTER.MonGrade.</summary>
    public static bool IsGradeKillType(QuestMissionType type) => type is QuestMissionType.MonsterGradeKill;

    /// <summary>Kills of any monster on MissionStageId (stage, party/stage-type and all-area kills).</summary>
    public static bool IsStageKillType(QuestMissionType type)
    {
        return type is >= QuestMissionType.StageMonsterKill and <= QuestMissionType.StageMonsterKillNoShare
            or QuestMissionType.KillMonsterPartyAllStageType
            or QuestMissionType.KillMonsterPartyAllLastAttackStageType
            or QuestMissionType.KillMonsterAllArea;
    }

    /// <summary>
    /// Does a killed monster (id / MONSTER.GroupId / MonGrade, on <paramref name="stageId"/>) count for this kill row?
    /// </summary>
    public bool KillMatches(int monsterId, int groupId, int grade, int stageId)
    {
        if (!IsKill)
        {
            return false;
        }

        if (IsGroupKillType(Type))
        {
            return groupId == MissionTarget;
        }

        if (IsGradeKillType(Type))
        {
            return grade == MissionTarget && IsOnMissionStage(stageId);
        }

        if (IsStageKillType(Type))
        {
            return IsOnMissionStage(stageId);
        }

        return MissionTarget == 0 || MissionTarget == monsterId;
    }

    private bool IsOnMissionStage(int stageId)
    {
        return MissionStageId == 0 || stageId == 0 || stageId == MissionStageId;
    }
}
