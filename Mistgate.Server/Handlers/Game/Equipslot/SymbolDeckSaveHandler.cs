using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_SYMBOL_DECK_SAVE {deck_infos}: store the symbol of each deck (must exist in DECK_SYMBOL_LIST)
/// -> GAME_CLIENT_SYMBOL_DECK_SAVE.
/// </summary>
[Packet(PacketType.ClientGameSymbolDeckSave)]
public sealed class SymbolDeckSaveHandler(GrowthService growth, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_SYMBOL_DECK_SAVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SYMBOL_DECK_SAVE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var symbols = itemOps.Table("DECK_SYMBOL_LIST");

        var allSymbolsKnown = req.DeckInfos.All(deck =>
            deck.SymbolId == 0 || symbols.Find("SymbolId", deck.SymbolId) is not null);
        int result = allSymbolsKnown ? ItemOpsService.Ok : ItemOpsService.ErrNotFound;

        if (result == ItemOpsService.Ok)
        {
            foreach (var deck in req.DeckInfos)
            {
                await growth.BindAsync(characterId, BindingKind.SymbolDeck, deck.DeckIndex, 0, deck.SymbolId);
            }

            await growth.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientSymbolDeckSave, new GAME_CLIENT_SYMBOL_DECK_SAVE { Result = result });
    }
}
