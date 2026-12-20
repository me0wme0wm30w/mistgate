namespace Mistgate.Domain.Trade;

/// <summary>_trade_register_data.state.</summary>
public enum TradeListingState
{
    OnSale = 0,
    Sold = 1,
    Expired = 2,

    /// <summary>Seller collected the proceeds.</summary>
    Calculated = 3,

    Cancelled = 4,
}
