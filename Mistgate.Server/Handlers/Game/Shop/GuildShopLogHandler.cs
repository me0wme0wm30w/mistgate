using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>CLIENT_GAME_GUILD_SHOP_LOG {LogType} -> GAME_CLIENT_GUILD_SHOP_LOG: own guild shop purchases.</summary>
[Packet(PacketType.ClientGameGuildShopLog)]
public sealed class GuildShopLogHandler(ContentProgressService progress, GameDbContext db)
    : PacketHandler<CLIENT_GAME_GUILD_SHOP_LOG>
{
    private const int MaxLogEntries = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_SHOP_LOG req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var name = db.Characters
            .Where(character => character.Id == characterId)
            .Select(character => character.Name)
            .FirstOrDefault() ?? "";

        var purchases = await progress.ListAsync(characterId, ContentKinds.GuildShopLog);
        var recentPurchases = purchases
            .OrderByDescending(log => log.Time)
            .Take(MaxLogEntries);

        var reply = new GAME_CLIENT_GUILD_SHOP_LOG { IsEnd = true };
        reply.Logs.AddRange(recentPurchases.Select(log => new _guild_shop_log_info
        {
            UserUid = characterId,
            NickName = name,
            LogCreateTime = (int)log.Time,
            GoodsInfo = new _guild_goods_info { GoodsIndex = (int)log.Value, GoodsCount = (int)log.Value2 },
        }));

        await ctx.SendAsync(PacketType.GameClientGuildShopLog, reply);
    }
}
