using Mistgate.Game.Costs;
using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Bounty (wanted list) rules of PK_SYSTEM row 1:
/// <list type="bullet">
/// <item>registering costs WantedRegistCostValue of WantedRegistCostId on top of the prize;</item>
/// <item>the prize is paid in WantedRewardCostId, between WantedRewardCostValueMin and WantedRewardCostValueMax;</item>
/// <item>a bounty stays on the list WantedAdTime minutes;</item>
/// <item>the hunter who kills the target receives the prizes less RewardCommission (per 10000) by the WantedMailId mail;
/// an expired bounty's prize goes back to its registrant by the bounty-expired mail;</item>
/// <item>a PK history event can be acted on (a bounty offered on the opponent, the opponent tracked) for
/// AdditionActionAbleTime seconds after it happened;</item>
/// <item>defeating a bounty target also earns the hunter the PK_GRADE.WantedFamePoint of the target's grade in
/// reputation, credited to the fame quest FameQuestId; the wanted list shows those points on each poster.</item>
/// </list>
/// Inferred: no table states what WantedFamePoint pays or when. The reading rests on the game message "You defeated the
/// Bounty Target and earned reputation points." (bounty hunt message group), the FAME_QUEST "Punish a Bounty Target",
/// the reputation-point field of every wanted-list entry, and PK_SYSTEM (the bounty table) naming the fame quest next to
/// the bounty columns. See docs/inferred-rules.md.
/// </summary>
public sealed class WantedRulesRegistry(GameTables data, PvpRulesRegistry grades)
{
    /// <summary>STRING_MESSAGE "You defeated the Bounty Target and earned reputation points."</summary>
    public const int FameEarnedMessage = 1075108;

    /// <summary>MAIL_PRESET "Bounty Hunt Expired": the registrant gets its prize back.</summary>
    public const int ExpiredMailId = 17002;

    /// <summary>MAIL_PRESET "Registered as Bounty Hunt Target": the target is told it is wanted.</summary>
    public const int TargetMailId = 17003;

    private const int RatioScale = 10000;
    private const int DefaultRewardMailId = 17001;
    private const int DefaultMinutes = 720;

    private CsvRow? Row => data.Table("PK_SYSTEM").Rows.FirstOrDefault();

    public int RegistrationCostType => Row?.Int("WantedRegistCostId") ?? MoneyId.Copper;

    public long RegistrationCost => Math.Max(0, Row?.Long("WantedRegistCostValue") ?? 0);

    public int PrizeType => Row?.Int("WantedRewardCostId") ?? MoneyId.Gold;

    public long MinPrize => Math.Max(1, Row?.Long("WantedRewardCostValueMin") ?? 1);

    public long MaxPrize => Positive(Row?.Long("WantedRewardCostValueMax")) ?? long.MaxValue;

    /// <summary>Share of the prizes kept back from the hunter, per 10000.</summary>
    public int CommissionRate => Math.Clamp(Row?.Int("RewardCommission") ?? 0, 0, RatioScale);

    public TimeSpan Duration => TimeSpan.FromMinutes(Positive(Row?.Int("WantedAdTime")) ?? DefaultMinutes);

    public int RewardMailId => (int)(Positive(Row?.Int("WantedMailId")) ?? DefaultRewardMailId);

    /// <summary>How long after a PK history event a bounty can be offered on the opponent or the opponent tracked.</summary>
    public TimeSpan ActionWindow => TimeSpan.FromSeconds(Math.Max(0, Row?.Int("AdditionActionAbleTime") ?? 0));

    /// <summary>A PK history event of <paramref name="eventAt"/> can still be acted on at <paramref name="now"/>.</summary>
    public bool ActionOpen(DateTime eventAt, DateTime now) => ActionWindow <= TimeSpan.Zero || now - eventAt <= ActionWindow;

    /// <summary>The fame quest a defeated bounty target's reputation points are credited to (0 = none).</summary>
    public int FameQuestId => Math.Max(0, Row?.Int("FameQuestId") ?? 0);

    /// <summary>Reputation points for defeating a bounty target of <paramref name="grade"/>.</summary>
    public long FamePoints(int grade) => Math.Max(0, grades.Grade(grade)?.WantedFamePoints ?? 0);

    /// <summary>Reputation points for defeating a bounty target holding <paramref name="alignmentPoints"/>.</summary>
    public long FamePointsAt(int alignmentPoints) => FamePoints(grades.GradeOf(alignmentPoints));

    /// <summary>What the hunter receives of <paramref name="prize"/>.</summary>
    public long AfterCommission(long prize) => prize * (RatioScale - CommissionRate) / RatioScale;

    private static long? Positive(long? value) => value > 0 ? value : null;
}
