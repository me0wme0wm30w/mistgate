namespace Mistgate.Game.Stats;

/// <summary>The LEVEL and CLASS columns that hold base stats, with the STATUS id each one feeds.</summary>
internal static class StatTableColumns
{
    /// <summary>LEVEL column -> STATUS id it contributes to.</summary>
    public static readonly IReadOnlyList<(string Column, int StatusId)> Level =
    [
        ("MaxHP", StatusId.MaxHp),
        ("MaxMana", StatusId.MaxMana),
        ("PhysicalAttack", StatusId.PhysicalAttack),
        ("MagicAttack", StatusId.MagicAttack),
        ("Physicaldefense", StatusId.PhysicalDefense),
        ("Magicdefense", StatusId.MagicDefense),
        ("Accuracy", StatusId.Accuracy),
        ("Dodge", StatusId.Dodge),
        ("Critical", StatusId.Critical),
        ("AvoidCritical", StatusId.AvoidCritical),
        ("CriticalOutcome", StatusId.CriticalOutcome),
        ("AtkBossDamage", StatusId.AtkBossDamage),
        ("DefBossDamage", StatusId.DefBossDamage),
        ("AtkPVPDamage", StatusId.AtkPvpDamage),
    ];

    /// <summary>CLASS column -> STATUS id (class-wide constants on top of LEVEL).</summary>
    public static readonly IReadOnlyList<(string Column, int StatusId)> Class =
    [
        ("MaxHP", StatusId.MaxHp),
        ("HPRecovery", StatusId.HpRecovery),
        ("MaxHPPerRecovery", StatusId.RatioMaxHpPerRecovery),
        ("MaxMana", StatusId.MaxMana),
        ("RegenerationMana", StatusId.ManaRecovery),
        ("MaxMPPerRecovery", StatusId.RatioMaxMpPerRecovery),
        ("MaxVigor", StatusId.MaxVigor),
        ("RegenerationVigor", StatusId.VigorRecovery),
        ("PhysicalAttack", StatusId.PhysicalAttack),
        ("MagicAttack", StatusId.MagicAttack),
        ("Physicaldefense", StatusId.PhysicalDefense),
        ("Magicdefense", StatusId.MagicDefense),
        ("Accuracy", StatusId.Accuracy),
        ("Dodge", StatusId.Dodge),
        ("Critical", StatusId.Critical),
        ("AvoidCritical", StatusId.AvoidCritical),
        ("CriticalOutcome", StatusId.CriticalOutcome),
        ("DefCriticalOutcome", StatusId.DefCriticalOutcome),
    ];
}
