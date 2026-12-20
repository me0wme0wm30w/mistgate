using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Dominions;
using Mistgate.Domain.GuildWars;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// Castle siege status and auction: the siege's state for the UI, bids (paid in guild funds), the attacker (top bid),
/// refunds of the other bids when the auction closes and of stale bids when a new auction opens.
/// </summary>
public sealed class SiegeInfoService(
    GuildService guilds,
    DominionService dominions,
    GuildWarRegistry registry,
    ILogger<SiegeInfoService> log)
{
    /// <summary>Guild currency bids are paid in when the siege row does not name one.</summary>
    private const int DefaultAuctionMoneyId = 92;

    private const int DefaultBiddingCooldownSeconds = 10;

    public CsvRow? Siege(int siegeTid) => guilds.Data.Table("GUILD_WAR_SIEGE").Find("SiegeId", siegeTid);

    /// <summary>The dominion a siege is fought for.</summary>
    public int DominionOf(int siegeTid) =>
        Siege(siegeTid)?.Int("Reward_DominionId") is > 0 and var dominionId ? dominionId : siegeTid;

    /// <summary>The guild holding the siege's dominion (0 = none).</summary>
    public async Task<long> DefenderAsync(int siegeTid)
    {
        var dominion = await dominions.FindAsync(DominionOf(siegeTid));

        return dominion?.OwnerGuildId ?? 0;
    }

    public async Task<_siege_info> SiegeInfoAsync(int siegeTid)
    {
        var segment = registry.Current(GuildWarKind.Siege, siegeTid);
        var auctionStart = segment.Phase switch
        {
            GuildWarPhase.Idle => 0,
            GuildWarPhase.Application => segment.Start,
            _ => segment.Cycle,
        };

        return new _siege_info
        {
            SiegeTid = siegeTid,
            SiegeStatus = StatusOf(segment),
            OccupationGuildInfo = await dominions.OwnerSimpleAsync(DominionOf(siegeTid)),
            ThisSiegeAuctionStartTime = (ulong)auctionStart,
            ThisSiegeBattleStartTime = (ulong)registry.BattleStartOf(GuildWarKind.Siege, siegeTid),
        };
    }

    /// <summary>
    /// The siege's wire status: <see cref="GuildWarStatus"/>, except that a battle already decided (the castle fell before
    /// the time ran out) shows as ended, as the client does when it hears the result.
    /// </summary>
    public int StatusOf(GuildWarSegment segment)
    {
        var status = GuildWarStatus.Of(segment);
        if (status != GuildWarStatus.SiegeBattle)
        {
            return status;
        }

        var battles = registry.BattlesOf(GuildWarKind.Siege, segment.SiteId).ToList();
        if (registry.LastOf(GuildWarKind.Siege, segment.SiteId) is { } last)
        {
            battles.Add(last);
        }

        var decided = battles.Any(battle =>
            battle.Settled && battle.Cycle == segment.Cycle && battle.Forced == segment.Forced);

        return decided ? GuildWarStatus.SiegeEnded : status;
    }

    public Task<List<SiegeBid>> BidsAsync(int siegeTid) =>
        guilds.Db.Set<SiegeBid>()
            .Where(bid => bid.SiegeTid == siegeTid)
            .OrderByDescending(bid => bid.Value)
            .ThenBy(bid => bid.BidAt)
            .ToListAsync();

    public bool AuctionOpen(int siegeTid) =>
        GuildWarStatus.IsBidding(registry.Current(GuildWarKind.Siege, siegeTid).Phase);

    /// <summary>The guild that won the auction (top bid), 0 = none.</summary>
    public async Task<long> AttackerAsync(int siegeTid)
    {
        var bids = await BidsAsync(siegeTid);

        return bids.FirstOrDefault()?.GuildId ?? 0;
    }

    /// <summary>The top bid of the siege's auction (the attacker's stake once the auction closed), 0 = none.</summary>
    public async Task<long> TopBidAsync(int siegeTid)
    {
        var bids = await BidsAsync(siegeTid);

        return bids.FirstOrDefault()?.Value ?? 0;
    }

    /// <summary>
    /// Stakes outside the auction: the attacker's winning bid once the auction closed, and the bid the defender paid when it
    /// took the castle as attacker (0 when it holds the castle otherwise).
    /// </summary>
    public async Task<_siege_info_in_normal> NormalInfoAsync(int siegeTid)
    {
        var bidding = AuctionOpen(siegeTid);
        var defender = await DefenderAsync(siegeTid);

        var defenderStake = defender == 0
            ? 0
            : await guilds.Db.Set<GuildWarResult>()
                .Where(result => result.Kind == (int)GuildWarKind.Siege && result.SiteId == siegeTid)
                .Where(result => result.WinnerGuildId == defender && result.WinnerCamp == GuildWarRules.CampOffense)
                .OrderByDescending(result => result.EndedAt)
                .Select(result => result.OffenseBid)
                .FirstOrDefaultAsync();

        return new _siege_info_in_normal
        {
            DefensePastBiddingValue = defenderStake,
            OffensePastBiddingValue = bidding ? 0 : await TopBidAsync(siegeTid),
        };
    }

    public async Task<_siege_info_in_auction> AuctionInfoAsync(int siegeTid, long? myGuildId)
    {
        var bids = await BidsAsync(siegeTid);
        var info = new _siege_info_in_auction();

        if (bids.Count > 0 && await guilds.FindAsync(bids[0].GuildId) is { } first)
        {
            info.FirstCandidateGuildSimpleInfo = GuildService.Simple(first);
            info.FirstCandidateGuildTotalCombatPoint = await guilds.TotalCombatPointAsync(first.Id);
            info.FirstCandidateBiddingValue = bids[0].Value;
        }

        if (bids.Count > 1 && await guilds.FindAsync(bids[1].GuildId) is { } second)
        {
            info.SecondCandidateGuildSimpleInfo = GuildService.Simple(second);
            info.SecondCandidateGuildTotalCombatPoint = await guilds.TotalCombatPointAsync(second.Id);
            info.SecondCandidateBiddingValue = bids[1].Value;
        }

        if (myGuildId is not { } guildId)
        {
            return info;
        }

        var myIndex = bids.FindIndex(bid => bid.GuildId == guildId);
        info.MyGuildCandidateRank = myIndex < 0 ? 0 : myIndex + 1;
        info.MyGuildCoin = (await guilds.CurrencyAsync(guildId, AuctionMoneyId(siegeTid))).Amount;

        var cooldown = guilds.Info("SIEGE_Auction_BiddingCooltime_Sec", DefaultBiddingCooldownSeconds);
        if (myIndex >= 0)
        {
            var sinceBid = (DateTime.UtcNow - bids[myIndex].BidAt).TotalSeconds;
            info.BiddingCooltimeRemainSecond = (int)Math.Max(0, cooldown - sinceBid);
        }

        return info;
    }

    /// <summary>Give bids back (all, or all but the top one: the attacker's stake, spent on the siege).</summary>
    public async Task RefundAsync(int siegeTid, bool keepTop)
    {
        var bids = await BidsAsync(siegeTid);
        var money = AuctionMoneyId(siegeTid);
        var kept = keepTop ? 1 : 0;

        foreach (var bid in bids.Skip(kept))
        {
            await guilds.AddCurrencyAsync(bid.GuildId, money, bid.Value);
            guilds.Db.Set<SiegeBid>().Remove(bid);
        }

        await guilds.SaveAsync();

        var attacker = keepTop ? bids.FirstOrDefault()?.GuildId ?? 0 : 0;
        log.LogInformation(
            "siege {Siege}: {Count} bids refunded (attacker {Guild})",
            siegeTid,
            Math.Max(0, bids.Count - kept),
            attacker);
    }

    /// <summary>The siege was fought: the attacker's stake is used up.</summary>
    public async Task ClearBidsAsync(int siegeTid)
    {
        var bids = guilds.Db.Set<SiegeBid>();

        bids.RemoveRange(bids.Where(bid => bid.SiegeTid == siegeTid));
        await guilds.SaveAsync();
    }

    private int AuctionMoneyId(int siegeTid) => Siege(siegeTid)?.Int("AuctionMoneyId") ?? DefaultAuctionMoneyId;
}
