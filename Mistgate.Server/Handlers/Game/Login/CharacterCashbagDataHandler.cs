using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_CASHBAG_DATA -> purchased goods waiting in the cash bag (ContentProgress cashbag).
/// </summary>
[Packet(PacketType.ClientGameCharacterCashbagData)]
public sealed class CharacterCashbagDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_CASHBAG_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_CASHBAG_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_CASHBAG_DATA { IsEnd = true };

        if (ctx.Session.CharacterId is { } characterId)
        {
            var cashbag = await content.ListAsync(characterId, ContentKinds.Cashbag);

            reply.CashbagInfo.AddRange(cashbag.Select(goods => new _character_cashbag_info
            {
                GoodsId = (int)goods.Value,
                PayId = goods.Key,
                InsertTime = goods.Time,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, reply);
    }
}
