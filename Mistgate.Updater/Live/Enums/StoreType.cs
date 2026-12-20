namespace Mistgate.Updater.Live.Enums;

/// <summary>Store numbers the version check expects in "StoreType" (sent as a decimal string).</summary>
public enum StoreType
{
    None = 0,
    GooglePlay = 1,
    AppleStore = 2,
    OneStore = 3,
    GalaxyStore = 4,
    OneStorePc = 5,
    Steam = 6,
    Xsolla = 7,
    MyCard = 8,
    Hydra = 9,
    Huawei = 10,
    WemixDollar = 11,
    PlayToken = 12,
    WemixPay = 13,
}
