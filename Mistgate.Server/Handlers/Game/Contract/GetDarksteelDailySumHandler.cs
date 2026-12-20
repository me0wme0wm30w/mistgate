using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_GET_DARKSTEEL_DAILY_SUM -> GAME_CLIENT_GET_DARKSTEEL_DAILY_SUM: darksteel smelted into DRACO today
/// (server-wide sum of the DRACO derby) and the darksteel cost of one smelt (SYSTEM_DATA.FT_BlackIron_to_Coin_Cost).
/// DRACO smelting is a chain operation this server refuses (DRACO_EXCHANGE -> COMMON_CAN_NOT_USE_CONTENTS), so nothing
/// is ever smelted: sum 0.
/// </summary>
[Packet(PacketType.ClientGameGetDarksteelDailySum)]
public sealed class GetDarksteelDailySumHandler(GameTables data)
    : PacketHandler<CLIENT_GAME_GET_DARKSTEEL_DAILY_SUM>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_DARKSTEEL_DAILY_SUM req)
    {
        var smeltingCost = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Long("FT_BlackIron_to_Coin_Cost") ?? 0;

        return ctx.SendAsync(PacketType.GameClientGetDarksteelDailySum, new GAME_CLIENT_GET_DARKSTEEL_DAILY_SUM
        {
            AccumDarksteel = 0,
            SmeltingCost = (ulong)Math.Max(0, smeltingCost),
        });
    }
}
