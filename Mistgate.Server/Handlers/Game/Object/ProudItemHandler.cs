using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Object;

/// <summary>
/// CLIENT_GAME_PROUD_ITEM {pos, item_uid} -> GAME_CLIENT_PROUD_ITEM: place an owned item as a showcase object (one per
/// character, 10 min).
/// </summary>
[Packet(PacketType.ClientGameProudItem)]
public sealed class ProudItemHandler(
    ProudItemRegistry showcases,
    InventoryService inventory,
    WorldService world,
    CharacterService characters) : PacketHandler<CLIENT_GAME_PROUD_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PROUD_ITEM req)
    {
        var reply = new GAME_CLIENT_PROUD_ITEM { ItemUid = req.ItemUid };

        var character = ctx.Session.CharacterId is { } characterId ? await characters.FindAsync(characterId) : null;
        var item = character is null ? null : await inventory.FindAsync(character.Id, (long)req.ItemUid);

        if (character is null)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (item is null)
        {
            reply.Result = (uint)PacketError.ProudItemWrongItemUid;
        }
        else
        {
            var location = character.Location;
            var zone = world.Find(character.Id)?.ZoneUid ?? location.StageId;
            var position = req.Pos ?? new _vector3 { X = location.X, Y = location.Y, Z = location.Z };

            showcases.Place(character.Id, character.Name, zone, position, InventoryService.View(item));
        }

        await ctx.SendAsync(PacketType.GameClientProudItem, reply);
    }
}
