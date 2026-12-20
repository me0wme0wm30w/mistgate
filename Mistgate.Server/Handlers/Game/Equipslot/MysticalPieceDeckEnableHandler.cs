using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>CLIENT_GAME_MYSTICAL_PIECE_DECK_ENABLE {deck_index} -> GAME_CLIENT_MYSTICAL_PIECE_DECK_ENABLE.</summary>
[Packet(PacketType.ClientGameMysticalPieceDeckEnable)]
public sealed class MysticalPieceDeckEnableHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MYSTICAL_PIECE_DECK_ENABLE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MYSTICAL_PIECE_DECK_ENABLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int result = await decks.EnableAsync(characterId, BindingKind.MysticalPieceDeck, req.DeckIndex);

        await ctx.SendAsync(PacketType.GameClientMysticalPieceDeckEnable, new GAME_CLIENT_MYSTICAL_PIECE_DECK_ENABLE
        {
            Result = result,
            DeckIndex = req.DeckIndex,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
