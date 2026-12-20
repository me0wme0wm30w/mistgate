using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_ENDLESS_TITLE_DATA -> owned endless titles (ENDLESSTITLE groups granted by claimed achievements via
/// RewardEndlessTitleGroupId) and the selected title/background.
/// </summary>
[Packet(PacketType.ClientGameEndlessTitleData)]
public sealed class EndlessTitleDataHandler(ProfileService profiles, TitleService titles)
    : PacketHandler<CLIENT_GAME_ENDLESS_TITLE_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENDLESS_TITLE_DATA req)
    {
        var info = new _endless_title_data_info();

        if (ctx.Session.CharacterId is { } characterId)
        {
            if (await profiles.FindAsync(characterId) is { } profile)
            {
                info.CurTitleId = profile.EndlessTitleId;
                info.CurTitleBg = profile.EndlessTitleBg;
            }

            info.TitleIdList.AddRange(await titles.OwnedAsync(characterId));
        }

        var reply = new GAME_CLIENT_ENDLESS_TITLE_DATA { EndlessTitleInfo = info };
        await ctx.SendAsync(PacketType.GameClientEndlessTitleData, reply);
    }
}
