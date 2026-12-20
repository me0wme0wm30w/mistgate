using Mistgate.Game.World;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Quests;

/// <summary>Whether a quest row's objective is met by a game event (gather, level / combat point, position).</summary>
internal static class QuestMissionChecks
{
    /// <summary>
    /// Gather rows: object-type rows target the object's gather type, "all objects" rows accept any object, the other
    /// gather rows target the OBJECT id.
    /// </summary>
    public static bool GatherMatches(QuestMission mission, int objectId, int gatherType)
    {
        return mission.Type switch
        {
            QuestMissionType.GatheringObjectType
                or QuestMissionType.GatheringObjectTypeNoShare
                or QuestMissionType.GatherObjectOnAllStage => gatherType > 0 && mission.MissionTarget == gatherType,
            QuestMissionType.GatheringAllObject
                or QuestMissionType.GatherAllObjectOnAllStage => true,
            _ => mission.IsGather && mission.MissionTarget == objectId,
        };
    }

    /// <summary>Level and CombatPoint rows: MissionTarget is the required value.</summary>
    public static bool ThresholdReached(QuestMission mission, int level, long combatPoint)
    {
        if (mission.IsLevel)
        {
            return level >= mission.MissionTarget;
        }

        return mission.Type == QuestMissionType.CombatPoint && combatPoint >= mission.MissionTarget;
    }

    /// <summary>The player stands within the row's arrival radius (2D).</summary>
    public static bool IsNear(PlayerEntity player, QuestMission mission)
    {
        var dx = player.Position.X - mission.X;
        var dy = player.Position.Y - mission.Y;

        return dx * dx + dy * dy <= mission.ArrivalRadius * mission.ArrivalRadius;
    }

    /// <summary>The arrival target of a position or warp row; null for other rows and rows without coordinates.</summary>
    public static QuestArrivalTarget? ArrivalTarget(int questIndex, QuestMission mission)
    {
        if (!mission.IsArrival && !mission.IsWarp)
        {
            return null;
        }

        if (mission.X == 0 && mission.Y == 0)
        {
            return null;
        }

        return new QuestArrivalTarget(questIndex, mission.MissionStageId, mission.X, mission.Y, mission.ArrivalRadius);
    }
}
