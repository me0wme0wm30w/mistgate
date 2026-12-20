using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_SYMBOL_DECK_ENABLE {deck_index}: active symbol deck -> GAME_CLIENT_SYMBOL_DECK_ENABLE.
/// </summary>
[Packet(PacketType.ClientGameSymbolDeckEnable)]
public sealed class SymbolDeckEnableHandler(DeckService decks) : PacketHandler<CLIENT_GAME_SYMBOL_DECK_ENABLE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SYMBOL_DECK_ENABLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int result = await decks.EnableAsync(characterId, BindingKind.SymbolDeck, req.DeckIndex);

        await ctx.SendAsync(PacketType.GameClientSymbolDeckEnable, new GAME_CLIENT_SYMBOL_DECK_ENABLE
        {
            Result = result,
            DeckIndex = req.DeckIndex,
        });
    }
}
