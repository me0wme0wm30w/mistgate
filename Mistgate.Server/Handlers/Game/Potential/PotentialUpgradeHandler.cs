using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Potential;

/// <summary>
/// CLIENT_GAME_POTENTIAL_UPGRADE {potential_id}: next POTENTIAL_TRAINING level for the class (CostMoney*, CostItem0n,
/// Training_SuccessRate); POTENTIAL.UnLockPotential0n prerequisites must be met -> GAME_CLIENT_POTENTIAL_UPGRADE.
/// </summary>
[Packet(PacketType.ClientGamePotentialUpgrade)]
public sealed class PotentialUpgradeHandler(ItemOpsService itemOps, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_POTENTIAL_UPGRADE>
{
    private const int UnlockPrerequisiteCount = 4;
    private const int CostItemCount = 4;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_POTENTIAL_UPGRADE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int potentialId = (int)req.PotentialId;
        var reply = new GAME_CLIENT_POTENTIAL_UPGRADE();
        var changes = new ItemChanges();

        var character = await itemOps.CharacterAsync(characterId);
        var definition = itemOps.Table("POTENTIAL").Find("Potential_Id", potentialId);
        var potential = await growth.GetAsync(characterId, GrowthKind.Potential, potentialId);
        var training = character is null ? null : NextTraining(potentialId, character.ClassId, potential.Level);
        bool unlocked = definition is null || await PrerequisitesMetAsync(characterId, definition);

        if (definition is null || character is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (training is null)
        {
            reply.Result = ItemOpsService.ErrMax;
        }
        else if (!unlocked)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            reply.Result = await itemOps.ChargeAsync(
                characterId,
                changes,
                ItemOpsService.Pairs(training, "CostItem{0:00}_UseId", "CostItem{0:00}_Count", CostItemCount),
                ItemOpsService.Cost(training, "CostMoney_Id", "CostMoney_Count"));

            if (reply.Result == ItemOpsService.Ok)
            {
                int successRate = training.Int("Training_SuccessRate");
                bool succeeded = successRate <= 0 || ItemOpsService.Roll(successRate);
                if (succeeded)
                {
                    potential.Level++;
                }

                reply.IsLevelupFail = !succeeded;
                await itemOps.SaveAsync();
            }
        }

        reply.PotentialInfo = new _potential_info { Id = req.PotentialId, Level = potential.Level };
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientPotentialUpgrade, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }

    private CsvRow? NextTraining(int potentialId, int classId, int currentLevel)
    {
        return itemOps.Table("POTENTIAL_TRAINING").Rows.FirstOrDefault(row =>
            row.Int("Potential_Id") == potentialId
            && row.Int("Training_Class") == classId
            && row.Int("Training_Level") == currentLevel + 1);
    }

    private async Task<bool> PrerequisitesMetAsync(long characterId, CsvRow definition)
    {
        bool unlocked = true;
        for (int index = 1; index <= UnlockPrerequisiteCount; index++)
        {
            int prerequisiteId = definition.Int($"UnLockPotential{index:00}_Id");
            if (prerequisiteId <= 0)
            {
                continue;
            }

            var prerequisite = await growth.FindAsync(characterId, GrowthKind.Potential, prerequisiteId);
            if ((prerequisite?.Level ?? 0) < definition.Int($"UnLockPotential{index:00}_Level"))
            {
                unlocked = false;
            }
        }

        return unlocked;
    }
}
