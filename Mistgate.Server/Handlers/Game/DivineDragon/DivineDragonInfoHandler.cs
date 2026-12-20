using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DivineDragon;

/// <summary>
/// CLIENT_GAME_DIVINE_DRAGON_INFO -> GAME_CLIENT_DIVINE_DRAGON_INFO: opened holes, pending (undecided) result.
/// </summary>
[Packet(PacketType.ClientGameDivineDragonInfo)]
public sealed class DivineDragonInfoHandler(DivineDragonService dragon) : PacketHandler<CLIENT_GAME_DIVINE_DRAGON_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DIVINE_DRAGON_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var undecided = await dragon.UndecidedAsync(characterId);

        var reply = new GAME_CLIENT_DIVINE_DRAGON_INFO
        {
            IsOptionChange = undecided is not null,
            UndecidedInfo = undecided is null ? null : DivineDragonService.View(undecided),
        };
        reply.InfoList.AddRange(await dragon.HolesAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientDivineDragonInfo, reply);
    }
}
