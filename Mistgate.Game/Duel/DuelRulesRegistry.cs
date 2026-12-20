using Mistgate.GameData;

namespace Mistgate.Game.Duel;

/// <summary>
/// Duel rules of SYSTEM_DATA row 1: the flag object (DuelFlagId) planted between the duelists, the ring around it
/// (DuelRingSize, cm), how long a duelist may stay out of the ring (DuelRingOutTimeSec), the countdown before blows count
/// (DuelStartTimeSec), the request range (ShowdownRequstDistance, m) and the cooldown buff after a duel
/// (DuelCoolTimeBuff).
/// </summary>
public sealed class DuelRulesRegistry(GameTables data)
{
    private const float CentimetersPerMeter = 100f;

    private CsvRow? Row => data.Table("SYSTEM_DATA").Rows.FirstOrDefault();

    public int FlagObjectId => Row?.Int("DuelFlagId") ?? 0;

    /// <summary>Radius of the ring around the flag (cm); 0 = no ring.</summary>
    public float RingRadius => Math.Max(0, Row?.Int("DuelRingSize") ?? 0);

    public TimeSpan RingOutTime => TimeSpan.FromSeconds(Math.Max(0, Row?.Int("DuelRingOutTimeSec") ?? 0));

    public TimeSpan StartDelay => TimeSpan.FromSeconds(Math.Max(0, Row?.Int("DuelStartTimeSec") ?? 0));

    /// <summary>Farthest a duel can be requested from (cm); 0 = anywhere in the zone.</summary>
    public float RequestDistance => Math.Max(0, Row?.Int("ShowdownRequstDistance") ?? 0) * CentimetersPerMeter;

    public int CooldownBuffId => Row?.Int("DuelCoolTimeBuff") ?? 0;
}
