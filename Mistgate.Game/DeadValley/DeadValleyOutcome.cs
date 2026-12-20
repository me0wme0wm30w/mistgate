using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>A fighter's end of battle: its score, its team's rank and the whole battle's standings.</summary>
public sealed record DeadValleyOutcome(
    long CharacterId,
    int Score,
    int Kills,
    int Deaths,
    int TeamRank,
    bool IsMvp,
    string MvpName,
    int WinningTeam,
    IReadOnlyList<_deadvalley_team_result> Teams);
