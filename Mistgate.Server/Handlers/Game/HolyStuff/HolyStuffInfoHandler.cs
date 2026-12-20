using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HolyStuff;

/// <summary>CLIENT_GAME_HOLY_STUFF_INFO -> GAME_CLIENT_HOLY_STUFF_INFO {opened holy stuff, grade, slot levels}.</summary>
[Packet(PacketType.ClientGameHolyStuffInfo)]
public sealed class HolyStuffInfoHandler(GrowthService growth) : PacketHandler<CLIENT_GAME_HOLY_STUFF_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HOLY_STUFF_INFO req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var holyStuffs = await growth.ListAsync(characterId, GrowthKind.HolyStuff);
        var opened = holyStuffs
            .Where(holyStuff => holyStuff.Grade > 0)
            .OrderBy(holyStuff => holyStuff.Key)
            .Select(HolyStuffService.View);

        var reply = new GAME_CLIENT_HOLY_STUFF_INFO();
        reply.HolyStuffInfos.AddRange(opened);
        await ctx.SendAsync(PacketType.GameClientHolyStuffInfo, reply);
    }
}
