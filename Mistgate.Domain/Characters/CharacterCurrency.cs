namespace Mistgate.Domain.Characters;

/// <summary>Currency / cost balance (_cost_info {CostSubType, CurrentValue}).</summary>
public sealed class CharacterCurrency
{
    public long CharacterId { get; set; }
    public int CostSubType { get; set; }
    public long Amount { get; set; }
}
