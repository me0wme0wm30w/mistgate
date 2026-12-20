using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_PERIOD_GOODS_DATA -> bought period goods (subscriptions) with their daily-reward state
/// (ContentProgress period).
/// </summary>
[Packet(PacketType.ClientGameCharacterPeriodGoodsData)]
public sealed class CharacterPeriodGoodsDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_PERIOD_GOODS_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_PERIOD_GOODS_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_PERIOD_GOODS_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            foreach (var goods in await content.ListAsync(characterId, ContentKinds.PeriodGoods))
            {
                int.TryParse(goods.Data, out var lastDailyReward);

                reply.PeriodGoodsInfo.Add(new _period_goods_data
                {
                    PeriodId = (int)goods.Key,
                    BuyTime = (int)goods.Time,
                    DailyReceiveCount = (int)goods.Value,
                    LastReceiveDailyRewardTime = lastDailyReward,
                    IsFirstReward = goods.Value > 0,
                });
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterPeriodGoodsData, reply);
    }
}
