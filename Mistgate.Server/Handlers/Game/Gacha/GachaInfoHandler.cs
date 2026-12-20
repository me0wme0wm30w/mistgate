using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Gacha;

/// <summary>
/// CLIENT_GAME_GACHA_INFO -> GAME_CLIENT_GACHA_INFO: one entry per GACHA_INFO gacha type with free/day counters.
/// </summary>
[Packet(PacketType.ClientGameGachaInfo)]
public sealed class GachaInfoHandler(GachaService gacha) : PacketHandler<CLIENT_GAME_GACHA_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GACHA_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_GACHA_INFO();
        reply.GachaInfoList.AddRange(await gacha.AllAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientGachaInfo, reply);
    }
}
