namespace Mistgate.Game.Achievements;

/// <summary>
/// The events play-data counters count, by what the player did. Each event lists every (kind, condition, keys) a
/// counter may be defined on, so one call counts the overall counter and the per-type / per-grade / per-target ones.
/// </summary>
public static class PlayDataEvents
{
    public const int QuestType = 44;
    public const int QuestTypeCondition = 22;
    public const int DailyQuestType = 4;

    /// <summary>Fame quest "Defeat Sinner users": players killed while they carried a chaotic PK grade.</summary>
    public const int SinnerKills = 3801;

    /// <summary>Fame quest "Punish a Bounty Target": wanted players killed.</summary>
    public const int BountyKills = 3603;

    /// <summary>
    /// Fame quest "Request Complete": finished request quests. The counter's own row counts quests of type 3, but the
    /// counters that name a request quest key it with quest type 6, so each finished request counts here directly.
    /// </summary>
    public const int RequestsCompleted = 4403;

    /// <summary>Fame quest "Exchange items": NPC item exchanges.</summary>
    public const int ItemExchanges = 2305;

    private const int Any = 1;
    private const int TimeConnected = 2;
    private const int Reach = 3;
    private const int Money = 6;
    private const int Every = 7;
    private const int OfType = 8;
    private const int OfGrade = 9;
    private const int MaxLevel = 10;
    private const int Success = 12;
    private const int Failure = 13;
    private const int AnyObject = 14;
    private const int Pk = 15;
    private const int OfStageType = 19;
    private const int AnyMonster = 20;
    private const int OfMonsterGrade = 21;
    private const int OfItemGrade = 24;
    private const int OfAcceptStage = 45;
    private const int OfMonster = 26;
    private const int OfStage = 27;
    private const int OfObjectType = 28;
    private const int OfForce = 31;
    private const int AnyForce = 32;
    private const int Win = 34;
    private const int OfItem = 37;
    private const int OfTier = 41;
    private const int Attempt = 49;
    private const int OfMissionGroup = 50;
    private const int Score = 51;
    private const int DailyLogin = 53;
    private const int WinnerLeader = 54;
    private const int TotalGrade = 55;
    private const int OfQuest = 56;
    private const int Mvp = 57;
    private const int OfStageGroup = 58;
    private const int DailyTask = 59;
    private const int OfStageMonsterGrade = 63;
    private const int ArenaWin = 60;
    private const int ArenaLoss = 61;
    private const int ArenaFinished = 62;

    private const int ArenaType = 123;
    private const int CompeteRaidType = 124;

    /// <summary>Crafted equipment of this grade counts on the per-tier craft counters.</summary>
    private const int TierCraftGrade = 2;

    private const int WeaponType = 2;
    private const int ArmorType = 3;
    private const int AccessoryType = 4;

    /// <summary>Stage type the world boss clears count under.</summary>
    private const int WorldBossStageType = 51;

    /// <summary>Time spent in the world, in seconds.</summary>
    public static PlayDataEvent[] TimePlayed() => [new(1, TimeConnected)];

    public static PlayDataEvent[] LoggedInToday() => [new(1, DailyLogin)];

    public static PlayDataEvent[] LevelReached() => [new(2, Reach)];

    public static PlayDataEvent[] PowerReached() => [new(3, Reach)];

    public static PlayDataEvent[] Died() => [new(4, Any)];

    public static PlayDataEvent[] MoneyGained(int moneyId) => [new(8, Money, moneyId)];

    public static PlayDataEvent[] MoneySpent(int moneyId) => [new(11, Money, moneyId)];

    public static PlayDataEvent[] ItemUsed(int mainType, int subType) => [new(13, OfType, mainType, subType)];

    public static PlayDataEvent[] ItemObtained(int itemId, int mainType, int subType, int grade) =>
    [
        new(14, OfType, mainType, subType),
        new(14, OfItemGrade, grade),
        new(111, OfItem, itemId),
    ];

    /// <summary>
    /// An enhancement attempt from <paramref name="levelBefore"/>: a success counts every level it passed up to the one
    /// reached (and the maximum level when reached), a failure counts the level it aimed at.
    /// </summary>
    public static PlayDataEvent[] Enhanced(int itemId, int mainType, int levelBefore, int levelAfter, int maxLevel, bool succeeded)
    {
        if (!succeeded)
        {
            return [new(17, Every), new(17, Failure), new(106, Failure, itemId, levelBefore + 1)];
        }

        var events = new List<PlayDataEvent> { new(17, Every), new(17, Success) };
        events.AddRange(Enumerable.Range(levelBefore + 1, Math.Max(0, levelAfter - levelBefore))
            .Select(level => new PlayDataEvent(17, OfType, mainType, level)));
        if (maxLevel > 0 && levelAfter >= maxLevel)
        {
            events.Add(new(17, MaxLevel));
        }

        return [.. events];
    }

