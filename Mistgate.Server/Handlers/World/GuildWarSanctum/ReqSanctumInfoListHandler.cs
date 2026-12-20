using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSanctum;

/// <summary>
/// CLIENT_WORLD_REQ_SANCTUM_INFO_LIST (60662) -> WORLD_CLIENT_ACK_SANCTUM_INFO_LIST. Sanctums (GUILD_WAR_SANCTUM):
/// occupant (killer guild of Sanctum_Monsterid) until SanctumLifeTime runs out; status 1 = occupied.
/// </summary>
[Packet(PacketType.ClientWorldReqSanctumInfoList)]
public sealed class ReqSanctumInfoListHandler(GameTables data, DominionService dominions)
    : PacketHandler<CLIENT_WORLD_REQ_SANCTUM_INFO_LIST>
{
    private const uint StatusFree = 0;
    private const uint StatusOccupied = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SANCTUM_INFO_LIST req)
    {
        var reply = new WORLD_CLIENT_ACK_SANCTUM_INFO_LIST();

        foreach (var row in data.Table("GUILD_WAR_SANCTUM").Rows)
        {
            reply.SanctumInfoList.Add(await ToSanctumInfoAsync(row));
        }

        await ctx.SendAsync(PacketType.WorldClientAckSanctumInfoList, reply);
    }

    private async Task<_sanctum_info> ToSanctumInfoAsync(CsvRow row)
    {
        var sanctumId = row.Int("GuildSanctumId");
        var occupiedAt = await dominions.OccupyTimeAsync(sanctumId);
        var endsAt = occupiedAt == 0 ? 0 : occupiedAt + (ulong)row.Long("SanctumLifeTime");
        var occupied = endsAt > (ulong)UnixTime.Now;

        return new _sanctum_info
        {
            SanctumStageTid = sanctumId,
            SanctumStatus = occupied ? StatusOccupied : StatusFree,
            OccupationGuildInfo = occupied ? await dominions.OwnerSimpleAsync(sanctumId) : new _guild_simple_info(),
            OccupyTime = occupied ? occupiedAt : 0,
            SanctumLifeEndTime = occupied ? endsAt : 0,
        };
    }
}
