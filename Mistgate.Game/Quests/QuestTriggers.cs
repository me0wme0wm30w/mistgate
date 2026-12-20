using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Quests;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.World;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;

namespace Mistgate.Game.Quests;

/// <summary>
/// Matches game events (kills, gathers, finished quests, level / combat point, position) against the current row of each
/// in-progress quest and advances the rows they count for through <see cref="QuestService.ProgressAsync"/>.
/// </summary>
internal sealed class QuestTriggers(
    QuestService quests,
    GameDbContext db,
    QuestTable table,
    QuestArrivalRegistry arrivals,
    WorldService world,
    MonsterDataRegistry monsters)
{
    /// <summary>Kill rows the monster counts for (<see cref="QuestMission.KillMatches"/>: id, group, grade, stage...).</summary>
    public async Task OnMonsterKilledAsync(PacketContext ctx, long characterId, int monsterId)
    {
        var active = await ActiveQuestsAsync(characterId);
        var monster = monsters.Row(monsterId);
        var monsterGroup = monster?.Int("GroupId") ?? -1;
        var monsterGrade = monster is null ? -1 : Math.Max(1, monster.Int("MonGrade"));
        var stageId = CurrentStage(characterId);

        foreach (var quest in active)
        {
            if (table.Get(quest.QuestIndex) is not { } questDef)
            {
                continue;
            }

            if (questDef.MissionAt(quest.CurrentCount).KillMatches(monsterId, monsterGroup, monsterGrade, stageId))
            {
                await quests.ProgressAsync(ctx, characterId, quest.QuestIndex);
            }
        }
    }

    /// <summary>
    /// Gather rows matching the object (<see cref="QuestMissionChecks.GatherMatches"/>), then the guild cooperative
    /// missions.
    /// </summary>
    public async Task OnObjectGatheredAsync(PacketContext ctx, long characterId, int objectId, int gatherType)
    {
        var active = await ActiveQuestsAsync(characterId);

        foreach (var quest in active)
        {
            if (table.Get(quest.QuestIndex) is not { } questDef)
            {
                continue;
            }

            if (QuestMissionChecks.GatherMatches(questDef.MissionAt(quest.CurrentCount), objectId, gatherType))
            {
                await quests.ProgressAsync(ctx, characterId, quest.QuestIndex);
            }
        }

        // Guild cooperative missions count gathers by the object's gather type.
        var coopMissions = ctx.Services.GetRequiredService<GuildCoopProgressService>();
        await coopMissions.OnObjectGatheredAsync(characterId, gatherType);
    }

    /// <summary>CompleteQuestCount rows of other quests whose MissionTarget is the quest just finished.</summary>
    public async Task OnQuestCompletedAsync(PacketContext ctx, long characterId, int finishedQuestIndex)
    {
        var active = await ActiveQuestsAsync(characterId);

        foreach (var quest in active)
        {
            var mission = table.Get(quest.QuestIndex)?.MissionAt(quest.CurrentCount);
            if (mission is { Type: QuestMissionType.CompleteQuestCount } && mission.MissionTarget == finishedQuestIndex)
            {
                await quests.ProgressAsync(ctx, characterId, quest.QuestIndex);
            }
        }
    }

    /// <summary>Level and CombatPoint rows the character has reached; they complete in one step.</summary>
    public async Task CheckLevelMissionsAsync(PacketContext ctx, long characterId)
    {
        var active = await ActiveQuestsAsync(characterId);
        if (active.Count == 0)
        {
            return;
        }

        var character = await db.Characters
            .Where(row => row.Id == characterId)
            .Select(row => new { row.Level, row.CombatPoint })
            .FirstOrDefaultAsync();
        if (character is null)
        {
            return;
        }

        foreach (var quest in active)
        {
            if (table.Get(quest.QuestIndex) is not { } questDef)
            {
                continue;
            }

            var row = questDef.RowAt(quest.CurrentCount);
            if (QuestMissionChecks.ThresholdReached(questDef.Missions[row], character.Level, character.CombatPoint))
            {
                await quests.ProgressAsync(
                    ctx,
                    characterId,
                    quest.QuestIndex,
                    questDef.RowEnd(row) - quest.CurrentCount);
            }
        }
    }

    /// <summary>Position rows whose target the player at (x, y) has reached; each target fires once.</summary>
    public async Task CheckArrivalAsync(PacketContext ctx, long characterId, float x, float y)
    {
        var stageId = CurrentStage(characterId);

        foreach (var target in arrivals.TakeHits(characterId, x, y, stageId))
        {
            ctx.Log.LogInformation(
                "quest: {Char} arrived for {Quest} at ({X:0},{Y:0}) target ({TX:0},{TY:0}) r={R:0} via {Packet}",
                characterId, target.QuestIndex, x, y, target.X, target.Y, target.Radius, ctx.Request);

            await quests.ProgressAsync(ctx, characterId, target.QuestIndex);
        }
    }

    /// <summary>Rebuilds the character's in-memory position targets from its in-progress quests.</summary>
    public async Task RefreshArrivalsAsync(long characterId)
    {
        var active = await ActiveQuestsAsync(characterId);
        var targets = new List<QuestArrivalTarget>();

        foreach (var quest in active)
        {
            if (table.Get(quest.QuestIndex) is not { } questDef)
            {
                continue;
            }

            var arrival = QuestMissionChecks.ArrivalTarget(quest.QuestIndex, questDef.MissionAt(quest.CurrentCount));
            if (arrival is { } target)
            {
                targets.Add(target);
            }
        }

        arrivals.Set(characterId, targets);
    }

    private Task<List<CharacterQuest>> ActiveQuestsAsync(long characterId)
    {
        return db.Quests
            .Where(quest => quest.CharacterId == characterId && quest.State == QuestState.InProgress)
            .ToListAsync();
    }

    private int CurrentStage(long characterId)
    {
        return world.Find(characterId) is { } player ? world.ZoneOf(player)?.StageId ?? 0 : 0;
    }
}
