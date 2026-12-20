using System.Globalization;
using Mistgate.Game;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_HYDRA_ORACLE -> GAME_CLIENT_UI_SHOP_HYDRA_ORACLE: the HYDRA price oracle of the cash shop. The
/// fee is the
/// table's SYSTEM_DATA.OracleFee; the oracle rate itself is an on-chain price this server has no source for (cash goods
/// are free
/// here), so it is a fixed 1.
/// </summary>
[Packet(PacketType.ClientGameUiShopHydraOracle)]
public sealed class UiShopHydraOracleHandler(GameTables data) : PacketHandler<CLIENT_GAME_UI_SHOP_HYDRA_ORACLE>
{
    private const uint FixedOracle = 1;

    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_HYDRA_ORACLE req)
    {
        var reply = new GAME_CLIENT_UI_SHOP_HYDRA_ORACLE
        {
            Result = 0,
            LastUpdateTime = UnixTime.Now,
            Oracle = FixedOracle,
            OracleFee = OracleFee(),
        };

        return ctx.SendAsync(PacketType.GameClientUiShopHydraOracle, reply);
    }

    private float OracleFee()
    {
        var configured = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?["OracleFee"];

        return float.TryParse(configured, NumberStyles.Float, CultureInfo.InvariantCulture, out var fee) ? fee : 0f;
    }
}
