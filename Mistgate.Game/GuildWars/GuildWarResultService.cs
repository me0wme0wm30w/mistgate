using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.GuildWars;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Game.Mail;
using Mistgate.GameData;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// Outcome of the wars: stored results (<see cref="GuildWarResult"/>, one per battle so settlement is idempotent), the previous
/// round's results (brackets), dominion ownership changes and reward mails. A stored result counts on the fighters'
/// play-data counters (<see cref="GuildWarPlayDataService"/>).
/// </summary>
public sealed class GuildWarResultService(
    GuildService guilds,
    DominionOwnershipService ownership,
    MailService mail,
    GuildWarPlayDataService playData)
{
    private const int RewardMoneyColumns = 2;

    public GameTables Data => guilds.Data;

    public MailService Mail => mail;

    private DbSet<GuildWarResult> Results => guilds.Db.Set<GuildWarResult>();

    /// <summary>
    /// Store a battle's result once, with every fighter's final score (false = it was settled before, e.g. replayed after a
    /// restart). <paramref name="offenseBid"/> is the siege attacker's winning auction bid.
    /// </summary>
    public async Task<bool> SaveAsync(
        GuildWarBattle battle,
        long winner,
        long loser,
        bool calledGame = false,
        long offenseBid = 0)
    {
        var kind = (int)battle.Kind;
        var cycle = battle.ResultCycle;

        var alreadySettled = await Results.AnyAsync(result => result.Kind == kind
            && result.SiteId == battle.SiteId
            && result.Cycle == cycle
            && result.Round == battle.Round
            && result.Slot == battle.Slot
            && result.WorldId == battle.WorldId);

        if (alreadySettled)
        {
            return false;
        }

        var mvp = battle.Mvp(winner) ?? battle.Mvp();

        Results.Add(new GuildWarResult
        {
            Kind = kind,
            SiteId = battle.SiteId,
            Cycle = cycle,
            Round = battle.Round,
            Slot = battle.Slot,
            WorldId = battle.WorldId,
            WinnerGuildId = winner,
            LoserGuildId = loser,
            WinnerScore = battle.GuildScore.GetValueOrDefault(winner),
            LoserScore = battle.GuildScore.GetValueOrDefault(loser),
            MvpCharacterId = mvp?.CharacterId ?? 0,
            MvpName = mvp?.Name ?? "",
            CalledGame = calledGame,
            WinnerCamp = battle.CampOf(winner),
            OffenseBid = offenseBid,
            ObjectiveDestroyed = battle.ObjectiveDestroyed,
            Fighters = battle.Users.Values.Select(Fighter).ToList(),
        });
        await guilds.SaveAsync();
        await playData.CountAsync(battle, winner);

        return true;
    }

    private static GuildWarResultFighter Fighter(GuildWarUserScore user) => new()
    {
        CharacterId = user.CharacterId,
        Name = user.Name,
        GuildId = user.GuildId,
        Camp = user.Camp,
        ClassId = user.ClassId,
        PlayerKill = user.PlayerKill,
        Occupation = user.Occupation,
        MonsterKill = user.MonsterKill,
        FirstScoreAt = user.FirstScoreAt,
    };

    /// <summary>
    /// The most recent stored result of a war site (of one world's battle when <paramref name="worldId"/> is given), with its
    /// fighters (null = never fought).
    /// </summary>
    public Task<GuildWarResult?> LatestAsync(GuildWarKind kind, int siteId, int? worldId = null)
    {
        return Results
            .Include(r => r.Fighters)
            .Where(r => r.Kind == (int)kind && r.SiteId == siteId)
            .Where(r => worldId == null || r.WorldId == worldId)
            .OrderByDescending(r => r.EndedAt)
            .ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync();
    }

    /// <summary>Results of a war cycle (operator runs are stored under the negated cycle).</summary>
    public Task<List<GuildWarResult>> OfCycleAsync(GuildWarKind kind, int siteId, long cycle)
    {
        return Results
            .Where(r => r.Kind == (int)kind && r.SiteId == siteId && r.Cycle == cycle)
            .OrderBy(r => r.Round)
            .ThenBy(r => r.Slot)
            .ToListAsync();
    }

    /// <summary>Cycle key of the most recent results of a war (0 = none).</summary>
    public Task<long> LatestCycleAsync(GuildWarKind kind)
    {
        return Results
            .Where(r => r.Kind == (int)kind)
            .OrderByDescending(r => r.EndedAt)
            .Select(r => r.Cycle)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Results of <paramref name="round"/>: of the segment's cycle; for an operator run (each its own cycle) the most recent results
    /// of that round, so forced rounds chain like a scheduled cycle.
    /// </summary>
    public async Task<List<GuildWarResult>> RoundAsync(GuildWarSegment segment, int round)
    {
        if (round < 1)
        {
            return [];
        }

        var cycleResults = await OfCycleAsync(segment.Kind, segment.SiteId, segment.ResultCycle);
        var sameCycle = cycleResults.Where(r => r.Round == round).ToList();
        if (sameCycle.Count > 0 || !segment.Forced)
        {
            return sameCycle;
        }

        var kind = (int)segment.Kind;
        var latestCycle = await Results
            .Where(r => r.Kind == kind && r.SiteId == segment.SiteId && r.Round == round)
            .OrderByDescending(r => r.EndedAt)
            .Select(r => r.Cycle)
            .FirstOrDefaultAsync();

        if (latestCycle == 0)
        {
            return [];
        }

        return await Results
            .Where(r => r.Kind == kind && r.SiteId == segment.SiteId && r.Round == round && r.Cycle == latestCycle)
            .ToListAsync();
    }

    /// <summary>
    /// A dominion / war site changes hands (<see cref="DominionOwnershipService.TransferAsync"/>); MAIL_PRESET
    /// <paramref name="changeMail"/> to the new owner's master and <paramref name="returnMail"/> to the previous owner's master.
    /// </summary>
    public async Task ChangeOwnerAsync(int dominionId, long guildId, int changeMail, int returnMail)
    {
        var previousOwner = await ownership.TransferAsync(dominionId, guildId);
        if (previousOwner == guildId)
        {
            return;
        }

        if (changeMail > 0 && await guilds.FindAsync(guildId) is { } newOwner)
        {
            await mail.SendPresetAsync(newOwner.MasterId, changeMail);
        }

        if (returnMail > 0 && previousOwner > 0 && await guilds.FindAsync(previousOwner) is { } oldOwner)
        {
            await mail.SendPresetAsync(oldOwner.MasterId, returnMail);
        }
    }

    /// <summary>A reward row (MailPresetId + RewardMoneyId0N/Cnt0N + RewardItemUseId01/Cnt01) mailed to one character.</summary>
    public async Task MailRewardRowAsync(long characterId, CsvRow row)
    {
        var items = new List<(int, int)>();
        var costs = new List<(int, long)>();

        for (var column = 1; column <= RewardMoneyColumns; column++)
        {
            var moneyId = row.Int($"RewardMoneyId0{column}");
            var amount = row.Long($"RewardMoneyCnt0{column}");
            if (moneyId > 0 && amount > 0)
            {
                costs.Add((moneyId, amount));
            }
        }

        var itemUseId = row.Int("RewardItemUseId01");
        if (itemUseId > 0)
        {
            items.Add((itemUseId, Math.Max(1, row.Int("RewardItemCnt01"))));
        }

        await mail.SendPresetAsync(characterId, row.Int("MailPresetId"), items, costs);
    }

    /// <summary>Guild funds reward (R*_WinRewardGuildMoney*, Reward_GuildMoney*, Reward_Money*).</summary>
    public async Task AddGuildMoneyAsync(long guildId, int moneyId, long amount)
    {
        if (guildId <= 0 || moneyId <= 0 || amount <= 0)
        {
            return;
        }

        await guilds.AddCurrencyAsync(guildId, moneyId, amount);
        await guilds.SaveAsync();
    }
}
