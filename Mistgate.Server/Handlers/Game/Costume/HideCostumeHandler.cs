using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>CLIENT_GAME_HIDE_COSTUME {parts, is_hide} -> GAME_CLIENT_HIDE_COSTUME.</summary>
[Packet(PacketType.ClientGameHideCostume)]
public sealed class HideCostumeHandler(GrowthService growth) : PacketHandler<CLIENT_GAME_HIDE_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HIDE_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        await growth.BindAsync(characterId, BindingKind.CostumeHide, 0, (int)req.Parts, req.IsHide ? 1 : 0);
        await growth.SaveAsync();

        await ctx.SendAsync(PacketType.GameClientHideCostume, new GAME_CLIENT_HIDE_COSTUME
        {
            Result = 0,
            Parts = req.Parts,
            IsHide = req.IsHide,
        });
    }
}
