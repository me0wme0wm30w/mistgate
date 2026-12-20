using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Guilds.DailyMissions;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// Counts game events toward the guild cooperative missions members hold. What each mission type counts:
///  - monsters killed on a stage of STAGE.StageType = MissionTarget, credited to the killer's party members who share
///    the kill (8500) or the killer only (8501);
///  - monsters of MONSTER.MonGrade = MissionTarget killed by the member (8310);
///  - gathers of objects whose gather type = MissionTarget (9110 / 9111);
///  - quests finished whose quest type = MissionTarget (9500);
///  - stages entered: by STAGE.StageType (9720) or by stage id (9710);
///  - contents used (9200, MissionTarget = CONTENTS id): dungeon raid clears of difficulty group Parameter2, guild
///    support donations, guild technology donations and duels.
/// Each event adds one; reaching Parameter1 makes the mission ready to turn in. The member sees the count
/// (GAME_CLIENT_CHANGE_QUEST_COUNTER) and the ready mission (GAME_CLIENT_COMPLETE_QUEST). A mission held for a guild
/// the member has since left counts nothing and is dropped. The same events feed the guild daily missions
/// (<see cref="GuildDailyMissionService"/>), and a kill of a summoned coop boss ends its fight
/// (<see cref="GuildCoopBossService"/>).
/// </summary>
public sealed class GuildCoopProgressService(
    GameDbContext db,
    GuildService guilds,
    GuildCoopMissionRegistry registry,
    MonsterDataRegistry monsters,
    GameTables data,
    GuildDailyMissionService dailyMissions,
    GuildCoopBossService coopBosses)
{
    /// <summary>A monster died: stage-type kills for the sharing party, grade and last-hit kills for the killer.</summary>
    public async Task OnMonsterKilledAsync(
        PlayerEntity killer,
        Zone zone,
        MonsterEntity monster,
        IReadOnlyCollection<PlayerEntity> sharers)
    {
        await coopBosses.OnMonsterKilledAsync(monster);

        var stageType = StageType(zone.StageId);
        var partyKill = new CoopMissionEvent(QuestMissionType.KillMonsterPartyAllStageType, stageType);

        foreach (var sharer in sharers.Where(sharer => sharer.CharacterId != killer.CharacterId))
        {
            await AdvanceAsync(sharer.CharacterId, partyKill);
        }

        var grade = Math.Max(1, monsters.Row(monster.MonsterId)?.Int("MonGrade") ?? 0);
        await AdvanceAsync(
            killer.CharacterId,
            partyKill,
            new CoopMissionEvent(QuestMissionType.KillMonsterPartyAllLastAttackStageType, stageType),
            new CoopMissionEvent(QuestMissionType.MonsterGradeKill, grade));
    }

    /// <summary>A gathering cast on a world object finished.</summary>
    public Task OnObjectGatheredAsync(long characterId, int gatherType)
    {
        return AdvanceAsync(
            characterId,
            new CoopMissionEvent(QuestMissionType.GatheringObjectType, gatherType),
            new CoopMissionEvent(QuestMissionType.GatheringObjectTypeNoShare, gatherType));
    }

    /// <summary>A quest of <paramref name="questType"/> was finished.</summary>
    public Task OnQuestCompletedAsync(long characterId, int questType)
    {
        return AdvanceAsync(characterId, new CoopMissionEvent(QuestMissionType.QuestCount, questType));
    }

    /// <summary>The member finished loading into a stage.</summary>
    public Task OnStageEnteredAsync(long characterId, int stageId)
    {
        return AdvanceAsync(
            characterId,
            new CoopMissionEvent(QuestMissionType.StageEnterCount, stageId),
            new CoopMissionEvent(QuestMissionType.StageTypeEnterCount, StageType(stageId)));
    }

    /// <summary>The member used a content (<see cref="CoopContents"/>); <paramref name="detail"/> narrows it.</summary>
    public Task OnContentUsedAsync(long characterId, int contentsId, int detail = 0)
    {
        return AdvanceAsync(characterId, new CoopMissionEvent(QuestMissionType.Learn, contentsId, detail));
    }

    /// <summary>A dungeon of difficulty group <paramref name="difficultyGroup"/> was cleared by these characters.</summary>
    public async Task OnDungeonClearedAsync(IEnumerable<long> characterIds, int difficultyGroup)
    {
        foreach (var characterId in characterIds)
        {
            await OnContentUsedAsync(characterId, CoopContents.Raid, difficultyGroup);
        }
    }

    /// <summary>Add one to each open coop mission and each guild daily mission that one of the events counts for.</summary>
    public async Task AdvanceAsync(long characterId, params CoopMissionEvent[] events)
    {
        await dailyMissions.AdvanceAsync(characterId, events);
        await AdvanceCoopAsync(characterId, events);
    }

    private async Task AdvanceCoopAsync(long characterId, CoopMissionEvent[] events)
    {
        var open = await db.Set<CharacterCoopMission>()
            .Where(row => row.CharacterId == characterId && row.State == QuestState.InProgress)
            .ToListAsync();

        var counted = open
            .Select(row => (Row: row, Mission: registry.Mission(row.MissionId)))
            .Where(entry => entry.Mission is { } mission && events.Any(mission.Matches))
            .ToList();
        if (counted.Count == 0)
        {
            return;
        }

        var guildId = (await guilds.MemberAsync(characterId))?.GuildId ?? 0;
        var now = UnixTime.Now;

        foreach (var (row, mission) in counted)
        {
            Count(row, mission!, guildId, now);
        }

        await db.SaveChangesAsync();

        foreach (var (row, _) in counted.Where(entry => entry.Row.State != QuestState.None))
        {
            await PushAsync(row);
        }
    }

    private static void Count(CharacterCoopMission row, CoopMissionDef mission, long guildId, long now)
    {
        row.UpdatedAt = now;

        if (row.GuildId != guildId)
        {
            row.State = QuestState.None;
            row.Count = 0;
            return;
        }

        row.Count = Math.Min(mission.Count, row.Count + 1);
        if (row.Count >= mission.Count)
        {
            row.State = QuestState.Completable;
        }
    }

    private async Task PushAsync(CharacterCoopMission row)
    {
        var counter = new _packet_s_change_quest_counter
        {
            QuestIndex = row.MissionId,
            Count = row.Count,
            QuestType = row.QuestType,
        };
        await guilds.SendAsync(row.CharacterId, PacketType.GameClientChangeQuestCounter, counter);

        if (row.State == QuestState.Completable)
        {
            var complete = new _packet_s_completeQuest { QuestIndex = row.MissionId, QuestType = row.QuestType };
            await guilds.SendAsync(row.CharacterId, PacketType.GameClientCompleteQuest, complete);
        }
    }

    private int StageType(int stageId)
    {
        var stageType = data.Stages.TryGetValue(stageId, out var stage) ? stage.StageType : "";

        return int.TryParse(stageType, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }
}
