
namespace Mistgate.Game.Buffs;

/// <summary>BUFF.BuffType: how the BuffIndexType 2 effects of a buff are applied.</summary>
public enum BuffKind
{
    /// <summary>Applied once when the buff attaches (potions, instant heals).</summary>
    Instant = 0,

    /// <summary>Lasts BuffTime seconds; its stat / state effects hold while it is active.</summary>
    Duration = 1,

    /// <summary>Applied every second while active (DoT / HoT: bleed, burn, "per sec" heals, HP-over-time potions).</summary>
    Periodic = 2,
}
