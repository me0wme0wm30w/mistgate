
namespace Mistgate.Game.Buffs;

/// <summary>
/// Who attaches a buff: entity type / uid (0 = system or item), its attack at that moment and the SKILL_ATTACK id.
/// </summary>
public sealed record BuffCaster(int Type, ulong Uid, long Attack = 0, uint AttackId = 0)
{
    public static BuffCaster System { get; } = new(0, 0);
}
