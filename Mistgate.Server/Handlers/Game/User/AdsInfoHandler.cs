using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_ADS_INFO -> GAME_CLIENT_ADS_INFO: today's ad views and the accumulated view points (ADS_INFO).
/// </summary>
[Packet(PacketType.ClientGameAdsInfo)]
public sealed class AdsInfoHandler(ProfileService profiles) : PacketHandler<CLIENT_GAME_ADS_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ADS_INFO req)
    {
        var reply = new GAME_CLIENT_ADS_INFO();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var profile = await profiles.GetAsync(characterId);
            ResetDaily(profile);
            await profiles.SaveAsync();

            reply.ViewCount = profile.AdsViewCount;
            reply.ViewPoint = profile.AdsViewPoint;
        }

        await ctx.SendAsync(PacketType.GameClientAdsInfo, reply);
    }

    internal static void ResetDaily(CharacterProfile profile)
    {
        if (profile.AdsDay == ProfileService.Today) return;

        profile.AdsDay = ProfileService.Today;
        profile.AdsViewCount = 0;
    }
}
