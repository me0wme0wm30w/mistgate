
namespace Mistgate.Game.Buffs;

/// <summary>A buff on an entity. Guarded by the owning <see cref="BuffHolder"/>'s lock.</summary>
public sealed class ActiveBuff
{
    public required BuffDef Def { get; init; }
    public int Id => Def.Id;
    public int Level { get; set; } = 1;
    public int Stacks { get; set; } = 1;

    /// <summary>Wall-clock end; null = infinite.</summary>
    public DateTime? EndsAt { get; set; }

    /// <summary>
    /// Who attached it (entity type / uid) and the owner's attack at that moment (base of %ATK heals and DoTs).
    /// </summary>
    public int OwnerType { get; set; }
    public ulong OwnerUid { get; set; }
    public long OwnerAttack { get; set; }

    /// <summary>SKILL_ATTACK id that attached it (0 = item / system).</summary>
    public uint AttackId { get; set; }
    public DateTime AttachedAt { get; set; } = DateTime.UtcNow;
    public DateTime NextTickAt { get; set; }

    public bool Infinite => EndsAt is null;

    public float LeftSeconds(DateTime now) => EndsAt is { } end ? (float)Math.Max(0, (end - now).TotalSeconds) : 0;

    /// <summary>Value of an effect at this buff's level, times its stacks.</summary>
    public long ValueOf(BuffEffect effect) => effect.At(Level) * Math.Max(1, Stacks);
}
