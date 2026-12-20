using Mistgate.GameData;

namespace Mistgate.Game.Dominions;

/// <summary>
/// Dominion mail ("Proclamation") rules of SYSTEM_DATA row 1: Mail_Send_Emperor_* for Sabuk Castle (dominion 1001),
/// Mail_Send_King_* for every other dominion (Bicheon Castle 2001). The client reads the same columns: the pre-send
/// balance check (Cost_Type / Cost_Value) and the cool-time popup (Delay + the last dominion mail send time, both
/// seconds). Duration = lifetime of the sent mails, seconds.
/// </summary>
public sealed record DominionMailRule(int DelaySeconds, int CostType, long CostValue, int DurationSeconds)
{
    /// <summary>The dominion that uses the Emperor columns; every other one uses the King columns.</summary>
    public const int EmperorDominionId = 1001;

    public static DominionMailRule For(GameTables data, int dominionId)
    {
        var row = data.Table("SYSTEM_DATA").Rows.FirstOrDefault();
        var prefix = dominionId == EmperorDominionId ? "Mail_Send_Emperor_" : "Mail_Send_King_";

        return new DominionMailRule(
            row?.Int(prefix + "Delay") ?? 0,
            row?.Int(prefix + "Cost_Type") ?? 0,
            row?.Long(prefix + "Cost_Value") ?? 0,
            row?.Int(prefix + "Duration") ?? 0);
    }
}
