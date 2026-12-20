using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Trade;

/// <summary>
/// CLIENT_GAME_REGISTER_TRADE_ITEM -> lists (part of) a stack on the exchange; GAME_CLIENT_REGISTER_TRADE_ITEM
/// {remaining stack}.
/// </summary>
[Packet(PacketType.ClientGameRegisterTradeItem)]
public sealed class RegisterTradeItemHandler(TradeService trade) : PacketHandler<CLIENT_GAME_REGISTER_TRADE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REGISTER_TRADE_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var (result, stack, _) = await trade.RegisterAsync(me, (long)req.ItemUid, req.StackCount, req.CostInfo);

        var reply = new GAME_CLIENT_REGISTER_TRADE_ITEM { Result = result };
        if (stack is not null)
        {
            reply.DelItemInfo = stack;
        }

        await ctx.SendAsync(PacketType.GameClientRegisterTradeItem, reply);
    }
}