    public static PlayDataEvent[] Crafted(int mainType, int subType, int grade, int tier)
    {
        var events = new List<PlayDataEvent> { new(23, Every) };
        var tierKind = mainType switch
        {
            WeaponType => 81,
            ArmorType => 82,
            AccessoryType => 83,
            _ => 0,
        };

        if (grade == TierCraftGrade && tierKind > 0)
        {
            events.Add(new(80, OfTier, tier));
            events.Add(new(tierKind, OfTier, tier, subType));
        }

        return [.. events];
    }

    public static PlayDataEvent[] ItemExchanged() => [PlayDataEvent.Counter(ItemExchanges)];

    /// <summary>A gathered object: its gather type, the money it yields (0 if none) and the stage type it stands in.</summary>
    public static PlayDataEvent[] Gathered(int gatherType, int moneyId, int stageType) =>
    [
        new(24, AnyObject),
        new(24, OfObjectType, gatherType, moneyId),
        new(126, OfObjectType, gatherType, moneyId),
        new(24, OfStageType, stageType, gatherType),
    ];

    public static PlayDataEvent[] SkillEnhanced() => [new(25, Any)];

    public static PlayDataEvent[] PartyJoined() => [new(29, Any)];

    public static PlayDataEvent[] ConstitutionPromoted() => [new(32, Any)];

    public static PlayDataEvent[] ConstitutionImproved() => [new(33, Attempt)];

    /// <summary>A player killed another (duels excluded); sinner and bounty kills count on their own as well.</summary>
    public static PlayDataEvent[] PlayerKilled(bool victimChaotic, bool victimWanted)
    {
        var events = new List<PlayDataEvent> { new(36, Pk) };
        if (victimChaotic)
        {
            events.Add(PlayDataEvent.Counter(SinnerKills));
        }

        if (victimWanted)
        {
            events.Add(PlayDataEvent.Counter(BountyKills));
        }

        return [.. events];
    }

    public static PlayDataEvent[] KilledByPlayer() => [new(66, Pk)];

    public static PlayDataEvent[] StageCleared(int stageId, int stageType) =>
    [
        new(42, OfStageType, stageType),
        new(73, OfStage, stageId),
        new(76, OfStage, stageId),
    ];

    public static PlayDataEvent[] WorldBossDefeated() => [new(42, OfStageType, WorldBossStageType)];

    public static PlayDataEvent[] MonsterKilled(int monsterId, int grade, int stageId) =>
    [
        new(43, AnyMonster),
        new(43, OfMonsterGrade, grade),
        new(43, OfMonster, monsterId),
        new(43, OfStageMonsterGrade, stageId, grade),
        new(127, OfStageMonsterGrade, stageId, grade),
    ];

    /// <summary>
    /// A quest finished: by quest type, by the quest itself, by the stage it was done in, and (missions) by the mission's
    /// group (first-time missions only) and by the stage group of its stage (any mission).
    /// </summary>
    public static PlayDataEvent[] QuestCompleted(
        int questId,
        int questType,
        int stageId,
        int stageGroup,
        int missionGroup,
        bool repeatable)
    {
        var events = new List<PlayDataEvent>
        {
            new(QuestType, QuestTypeCondition, questType),
            new(QuestType, OfQuest, questType, questId),
            new(QuestType, OfStage, stageId, questType),
            new(120, OfStage, stageId),
            new(120, OfStageGroup, stageGroup),
        };

        if (missionGroup > 0 && !repeatable)
        {
            events.Add(new(QuestType, OfMissionGroup, missionGroup));
        }

        return [.. events];
    }

    /// <summary>A request quest finished: by the stage it was accepted in (its region), and on the fame counter.</summary>
    public static PlayDataEvent[] RequestCompleted(int acceptStageId) =>
        [new(74, OfAcceptStage, acceptStageId), PlayDataEvent.Counter(RequestsCompleted)];

    public static PlayDataEvent[] DailyTaskCompleted() =>
        [new(QuestType, QuestTypeCondition, DailyQuestType), new(122, DailyTask)];

    public static PlayDataEvent[] StageEntered(int stageType) => [new(45, OfStageType, stageType)];

    public static PlayDataEvent[] ForceOpened(int forceId) => [new(49, OfForce, forceId), new(49, AnyForce)];

    public static PlayDataEvent[] ForceTrained(int forceId) => [new(50, OfForce, forceId), new(50, AnyForce)];

    public static PlayDataEvent[] ForcePromoted(int forceId) => [new(51, OfForce, forceId), new(51, AnyForce)];

    /// <summary>The total of all Inner Force panel levels reached (absolute).</summary>
    public static PlayDataEvent[] ForceLevelsReached() => [new(79, Reach)];

    /// <summary>The stage a Mystique reached (absolute).</summary>
    public static PlayDataEvent[] MystiqueStageReached(int holyStuffId) => [new(53, Reach, holyStuffId)];

    public static PlayDataEvent[] GuildCreated() => [new(55, Any), new(93, Any)];

    public static PlayDataEvent[] GuildJoined() => [new(56, Any), new(93, Any)];

    /// <summary>The level a building reached (absolute), by its building group.</summary>
    public static PlayDataEvent[] BuildingLevelReached(int buildingGroup) => [new(78, Reach, buildingGroup)];

