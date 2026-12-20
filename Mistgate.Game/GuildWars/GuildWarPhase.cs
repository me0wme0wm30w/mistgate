namespace Mistgate.Game.GuildWars;

/// <summary>Where a guild war site is in its cycle (mapped to each war's wire status by <see cref="GuildWarStatus"/>).</summary>
public enum GuildWarPhase
{
    /// <summary>Nothing scheduled right now (between cycles / protection).</summary>
    Idle = 0,

    /// <summary>Registration (tournament application) or bidding (siege auction) is open.</summary>
    Application = 1,

    /// <summary>Registration / bidding over, waiting for the bracket (tournament MatchOpenTime) or for the battle.</summary>
    Closed = 2,

    /// <summary>Bracket / attacker fixed, waiting for the first round.</summary>
    Matched = 3,

    /// <summary>Battlefield open for entering, fighting not started (ReadyTimeMinute).</summary>
    Ready = 4,

    /// <summary>Fighting.</summary>
    Battle = 5,

    /// <summary>Round / war over: results stand until the next round or cycle.</summary>
    Ended = 6,

    /// <summary>Siege auction extension (GUILD_WAR_SIEGE.AuctionExtensionTimeMinute): bids still accepted (siege status 2).</summary>
    AuctionExtension = 7,
}
