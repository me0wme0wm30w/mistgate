using Mistgate.GameData;

namespace Mistgate.Game.Trade;

/// <summary>The currencies the exchange prices listings in: MONEY rows with Policy_Trade 2.</summary>
public static class TradeCurrencyPolicy
{
    private const int TradeAllowed = 2;

    public static bool Allows(GameTables data, int costType)
    {
        return costType > 0 && data.Table("MONEY").Find("MoneyId", costType)?.Int("Policy_Trade") == TradeAllowed;
    }
}