    public static PlayDataEvent[] SpiritObtained(int grade) => [new(84, Any, grade)];

    /// <summary>A material composition (spirit stones), by the materials' main and sub type.</summary>
    public static PlayDataEvent[] MaterialsComposed(int mainType, int subType) => [new(86, Any, mainType, subType)];

    public static PlayDataEvent[] Unsealed() => [new(87, Any)];

    /// <summary>A Mystery episode (scroll) finished, by its episode type.</summary>
    public static PlayDataEvent[] MysteryScrollCompleted(int episodeType) => [new(88, Any, episodeType)];

    public static PlayDataEvent[] CodexCompleted() => [new(89, Any)];

    public static PlayDataEvent[] GuildSupported() => [new(90, Any)];

    public static PlayDataEvent[] GuildDonated() => [new(91, Any)];

    public static PlayDataEvent[] SiegeFought(bool won) => won ? [new(92, Any), new(92, Win)] : [new(92, Any)];

    /// <summary>The master of the guild that won a castle siege.</summary>
    public static PlayDataEvent[] SiegeWonAsLeader() => [new(92, WinnerLeader)];

    /// <summary>The castle siege ranking score reached (absolute).</summary>
    public static PlayDataEvent[] SiegeScoreReached() => [new(92, Score)];

    public static PlayDataEvent[] ValleyConquestFought(bool won) =>
        won ? [new(94, Any), new(94, Win)] : [new(94, Any)];

    public static PlayDataEvent[] SabukClashWonAsLeader() => [new(104, WinnerLeader)];

    public static PlayDataEvent[] SpiritTranscended() => [new(96, Attempt)];

    public static PlayDataEvent[] MagicStoneTranscended(bool succeeded) =>
        [new(97, Attempt), new(97, succeeded ? Success : Failure)];

    /// <summary>A spirit treasure special enhancement attempt; a great failure (the treasure destroyed) is a failure.</summary>
    public static PlayDataEvent[] SpiritTreasureTranscended(bool succeeded) =>
        [new(99, Attempt), new(99, succeeded ? Success : Failure)];

    /// <summary>An Altar of Sublimation attempt of one recipe (ITEM_LOFTY_MATERIAL.LoftyId), whatever its outcome.</summary>
    public static PlayDataEvent[] Sublimated(int loftyId) => [new(121, Any, loftyId)];

    public static PlayDataEvent[] ClosedTrainingAttempted(bool succeeded) =>
        [new(98, Attempt), new(98, succeeded ? Success : Failure)];

    /// <summary>The total of all closed training levels reached (absolute).</summary>
    public static PlayDataEvent[] ClosedTrainingTotalReached() => [new(98, TotalGrade), new(112, TotalGrade)];

    /// <summary>A Dragon Forge (equipment refine) attempt and its outcome.</summary>
    public static PlayDataEvent[] DragonForged(bool succeeded) => [new(109, Any), new(109, succeeded ? Success : Failure)];

    public static PlayDataEvent[] AdWatched() => [new(101, Any)];

    public static PlayDataEvent[] GachaSummoned(int gachaType) => [new(103, Any, gachaType)];

    /// <summary>One disenchant use, counted once overall and once for each grade among the disenchanted items.</summary>
    public static PlayDataEvent[] Disenchanted(IEnumerable<int> grades) =>
        [new(115, Any), .. grades.Distinct().Select(grade => new PlayDataEvent(115, OfGrade, grade))];

    public static PlayDataEvent[] Prayed(int prayType) => [new(116, Any, prayType)];

    public static PlayDataEvent[] Awakened(int mainType, int subType) => [new(117, OfType, mainType, subType)];

    public static PlayDataEvent[] DeadValleyFinished(bool mvp) => mvp ? [new(110, Any), new(110, Mvp)] : [new(110, Any)];

    public static PlayDataEvent[] DivineChartRestored(int chartGroup) => [new(125, Success, chartGroup)];

    public static PlayDataEvent[] DragonArtifactInherited(int grade) => [new(113, OfItemGrade, grade)];

    public static PlayDataEvent[] DragonArtifactEnhanced(int grade) => [new(114, OfItemGrade, grade)];

    /// <summary>
    /// An Arena match played to its end: counted once, plus as a win or a loss (a draw is neither). A fighter who left
    /// before the end counts nothing.
    /// </summary>
    public static PlayDataEvent[] ArenaMatchFinished(bool won, bool lost)
    {
        PlayDataEvent[] finished = [new(ArenaType, ArenaFinished)];

        if (won)
        {
            return [.. finished, new(ArenaType, ArenaWin)];
        }

        return lost ? [.. finished, new(ArenaType, ArenaLoss)] : finished;
    }

    /// <summary>A Competitive Raid played (any raid and the dungeon itself), and won when the own team took it.</summary>
    public static PlayDataEvent[] CompeteRaidPlayed(int dungeonId, bool won) =>
        won ? [new(CompeteRaidType, Any, dungeonId), new(CompeteRaidType, Win, dungeonId)] : [new(CompeteRaidType, Any, dungeonId)];
}
