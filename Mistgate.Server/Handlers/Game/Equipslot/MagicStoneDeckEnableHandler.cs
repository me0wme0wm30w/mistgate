using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_MAGIC_STONE_DECK_ENABLE {deck_index}: switch the active magic stone deck ->
/// GAME_CLIENT_MAGIC_STONE_DECK_ENABLE.
/// </summary>
[Packet(PacketType.ClientGameMagicStoneDeckEnable)]
public sealed class MagicStoneDeckEnableHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MAGIC_STONE_DECK_ENABLE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_STONE_DECK_ENABLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int result = await decks.EnableAsync(characterId, BindingKind.MagicStoneDeck, req.DeckIndex);

        await ctx.SendAsync(PacketType.GameClientMagicStoneDeckEnable, new GAME_CLIENT_MAGIC_STONE_DECK_ENABLE
        {
            Result = result,
            DeckIndex = req.DeckIndex,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
