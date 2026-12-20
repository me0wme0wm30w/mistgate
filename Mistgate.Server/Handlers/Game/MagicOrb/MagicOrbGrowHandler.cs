using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_MAGIC_ORB_GROW {grow_item_uid, use_item_list}: feed exp materials (ITEM_MAGICORB_GROW GrowExp, rolls
/// normal / success / great success multiply exp by GrowExpRatio_* %) and level the orb by ITEM_MAGICORB_LEVEL.ReqExp
/// up to ITEM_MAGICORB.MagicOrbMaxLevel -> GAME_CLIENT_MAGIC_ORB_GROW.
/// </summary>
[Packet(PacketType.ClientGameMagicOrbGrow)]
public sealed class MagicOrbGrowHandler(ItemOpsService itemOps, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MAGIC_ORB_GROW>
{
    private const int NormalGrowth = 0;
    private const int SuccessGrowth = 1;
    private const int GreatSuccessGrowth = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_ORB_GROW req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_MAGIC_ORB_GROW();
        var orb = await itemOps.FindAsync(characterId, req.GrowItemUid);
        var definition = orb is null ? null : itemOps.Def(orb.ItemIndex);
        var changes = new ItemChanges();

        if (orb is null || definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
            await ctx.SendAsync(PacketType.GameClientMagicOrbGrow, reply);
            return;
        }

        int maxLevel = itemOps.Table("ITEM_MAGICORB").Find("ItemId", orb.ItemIndex)?.Int("MagicOrbMaxLevel") ?? 0;
        if (maxLevel > 0 && orb.Level >= maxLevel)
        {
            reply.Result = ItemOpsService.ErrMax;
            await ctx.SendAsync(PacketType.GameClientMagicOrbGrow, reply);
            return;
        }

        var (feeds, costs) = await CollectFeedsAsync(characterId, req);
        var materialUids = req.UseItemList.Select(use => (use.ItemUid, Math.Max(1, use.Count)));
        reply.Result = feeds.Count == 0
            ? ItemOpsService.ErrMaterial
            : await itemOps.ChargeAsync(characterId, changes, costs: costs, uids: materialUids, exclude: [orb.Id]);

        if (reply.Result == ItemOpsService.Ok)
        {
            var useResult = new _use_item_result { GrowItemUid = req.GrowItemUid };
            var exp = RollExp(feeds, useResult);

            orb.Exp += (int)Math.Min(int.MaxValue - orb.Exp, exp);
            orb.Level = Math.Max(1, orb.Level);
            LevelUp(orb, definition, maxLevel);
            await itemOps.SaveAsync();

            reply.UseItemResultList.Add(useResult);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.Add(ItemOpsService.View(orb));

        await ctx.SendAsync(PacketType.GameClientMagicOrbGrow, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }

    /// <summary>The grow rows of the fed materials with their counts, and the currency each feed costs.</summary>
    private async Task<(List<(CsvRow Row, int Count)> Feeds, List<(int, long)> Costs)> CollectFeedsAsync(
        long characterId,
        CLIENT_GAME_MAGIC_ORB_GROW req)
    {
        var growTable = itemOps.Table("ITEM_MAGICORB_GROW");
        var materials = await itemOps.Inv.FindManyAsync(characterId, req.UseItemList.Select(use => (long)use.ItemUid));
        var costs = new List<(int, long)>();
        var feeds = new List<(CsvRow Row, int Count)>();

        foreach (var use in req.UseItemList)
        {
            var material = materials.FirstOrDefault(item => item.Id == (long)use.ItemUid);
            var row = material is null ? null : growTable.Find("ItemId", material.ItemIndex);
            if (row is null)
            {
                continue;
            }

            int count = Math.Max(1, use.Count);
            feeds.Add((row, count));
            costs.Add((row.Int("GrowCostType"), row.Long("GrowCostCount") * count));
        }

        return (feeds, costs);
    }

    /// <summary>
    /// Rolls every fed unit, tallies the outcomes into <paramref name="useResult"/> and returns the total exp.
    /// </summary>
    private static long RollExp(List<(CsvRow Row, int Count)> feeds, _use_item_result useResult)
    {
        long exp = 0;

        foreach (var (row, count) in feeds)
        {
            for (int unit = 0; unit < count; unit++)
            {
                var outcomes = new[]
                {
                    (Kind: NormalGrowth, Rate: row.Int("GrowRate_Normal")),
                    (Kind: SuccessGrowth, Rate: row.Int("GrowRate_Success")),
                    (Kind: GreatSuccessGrowth, Rate: row.Int("GrowRate_GreatSuccess")),
                };
                int kind = outcomes[Math.Max(0, ItemOpsService.Pick(outcomes, outcome => outcome.Rate))].Kind;

                int ratio = kind switch
                {
                    GreatSuccessGrowth => row.Int("GrowExpRatio_GreatSuccess"),
                    SuccessGrowth => row.Int("GrowExpRatio_Success"),
                    _ => row.Int("GrowExpRatio_Normal"),
                };
                exp += row.Long("GrowExp") * Math.Max(100, ratio) / 100;

                if (kind == GreatSuccessGrowth)
                {
                    useResult.GreatSuccessCount++;
                }
                else if (kind == SuccessGrowth)
                {
                    useResult.SuccessCount++;
                }
                else
                {
                    useResult.NormalCount++;
                }
            }
        }

        return exp;
    }

    private void LevelUp(InventoryItem orb, CsvRow definition, int maxLevel)
    {
        var levels = itemOps.Table("ITEM_MAGICORB_LEVEL").Rows
            .Where(level => level.Int("MainType") == definition.Int("MainType")
                && level.Int("SubType") == definition.Int("SubType")
                && level.Int("Grade") == definition.Int("Grade"))
            .ToList();

        while (maxLevel == 0 || orb.Level < maxLevel)
        {
            var level = levels.FirstOrDefault(candidate => candidate.Int("Level") == orb.Level);
            if (level is null || orb.Exp < level.Int("ReqExp"))
            {
                break;
            }

            orb.Exp -= level.Int("ReqExp");
            orb.Level++;
        }
    }
}
