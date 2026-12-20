using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.Game.Growth;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Crafting;

/// <summary>
/// NPC prayer (NPC_PRAY): offer MaterialCount items, roll SuccessRate, draw from the success / fail NPC_PRAY_REWARDGROUP;
/// failures add BonusFailPoint toward a bonus reward at BonusNeedPoint (<see cref="GrowthKind.Pray"/>: Exp = fail points).
/// Each prayer counts on the prayer play-data counter of its prayer.
/// </summary>
public sealed class PrayService(ItemOpsService itemOps, GrowthService growth, PlayDataService playData)
{
    public CsvRow? Def(int prayId) => itemOps.Table("NPC_PRAY").Find("PrayId", prayId);

    public async Task<InventoryItem?> RewardAsync(long characterId, int group, ItemChanges changes)
    {
        var rewards = itemOps.Table("NPC_PRAY_REWARDGROUP").Where("RewardGroupId", group).ToList();
        if (rewards.Count == 0)
        {
            return null;
        }

        var picked = rewards[Math.Max(0, ItemOpsService.Pick(rewards, row => row.Int("RewardRate")))];
        var count = Math.Max(1, picked.Int("RewardItemCount"));

        return await itemOps.GiveItemAsync(characterId, picked.Int("RewardItemId"), count, changes);
    }

    public async Task<_pray_system_info> InfoAsync(long characterId, int prayId)
    {
        var pray = await growth.FindAsync(characterId, GrowthKind.Pray, prayId);

        return new _pray_system_info
        {
            PrayId = prayId,
            PromisePoint = pray?.Level ?? 0,
            FailPoint = (int)(pray?.Exp ?? 0),
        };
    }

    public async Task<(int Result, bool Success, InventoryItem? Reward)> PrayAsync(
        long characterId,
        int prayId,
        IEnumerable<_use_item> materials,
        ItemChanges changes)
    {
        var definition = Def(prayId);
        if (definition is null)
        {
            return (ItemOpsService.ErrNotFound, false, null);
        }

        var offered = materials.Select(material => (material.ItemUid, Math.Max(1, material.Count))).ToList();
        if (offered.Sum(material => material.Item2) < Math.Max(1, definition.Int("MaterialCount")))
        {
            return (ItemOpsService.ErrMaterial, false, null);
        }

        var result = await itemOps.ChargeAsync(characterId, changes, uids: offered);
        if (result != ItemOpsService.Ok)
        {
            return (result, false, null);
        }

        var success = ItemOpsService.Roll(definition.Int("SuccessRate"));
        var rewardGroup = definition.Int(success ? "SuccessRewardGroupId" : "FailRewardGroupId");
        var reward = await RewardAsync(characterId, rewardGroup, changes);

        var pray = await growth.GetAsync(characterId, GrowthKind.Pray, prayId);
        if (!success)
        {
            pray.Exp += Math.Max(1, definition.Int("BonusFailPoint"));
        }

        pray.Level++;
        await playData.TrackAsync(null, characterId, PlayDataEvents.Prayed(prayId));

        return (ItemOpsService.Ok, success, reward);
    }

    public async Task<(int Result, InventoryItem? Reward)> BonusAsync(long characterId, int prayId, ItemChanges changes)
    {
        var definition = Def(prayId);
        var pray = await growth.FindAsync(characterId, GrowthKind.Pray, prayId);
        if (definition is null)
        {
            return (ItemOpsService.ErrNotFound, null);
        }

        var needed = Math.Max(1, definition.Int("BonusNeedPoint"));
        if (pray is null || pray.Exp < needed)
        {
            return (ItemOpsService.ErrState, null);
        }

        pray.Exp -= needed;
        var reward = await RewardAsync(characterId, definition.Int("BonusRewardGroupId"), changes);

        return (ItemOpsService.Ok, reward);
    }

    public Task SaveAsync() => itemOps.SaveAsync();
}
