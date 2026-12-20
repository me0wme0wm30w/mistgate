using Mistgate.Game.Skills;
using Mistgate.GameData;

namespace Mistgate.Game.Achievements;

/// <summary>Endless titles (ENDLESSTITLE): a title group is owned once an achievement rewarding it was claimed.</summary>
public sealed class TitleService(GameTables data, AchievementService achievements)
{
    public CsvRow? Def(int titleId) => data.Table("ENDLESSTITLE").Find("EndlessTitleId", titleId);

    public async Task<List<int>> OwnedAsync(long characterId)
    {
        var claimed = await achievements.ClaimedAsync(characterId);

        var ownedGroups = claimed
            .Select(achievement => achievements.Def(achievement.AchievementId))
            .OfType<CsvRow>()
            .SelectMany(achievement => SkillService.ParseList(achievement["RewardEndlessTitleGroupId"]))
            .Where(group => group > 0)
            .ToHashSet();

        return data.Table("ENDLESSTITLE").Rows
            .Where(title => ownedGroups.Contains(title.Int("EndlessTitleGroupId")))
            .Select(title => title.Int("EndlessTitleId"))
            .Distinct()
            .ToList();
    }

    public async Task<bool> OwnsAsync(long characterId, int titleId)
    {
        if (titleId == 0)
        {
            return true;
        }

        var owned = await OwnedAsync(characterId);

        return owned.Contains(titleId);
    }
}
