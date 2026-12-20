using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DragonGearBless;

/// <summary>
/// CLIENT_GAME_DRAGON_BLESS_INFO -> GAME_CLIENT_DRAGON_BLESS_INFO {every DRAGONGEAR_BLESS_DEFINE slot with level /
/// exp}.
/// </summary>
[Packet(PacketType.ClientGameDragonBlessInfo)]
public sealed class DragonBlessInfoHandler(DragonBlessService bless) : PacketHandler<CLIENT_GAME_DRAGON_BLESS_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRAGON_BLESS_INFO req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var reply = new GAME_CLIENT_DRAGON_BLESS_INFO();
        reply.DragonGearBlessInfoList.AddRange(await bless.ListAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientDragonBlessInfo, reply);
    }
}
