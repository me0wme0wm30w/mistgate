namespace Mistgate.Admin.WorldEvents;

/// <summary>
/// Open a guild war site now. <see cref="Application"/> = open registration / bidding for
/// <see cref="ApplicationMinutes"/>; otherwise open round <see cref="Round"/>: <see cref="ReadyMinutes"/> to enter,
/// then <see cref="BattleMinutes"/> of fighting. Afterwards the site returns to its table schedule.
/// </summary>
public sealed record AdminWarForceRequest(
    bool Application = false,
    int Round = 1,
    int ReadyMinutes = 1,
    int BattleMinutes = 30,
    int ApplicationMinutes = 10);
