using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>CLIENT_GAME_HIDE_LUXURY_COSTUME {hide_info[parts, is_hide]} -> GAME_CLIENT_HIDE_LUXURY_COSTUME.</summary>
[Packet(PacketType.ClientGameHideLuxuryCostume)]
public sealed class HideLuxuryCostumeHandler(GrowthService growth) : PacketHandler<CLIENT_GAME_HIDE_LUXURY_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HIDE_LUXURY_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var info = req.HideInfo ?? new _luxury_costume_hide_info();
        await growth.BindAsync(characterId, BindingKind.LuxuryHide, 0, (int)info.Parts, info.IsHide ? 1 : 0);
        await growth.SaveAsync();

        await ctx.SendAsync(PacketType.GameClientHideLuxuryCostume, new GAME_CLIENT_HIDE_LUXURY_COSTUME
        {
            Result = 0,
            HideInfo = info,
        });
    }
}
