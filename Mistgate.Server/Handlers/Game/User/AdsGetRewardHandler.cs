using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_ADS_GET_REWARD -> GAME_CLIENT_ADS_GET_REWARD: spend RewardPoint view points for the ad reward item
/// (ADS_INFO).
/// </summary>
[Packet(PacketType.ClientGameAdsGetReward)]
public sealed class AdsGetRewardHandler(ProfileService profiles, InventoryService inventory, GameTables data)
    : PacketHandler<CLIENT_GAME_ADS_GET_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ADS_GET_REWARD req)
    {
        var reply = new GAME_CLIENT_ADS_GET_REWARD();
        var adsInfo = data.Table("ADS_INFO").Rows.FirstOrDefault();

        if (ctx.Session.CharacterId is not { } characterId || adsInfo is null)
        {
            reply.Result = (int)PacketError.AdsWebErrorNotExistData;
            await ctx.SendAsync(PacketType.GameClientAdsGetReward, reply);
            return;
        }

        var profile = await profiles.GetAsync(characterId);
        var neededPoints = Math.Max(1, adsInfo.Int("RewardPoint"));

        if (profile.AdsViewPoint < neededPoints)
        {
            reply.Result = (int)PacketError.AdsErrorNotEnoughViewPoint;
        }
        else
        {
            profile.AdsViewPoint -= neededPoints;
            var rewardItem = await inventory.AddItemAsync(characterId, adsInfo.Int("adsRewardItemId"), 1);
            await profiles.SaveAsync();

            reply.RewardItemList.Add(InventoryService.View(rewardItem));
        }

        reply.ViewPoint = profile.AdsViewPoint;
        await ctx.SendAsync(PacketType.GameClientAdsGetReward, reply);
    }
}
