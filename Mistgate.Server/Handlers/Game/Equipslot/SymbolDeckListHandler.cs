using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_SYMBOL_DECK_LIST -> GAME_CLIENT_SYMBOL_DECK_LIST {deck index -> DECK_SYMBOL_LIST symbol id}.
/// </summary>
[Packet(PacketType.ClientGameSymbolDeckList)]
public sealed class SymbolDeckListHandler(GrowthService growth) : PacketHandler<CLIENT_GAME_SYMBOL_DECK_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SYMBOL_DECK_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var reply = new GAME_CLIENT_SYMBOL_DECK_LIST();
        var bindings = await growth.BindingsAsync(characterId, BindingKind.SymbolDeck);
        reply.DeckInfos.AddRange(bindings
            .OrderBy(binding => binding.Owner)
            .Select(binding => new _symbol_deck_info
            {
                DeckIndex = (int)binding.Owner,
                SymbolId = (int)binding.Value,
            }));

        await ctx.SendAsync(PacketType.GameClientSymbolDeckList, reply);
    }
}
