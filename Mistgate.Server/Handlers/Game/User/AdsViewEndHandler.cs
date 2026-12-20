using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_ADS_VIEW_END -> GAME_CLIENT_ADS_VIEW_END: an ad was watched — count it (adsViewCountLimit per day), add
/// getPointValue view points and pay adsGetMoneyId x adsGetMoneyValue (ADS_INFO row 1). Each watched ad counts on the
/// ad view play-data counter.
/// </summary>
[Packet(PacketType.ClientGameAdsViewEnd)]
public sealed class AdsViewEndHandler(
    ProfileService profiles,
    InventoryService inventory,
    GameTables data,
    PlayDataService playData)
    : PacketHandler<CLIENT_GAME_ADS_VIEW_END>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ADS_VIEW_END req)
    {
        var reply = new GAME_CLIENT_ADS_VIEW_END();
        var adsInfo = data.Table("ADS_INFO").Rows.FirstOrDefault();

        if (ctx.Session.CharacterId is not { } characterId || adsInfo is null)
        {
            reply.Result = (int)PacketError.AdsWebErrorNotExistData;
            await ctx.SendAsync(PacketType.GameClientAdsViewEnd, reply);
            return;
        }

        var profile = await profiles.GetAsync(characterId);
        AdsInfoHandler.ResetDaily(profile);

        if (profile.AdsViewCount >= adsInfo.Int("adsViewCountLimit"))
        {
            reply.Result = (int)PacketError.AdsErrorViewCountLimit;
        }
        else
        {
            profile.AdsViewCount++;
            profile.AdsViewPoint = Math.Min(MaxViewPoints(adsInfo), profile.AdsViewPoint + adsInfo.Int("getPointValue"));

            reply.CostData = await inventory.AddCurrencyAsync(
                characterId,
                adsInfo.Int("adsGetMoneyId"),
                adsInfo.Long("adsGetMoneyValue"));
            await profiles.SaveAsync();
            await playData.RecordAsync(ctx, characterId, PlayDataEvents.AdWatched());
        }

        reply.ViewCount = profile.AdsViewCount;
        reply.ViewPoint = profile.AdsViewPoint;
        await ctx.SendAsync(PacketType.GameClientAdsViewEnd, reply);
    }

    /// <summary>RewardPointMax caps the view points; zero or less means no cap.</summary>
    private static int MaxViewPoints(CsvRow adsInfo)
    {
        var configuredMax = adsInfo.Int("RewardPointMax");

        return configuredMax > 0 ? configuredMax : int.MaxValue;
    }
}
