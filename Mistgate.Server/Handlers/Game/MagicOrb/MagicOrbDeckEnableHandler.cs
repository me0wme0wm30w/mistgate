using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_MAGIC_ORB_DECK_ENABLE {deck_id}: switch the active magic orb deck -> GAME_CLIENT_MAGIC_ORB_DECK_ENABLE.
/// </summary>
[Packet(PacketType.ClientGameMagicOrbDeckEnable)]
public sealed class MagicOrbDeckEnableHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MAGIC_ORB_DECK_ENABLE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_ORB_DECK_ENABLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int result = await decks.EnableAsync(characterId, BindingKind.MagicOrbDeck, req.DeckId);

        var reply = new GAME_CLIENT_MAGIC_ORB_DECK_ENABLE { Result = result, DeckId = req.DeckId };
        await ctx.SendAsync(PacketType.GameClientMagicOrbDeckEnable, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
