using Mistgate.GameData;

namespace Mistgate.Game.Combat.Totems;

/// <summary>One SKILL_ATTACK row of a totem's attack chain and when it strikes, in seconds after the chain starts (ImpactTime).</summary>
public sealed record TotemStep(CsvRow Attack, float Offset)
{
    public int AttackId => Attack.Int("AttackId");
}
