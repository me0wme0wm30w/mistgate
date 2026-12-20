namespace Mistgate.Game.Costs;

/// <summary>
/// Currency ids (the MONEY table's MoneyId = _cost_info.CostSubType). Names from STRING_TEMPLATE_ENG. There is no id 1.
/// Quest/achievement "RewardGOLD" columns pay <see cref="Copper"/>, the common currency.
/// </summary>
public static class MoneyId
{
    public const int Copper = 2;
    public const int Gold = 4;
    public const int Mileage = 6;
    public const int Energy = 11;
    public const int Darksteel = 12;
}
