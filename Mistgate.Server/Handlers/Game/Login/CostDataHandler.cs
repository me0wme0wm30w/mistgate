using Microsoft.EntityFrameworkCore;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_COST_DATA -> GAME_CLIENT_COST_INFO push with every currency balance of the character.</summary>
[Packet(PacketType.ClientGameCostData)]
public sealed class CostDataHandler(GameDbContext db) : PacketHandler<CLIENT_GAME_COST_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_COST_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var balances = await db.Currencies
            .AsNoTracking()
            .Where(currency => currency.CharacterId == characterId)
            .Select(currency => new _cost_info { CostSubType = currency.CostSubType, CurrentValue = currency.Amount })
            .ToListAsync();

        var reply = new _packet_s_cost_info();
        reply.CostInfo.AddRange(balances);

        await ctx.SendAsync(PacketType.GameClientCostInfo, reply);
    }
}
