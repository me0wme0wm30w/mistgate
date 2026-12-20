using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Force;
using Mistgate.Game.Achievements;
using Mistgate.Game.Costs;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Force;

/// <summary>
/// Force panels (CHARACTER_FORCE): learning (open items), level-ups through hard training (CHARACTER_FORCE_LEVEL,
/// optional training time finished by UPGRADE_APPLY) and the four blood slots (CHARACTER_FORCE_BLOOD). Opening a panel,
/// each panel level-up and each blood slot level gained count on the Inner Force play-data counters.
/// </summary>
public sealed class ForceService(GameDbContext db, GameTables data, CharacterCostService costs, PlayDataService playData)
{
    public const int BloodSlots = 4;

    private const int OpenMaterialSlots = 3;
    private const int TrainingMaterialSlots = 4;
    private const int BloodMaterialSlots = 2;
    private const int ChanceScale = 10000;
    private const long SecondsPerMinute = 60;

    public CsvRow? Panel(int forceId) => data.Table("CHARACTER_FORCE").Find("ForcePanelID", forceId);

    public CsvRow? LevelRow(int forceId, int level)
    {
        return data.Table("CHARACTER_FORCE_LEVEL")
            .Where("ForcePanelID", forceId)
            .FirstOrDefault(row => row.Int("ForcePanelLevel") == level);
    }

    public Task<List<CharacterForce>> ListAsync(long characterId)
    {
        return db.Set<CharacterForce>().Where(force => force.CharacterId == characterId).ToListAsync();
    }

    public Task<List<CharacterForceBlood>> BloodsAsync(long characterId)
    {
        return db.Set<CharacterForceBlood>().Where(blood => blood.CharacterId == characterId).ToListAsync();
    }

    public Task<CharacterForce?> FindAsync(long characterId, int forceId)
    {
        return db.Set<CharacterForce>().FirstOrDefaultAsync(force => force.CharacterId == characterId && force.ForceId == forceId);
    }

    public static _force_info View(CharacterForce force) => new()
    {
        ForceId = force.ForceId,
        Level = force.Level,
        UpgradeTime = force.UpgradeTime,
    };

    public async Task<ForceOutcome> LearnAsync(long characterId, int forceId)
    {
        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId);
        if (character is null)
        {
            return Fail((int)PacketError.CommonNotExistsCharacter);
        }

        if (Panel(forceId) is not { } panel)
        {
            return Fail((int)PacketError.ForceNotExtisForce);
        }

        var panelClass = panel.Int("ClassId");
        if (panelClass > 0 && panelClass != character.ClassId)
        {
            return Fail((int)PacketError.ForceWrongClass);
        }

        if (await FindAsync(characterId, forceId) is not null)
        {
            return Fail((int)PacketError.ForceAlreadyLearnForce);
        }

        var deleted = new List<_stack_item_info>();
        var materials = Enumerable.Range(1, OpenMaterialSlots)
            .Select(slot => (panel.Int($"ForcePanel_OpenUseId_{slot}"), panel.Int($"ForcePanel_OpenItemValue_{slot}")));
        if (!await costs.TryPayAsync(characterId, materials, deleted))
        {
            return Fail((int)PacketError.ForceSmallItem);
        }

        var force = new CharacterForce { CharacterId = characterId, ForceId = forceId, Level = 1 };
        db.Set<CharacterForce>().Add(force);
        await db.SaveChangesAsync();
        await playData.RecordAsync(null, characterId, PlayDataEvents.ForceOpened(forceId));

