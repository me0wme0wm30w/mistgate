using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_DARKSTEEL_MINIMUMRESERVE -> GAME_CLIENT_DARKSTEEL_MINIMUMRESERVE: the darksteel a character must keep
/// before it may smelt DRACO (SYSTEM_DATA.DarkSteel_MinimumReserve, 500000).
/// </summary>
[Packet(PacketType.ClientGameDarksteelMinimumreserve)]
public sealed class DarksteelMinimumreserveHandler(GameTables data)
    : PacketHandler<CLIENT_GAME_DARKSTEEL_MINIMUMRESERVE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_DARKSTEEL_MINIMUMRESERVE req) =>
        ctx.SendAsync(PacketType.GameClientDarksteelMinimumreserve, new GAME_CLIENT_DARKSTEEL_MINIMUMRESERVE
        {
            MinimumReserve = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int("DarkSteel_MinimumReserve") ?? 0,
        });
}
