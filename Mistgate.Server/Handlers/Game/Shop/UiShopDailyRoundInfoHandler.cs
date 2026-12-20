using Mistgate.Game.Characters;
using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_DAILY_ROUND_INFO {TabId} -> GAME_CLIENT_UI_SHOP_DAILY_ROUND_INFO (UI_SHOP_DAILY_ROUND; one step
/// unlocks per day).
/// </summary>
[Packet(PacketType.ClientGameUiShopDailyRoundInfo)]
public sealed class UiShopDailyRoundInfoHandler(DailyRoundShopService rounds, ContentProgressService progress)
    : PacketHandler<CLIENT_GAME_UI_SHOP_DAILY_ROUND_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_DAILY_ROUND_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_UI_SHOP_DAILY_ROUND_INFO();

        if (rounds.ActiveRound(req.TabId) is { } round && await rounds.RoundInfoAsync(characterId, round) is { } info)
        {
            reply.RoundInfoList.Add(info);
        }

        await progress.SaveAsync();
        await ctx.SendAsync(PacketType.GameClientUiShopDailyRoundInfo, reply);
    }
}