        return new(0, force, deleted, []);
    }

    /// <summary>Hard training: pay the level's costs; instant level-up when it has no training time, else a timer.</summary>
    public async Task<ForceOutcome> UpgradeAsync(long characterId, int forceId)
    {
        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId);
        var force = await FindAsync(characterId, forceId);
        if (character is null)
        {
            return Fail((int)PacketError.CommonNotExistsCharacter);
        }

        if (force is null)
        {
            return Fail((int)PacketError.ForceNotExtisForce);
        }

        if (force.UpgradeTime > 0)
        {
            return Fail((int)PacketError.ForceAlreadyUpgrade);
        }

        if (LevelRow(forceId, force.Level) is not { } levelRow || NextLevel(levelRow) is not { } nextLevel)
        {
            return Fail((int)PacketError.ForceMaxLevel);
        }

        if (character.Level < levelRow.Int("HardTraining_NeedLevel"))
        {
            return Fail((int)PacketError.ForceSmallCharacterLevel);
        }

        var deleted = new List<_stack_item_info>();
        var paid = new List<_cost_info>();
        var materials = Enumerable.Range(1, TrainingMaterialSlots)
            .Select(slot => (levelRow.Int($"HardTraining_NeedUseId0{slot}"), levelRow.Int($"HardTraining_NeedItem0{slot}Count")));
        var money = new[] { (levelRow.Int("HardTraining_NeedCostId"), levelRow.Long("HardTraining_NeedCostCount")) };
        if (!await costs.TryPayAsync(characterId, materials, money, deleted, paid))
        {
            return Fail((int)PacketError.ForceSmallCost);
        }

        var trainingMinutes = levelRow.Int("HardTraining_Time");
        if (trainingMinutes > 0)
        {
            force.UpgradeTime = (int)(UnixTime.Now + trainingMinutes * SecondsPerMinute);
        }
        else
        {
            force.Level = nextLevel;
            force.UpgradeTime = 0;
        }

        await db.SaveChangesAsync();

        if (trainingMinutes <= 0)
        {
            await CountPromotionAsync(characterId, forceId);
        }

        return new(0, force, deleted, paid);
    }

    /// <summary>Finish a running hard training: free once the timer elapsed, otherwise pays the pass item.</summary>
    public async Task<ForceOutcome> ApplyAsync(long characterId, int forceId)
    {
        var force = await FindAsync(characterId, forceId);
        if (force is null)
        {
            return Fail((int)PacketError.ForceNotExtisForce);
        }

        if (force.UpgradeTime == 0)
        {
            return Fail((int)PacketError.ForceNotUpgrade);
        }

        if (LevelRow(forceId, force.Level) is not { } levelRow || NextLevel(levelRow) is not { } nextLevel)
        {
            return Fail((int)PacketError.ForceMaxLevel);
        }

        var deleted = new List<_stack_item_info>();
        var remainingSeconds = force.UpgradeTime - UnixTime.Now;
        if (remainingSeconds > 0)
        {
            var minutesPerItem = Math.Max(1, levelRow.Int("HardTraining_Pass_NeedItem_UseTime"));
            var passCount = (int)Math.Ceiling(remainingSeconds / (double)SecondsPerMinute / minutesPerItem);
            if (!await costs.TryPayAsync(characterId, [(levelRow.Int("HardTraining_Pass_NeedUseId"), passCount)], deleted))
            {
                return Fail((int)PacketError.ForceNotOverTimeUpgrade);
            }
        }

        force.Level = nextLevel;
        force.UpgradeTime = 0;
        await db.SaveChangesAsync();
        await CountPromotionAsync(characterId, forceId);

        return new(0, force, deleted, []);
    }

    /// <summary>One blood training step (success chance TrainingChanceSucc / 10000). Failure still consumes the materials.</summary>
    public async Task<ForceBloodOutcome> UpgradeBloodAsync(long characterId, int forceId, int slot,
        List<_stack_item_info>? deleted = null, List<_cost_info>? paid = null)
    {
        deleted ??= [];
        paid ??= [];

        if (await FindAsync(characterId, forceId) is null || Panel(forceId) is not { } panel)
        {
            return new((int)PacketError.ForceNotExtisForce, null, deleted, paid);
        }

        if (slot is < 1 or > BloodSlots)
        {
            return new((int)PacketError.ForceBloodOverflowSlotRange, null, deleted, paid);
        }

        var bloods = db.Set<CharacterForceBlood>();
        var blood = await bloods.FirstOrDefaultAsync(row =>
            row.CharacterId == characterId && row.ForceId == forceId && row.BloodSlotId == slot);
        var currentLevel = blood?.Level ?? 0;

        var levelRow = data.Table("CHARACTER_FORCE_BLOOD")
            .Where("BloodSetID", panel.Int("BloodSetID"))
            .FirstOrDefault(row => row.Int("BloodLevel") == currentLevel + 1);
        if (levelRow is null)
        {
            return new((int)PacketError.ForceBloodMaxLevel, blood, deleted, paid);
        }

        var materials = Enumerable.Range(1, BloodMaterialSlots)
            .Select(index => (
                levelRow.Int($"Blood{slot}_Training_NeedUse0{index}Id"),
                levelRow.Int($"Blood{slot}_Training_NeedItem0{index}Count")));
        if (!await costs.TryPayAsync(characterId, materials, [], deleted, paid))
        {
            return new((int)PacketError.ForceBloodSmallCost, blood, deleted, paid);
        }

        if (blood is null)
        {
            blood = new CharacterForceBlood { CharacterId = characterId, ForceId = forceId, BloodSlotId = slot };
            bloods.Add(blood);
        }

        var successChance = levelRow["TrainingChanceSucc"] == "" ? ChanceScale : levelRow.Int("TrainingChanceSucc");
        var succeeded = Random.Shared.Next(ChanceScale) < successChance;
        if (succeeded)
        {
            blood.Level = currentLevel + 1;
        }

        await db.SaveChangesAsync();

        if (succeeded)
        {
            await playData.RecordAsync(null, characterId, PlayDataEvents.ForceTrained(forceId));
        }

        return new(succeeded ? 0 : (int)PacketError.ForceBloodUpgradeFailure, blood, deleted, paid);
    }

    public static _force_blood_info View(CharacterForceBlood blood)
    {
        return new _force_blood_info
        {
            ForceId = blood.ForceId,
            BloodSlotId = blood.BloodSlotId,
            BloodSlotLevel = blood.Level,
        };
    }

    private static ForceOutcome Fail(int error) => new(error, null, [], []);

    /// <summary>A panel level-up on the Inner Force play-data counters, with the total of all panel levels reached.</summary>
    private async Task CountPromotionAsync(long characterId, int forceId)
    {
        await playData.RecordAsync(null, characterId, PlayDataEvents.ForcePromoted(forceId));

        var totalLevels = await db.Set<CharacterForce>()
            .Where(force => force.CharacterId == characterId)
            .SumAsync(force => force.Level);
        await playData.RecordAsync(null, characterId, PlayDataEvents.ForceLevelsReached(), totalLevels);
    }

    private int? NextLevel(CsvRow levelRow)
    {
        var nextLevelId = levelRow.Int("HardTraining_Succecs_ForceLevel");
        if (nextLevelId <= 0)
        {
            return null;
        }

        var nextLevel = data.Table("CHARACTER_FORCE_LEVEL").Find("ForceLevelID", nextLevelId)?.Int("ForcePanelLevel") ?? 0;

        return nextLevel > 0 ? nextLevel : null;
    }
}
