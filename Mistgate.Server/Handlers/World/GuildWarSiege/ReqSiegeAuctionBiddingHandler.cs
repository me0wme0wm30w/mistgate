using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildMemberRecord = Mistgate.Domain.Guilds.GuildMember;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildWarSiege;

/// <summary>
/// CLIENT_WORLD_REQ_SIEGE_AUCTION_BIDDING (60603) -> WORLD_CLIENT_ACK_SIEGE_AUCTION_BIDDING. A guild master bids guild
/// funds (GUILD_WAR_SIEGE.AuctionMoneyId) for the siege while the auction phase runs (not the defender); only the raise
/// over the guild's previous bid is charged.
/// </summary>
[Packet(PacketType.ClientWorldReqSiegeAuctionBidding)]
public sealed class ReqSiegeAuctionBiddingHandler(
    GuildService guilds,
    GuildDevelopService develop,
    SiegeInfoService siege,
    DominionService dominions) : PacketHandler<CLIENT_WORLD_REQ_SIEGE_AUCTION_BIDDING>
{
    private const int DefaultBidCooldownSeconds = 10;
    private const int PercentBase = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SIEGE_AUCTION_BIDDING req)
    {
        var reply = new WORLD_CLIENT_ACK_SIEGE_AUCTION_BIDDING { SiegeTid = req.SiegeTid };
        var mine = await guilds.MineAsync(ctx.Session.CharacterId);

        reply.Result = await Bid(mine, req);
        reply.SiegeInfoInAuction = await siege.AuctionInfoAsync(req.SiegeTid, mine?.Guild.Id);

        await ctx.SendAsync(PacketType.WorldClientAckSiegeAuctionBidding, reply);
    }

    private async Task<uint> Bid(
        (GuildRecord Guild, GuildMemberRecord Member)? mine,
        CLIENT_WORLD_REQ_SIEGE_AUCTION_BIDDING req)
    {
        if (mine is not (var guild, var member))
        {
            return GuildService.ErrorResult(PacketError.SiegeBiddingFailByInvalidGuild);
        }

        if (member.Grade != GuildService.GradeMaster)
        {
            return GuildService.ErrorResult(PacketError.GuildNotMaster);
        }

        if (siege.Siege(req.SiegeTid) is not { } row)
        {
            return GuildService.ErrorResult(PacketError.SiegeDoesNotExistSiegeInfo);
        }

        if (await CheckBidder(guild, row, req.SiegeTid) is { } bidderError)
        {
            return GuildService.ErrorResult(bidderError);
        }

        var bids = await siege.BidsAsync(req.SiegeTid);
        var ownBid = bids.FirstOrDefault(bid => bid.GuildId == guild.Id);

        if (CheckBidValue(guild, row, bids, ownBid, req.BiddingValue) is { } valueError)
        {
            return GuildService.ErrorResult(valueError);
        }

        var charge = req.BiddingValue - (ownBid?.Value ?? 0);
        if (await guilds.AddCurrencyAsync(guild.Id, row.Int("AuctionMoneyId"), -charge) is null)
        {
            return GuildService.ErrorResult(PacketError.SiegeBiddingFailByNotEnoughMoney);
        }

        if (ownBid is null)
        {
            var newBid = new SiegeBid { SiegeTid = req.SiegeTid, GuildId = guild.Id, Value = req.BiddingValue };
            guilds.Db.Set<SiegeBid>().Add(newBid);
        }
        else
        {
            ownBid.Value = req.BiddingValue;
            ownBid.BidAt = DateTime.UtcNow;
        }

        await guilds.SaveAsync();

        return 0;
    }

    private async Task<PacketError?> CheckBidder(GuildRecord guild, CsvRow row, int siegeTid)
    {
        if (!siege.AuctionOpen(siegeTid)) return PacketError.SiegeFailByInvalidReqInStatus;

        var rewardDominion = await dominions.FindAsync(row.Int("Reward_DominionId"));
        if (rewardDominion?.OwnerGuildId == guild.Id) return PacketError.SiegeErrorAlreadyOccupaidGuild;

        var requiredDevId = row.Int("AuctionGuildDevId");
        if (requiredDevId != 0)
        {
            var devLevel = (await develop.FindAsync(guild.Id, requiredDevId))?.Level ?? 0;
            if (devLevel < row.Int("AuctionGuildDevLevel"))
            {
                return PacketError.SiegeBiddingFailByGuildDevLevel;
            }
        }

        return null;
    }

    private PacketError? CheckBidValue(GuildRecord guild, CsvRow row, List<SiegeBid> bids, SiegeBid? ownBid, long value)
    {
        if (ownBid is not null)
        {
            var secondsSinceBid = (DateTime.UtcNow - ownBid.BidAt).TotalSeconds;
            if (secondsSinceBid < guilds.Info("SIEGE_Auction_BiddingCooltime_Sec", DefaultBidCooldownSeconds))
            {
                return PacketError.SiegeBiddingFailByCooltime;
            }
        }

        if (bids.Count == 0)
        {
            var belowMinimum = value < row.Long("AuctionMoneyValueMin");

            return belowMinimum ? PacketError.SiegeBiddingFailByInvalidFirstBiddingMoney : null;
        }

        var topBid = bids[0];
        if (topBid.GuildId == guild.Id) return PacketError.SiegeBiddingFailByAlreadyFirst;

        var minimumRaise = Math.Max(1, topBid.Value * row.Long("AuctionIncreaseRate") / PercentBase);
        if (value < topBid.Value + minimumRaise) return PacketError.SiegeBiddingFailByInvalidBiddingMoney;

        return null;
    }
}
