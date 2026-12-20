using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.Party;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// The condition / cost rules shared by every world-travel feature (server transfer, expedition, Domination server).
/// Conditions: SERVER_CHANGE_CONDITION rows of the feature (<see cref="ServerChangeFlow"/>), each row checks
/// ChangeCondtionType1 (value / value2) and/or ChangeCondtionType2 (value); CategoryType 2 rows only apply to
/// assassin-mode expeditions. Costs: SERVER_CHANGE_COST row of the feature for the character level
/// (ServerChangeCostType 1 = money NeedMoneyType x NeedMoneyValue, 2 = item NeedItemUseId x NeedItemCount). Logs under
/// the ServerChangeService category.
/// </summary>
public sealed class ServerChangeRulesService(
    GameDbContext db,
    GameTables data,
    PartyRegistry parties,
    ProfileService profiles,
    ItemOpsService itemOps,
    GuildRankService guildRanks,
    ConquerRulesRegistry conquer,
    ILogger<ServerChangeRulesService> log)
{
    // Condition check codes (ChangeCondtionType1 / ChangeCondtionType2); the texts come from ChangeCondtionGroupName.

    /// <summary>"Character Level: Lv. {1} or higher".</summary>
    public const int CheckLevel = 1;

    /// <summary>"Character Location: {1}" (STAGE id).</summary>
    public const int CheckStage = 2;

    /// <summary>"Time Left until Server Transfer...": seconds since the last transfer.</summary>
    public const int CheckDelay = 3;

    /// <summary>"No internal injuries, Lost Items, restored EXP data".</summary>
    public const int CheckInjury = 4;

    public const int CheckLostItem = 5;

    public const int CheckLostExp = 6;

    /// <summary>"Not in a clan".</summary>
    public const int CheckNoGuild = 7;

    /// <summary>"No items registered for sale in the Unified Market or awaiting settlement".</summary>
    public const int CheckTradeRegister = 8;

    public const int CheckTradeClose = 9;

    public const int CheckTradeCalculate = 10;

    /// <summary>"Shop: No items to claim in product storage".</summary>
    public const int CheckCashBag = 11;

    /// <summary>"No item registered for unsealing".</summary>
    public const int CheckUnsealingRegister = 16;

    public const int CheckUnsealingGet = 17;

    /// <summary>"Not in a party (including Raid Party)".</summary>
    public const int CheckNoParty = 18;

    /// <summary>"Owned Assassin Mode Item: {1}" (value = item, value2 = count).</summary>
    public const int CheckAssassinItem = 27;

    /// <summary>"Time Left for Domination Server: {1} min or more" (seconds).</summary>
    public const int CheckConquerTimeLeft = 40;

    /// <summary>"Owned Domination Server Entries".</summary>
    public const int CheckConquerEntries = 41;

    /// <summary>"Clan Ranking: Within {1}".</summary>
    public const int CheckGuildRank = 101;

    /// <summary>"Time Left for Expedition: {1} min or more" (seconds).</summary>
    public const int CheckExpeditionTimeLeft = 102;

    /// <summary>"Need to join a clan before Expedition opens".</summary>
    public const int CheckGuildJoinedBefore = 104;

    /// <summary>"No unchecked mail (Mail data is nontransferable)".</summary>
    public static readonly int[] MailChecks = [12, 13, 14, 15, 19];

    /// <summary>SERVER_CHANGE_COST.ServerChangeCostType: money.</summary>
    public const int CostMoney = 1;

    /// <summary>SERVER_CHANGE_COST.ServerChangeCostType: item.</summary>
    public const int CostItem = 2;

    /// <summary>SERVER_CHANGE_CONDITION.CategoryType of rows that only apply to assassin-mode expeditions.</summary>
    public const int CategoryAssassin = 2;

    /// <summary>
    /// Seconds a character must wait between transfers: the CheckDelay value of the transfer conditions (432000 = 5
    /// days).
    /// </summary>
    public long TransferDelaySeconds
    {
        get
        {
            return Conditions(ServerChangeFlow.Transfer)
                .Select(row => row.Int("ChangeCondtionType1") == CheckDelay ? row.Long("ChangeCondtionType1Value") : 0)
                .DefaultIfEmpty(0)
                .Max();
        }
    }

    public IEnumerable<CsvRow> Conditions(ServerChangeFlow flow)
    {
        return data.Table("SERVER_CHANGE_CONDITION").Where("ChangeCondtionType", (int)flow);
    }

    /// <summary>The stage a feature must be started from (CheckStage value), 0 = anywhere.</summary>
    public int RequiredStage(ServerChangeFlow flow)
    {
        return Conditions(flow)
            .Select(row => row.Int("ChangeCondtionType1") == CheckStage ? row.Int("ChangeCondtionType1Value") : 0)
            .FirstOrDefault(stageId => stageId > 0);
    }

    /// <summary>
    /// Every condition row of the feature; returns 0 or the PacketError of the first failing one. <paramref
    /// name="window"/> is the expedition window / Domination round (time-left and clan-join checks), <paramref
    /// name="roundUses"/> the entries used this round.
    /// </summary>
    public async Task<int> CheckAsync(
        Character character,
        ServerChangeFlow flow,
        bool assassin = false,
        TravelWindow? window = null,
        int roundUses = 0)
    {
        var now = UnixTime.Now;
        var checker = new ServerChangeConditionChecker(db, parties, profiles, itemOps, guildRanks, conquer);

        foreach (var row in Conditions(flow))
        {
            if (row.Int("CategoryType") == CategoryAssassin && !assassin)
            {
                continue;
            }

            (int Check, long Value, long Value2)[] checks =
            [
                (
                    row.Int("ChangeCondtionType1"),
                    row.Long("ChangeCondtionType1Value"),
                    row.Long("ChangeCondtionType1Value2")
                ),
                (row.Int("ChangeCondtionType2"), row.Long("ChangeCondtionType2Value"), 0L),
            ];

            foreach (var (check, value, value2) in checks.Where(entry => entry.Check > 0))
            {
                var error = await checker.CheckAsync(character, flow, check, value, value2, window, roundUses, now);
                if (error == 0)
                {
                    continue;
                }

                log.LogInformation(
                    "server change: {Name} fails {Flow} condition {Row} (check {Check} value {Value})",
                    character.Name,
                    flow,
                    row["Id"],
                    check,
                    value);

                return error;
            }
        }

        return 0;
    }

    /// <summary>
    /// Take the feature's SERVER_CHANGE_COST for the character level. Returns 0 or ShortageItem / ShortageCost of the
    /// feature.
    /// </summary>
    public async Task<int> ChargeAsync(Character character, ServerChangeFlow flow, ItemChanges changes)
    {
        var row = data.Table("SERVER_CHANGE_COST")
            .Where("ChangeCondtionType", (int)flow)
            .FirstOrDefault(cost => IsInLevelBand(cost, character.Level));

        if (row is null)
        {
            return 0;
        }

        var isExpedition = flow == ServerChangeFlow.Expedition;

        if (row.Int("ServerChangeCostType") == CostItem)
        {
            var itemCost = (row.Int("NeedItemUseId"), Math.Max(1, row.Long("NeedItemCount")));
            var result = await itemOps.ChargeAsync(character.Id, changes, materials: [itemCost]);

            if (result != ItemOpsService.Ok)
            {
                return isExpedition
                    ? (int)PacketError.ServerExpeditionShortageItem
                    : (int)PacketError.ServerChangeShortageItem;
            }
        }
        else
        {
            var moneyCost = (row.Int("NeedMoneyType"), row.Long("NeedMoneyValue"));
            var result = await itemOps.ChargeAsync(character.Id, changes, costs: [moneyCost]);

            if (result != ItemOpsService.Ok)
            {
                return isExpedition
                    ? (int)PacketError.ServerExpeditionShortageCost
                    : (int)PacketError.ServerChangeShortageCost;
            }
        }

        return 0;
    }

    private static bool IsInLevelBand(CsvRow cost, int level)
    {
        var minLevel = cost.Int("MinLevel");

        return level >= minLevel && level <= Math.Max(minLevel, cost.Int("MaxLevel"));
    }
}
