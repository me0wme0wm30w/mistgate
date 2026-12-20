using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DivineDragon;

/// <summary>
/// CLIENT_GAME_DIVINE_DRAGON_OPTION_ACCEPT {Accept} -> applies or discards the undecided result ->
/// GAME_CLIENT_DIVINE_DRAGON_OPTION_ACCEPT.
/// </summary>
[Packet(PacketType.ClientGameDivineDragonOptionAccept)]
public sealed class DivineDragonOptionAcceptHandler(DivineDragonService dragon, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DIVINE_DRAGON_OPTION_ACCEPT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DIVINE_DRAGON_OPTION_ACCEPT req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, info) = await dragon.AcceptAsync(characterId, req.Accept);

        await ctx.SendAsync(PacketType.GameClientDivineDragonOptionAccept, new GAME_CLIENT_DIVINE_DRAGON_OPTION_ACCEPT
        {
            Result = result,
            Accept = req.Accept,
            DivineDragonInfo = info,
        });

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
