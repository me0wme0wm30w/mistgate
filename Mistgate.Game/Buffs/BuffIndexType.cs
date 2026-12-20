
namespace Mistgate.Game.Buffs;

/// <summary>BUFF.BuffIndexType_n: what BuffIndex_n names.</summary>
public enum BuffIndexType
{
    None = 0,

    /// <summary>A STATUS id (stat modifier: value added to that stat, scaled by stacks).</summary>
    Status = 1,

    /// <summary>A 20xx effect (heal / damage / mana, see <see cref="BuffEffectId"/>).</summary>
    Effect = 2,

    /// <summary>A 40xx state (invincible, silence, stealth, shield...; see <see cref="BuffEffectId"/>).</summary>
    State = 3,

    /// <summary>A 40xx state of the second family (4061..4069, guild war / event states).</summary>
    StateEx = 4,
}
