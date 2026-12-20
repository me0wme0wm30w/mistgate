using Mistgate.Game;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_POPUP_STORE_DATA -> popup stores currently open for the character. Popup stores are triggered
/// offers; this server opens none, so the list holds only stores recorded as ContentProgress "popup" rows still open.
/// </summary>
[Packet(PacketType.ClientGameCharacterPopupStoreData)]
public sealed class CharacterPopupStoreDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_POPUP_STORE_DATA>
{
    private const string PopupKind = "popup";

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_POPUP_STORE_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_POPUP_STORE_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var now = UnixTime.Now;
            var stores = await content.ListAsync(characterId, PopupKind);

            reply.PopupStoreList.AddRange(stores
                .Where(store => store.Time > now)
                .Select(store => new _character_popup_store_data_info
                {
                    PopupStoreId = (int)store.Key,
                    PopupStoreType = (int)store.Value,
                    OpenTime = store.Value2,
                    CloseTime = store.Time,
                }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterPopupStoreData, reply);
    }
}
