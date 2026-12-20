using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_MINIMAP_OBJECT_LIST (no own reply) -> pushes GAME_CLIENT_MINIMAP_OBJECT_ADD with the
/// DEAD_VALLEY_PROGRESS icons on the map of the battle.
/// </summary>
[Packet(PacketType.ClientGameMinimapObjectList)]
public sealed class MinimapObjectListHandler(DeadValleyService valley, DungeonService dungeons)
    : PacketHandler<CLIENT_GAME_MINIMAP_OBJECT_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MINIMAP_OBJECT_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var stay = await dungeons.StayAsync(characterId, DungeonService.DeadValley);

        var reply = new GAME_CLIENT_MINIMAP_OBJECT_ADD();
        if (stay is not null && stay.Value != 0)
        {
            reply.ObjectIdList.AddRange(valley.MinimapObjects(characterId, stay));
        }

        await ctx.SendAsync(PacketType.GameClientMinimapObjectAdd, reply);
    }
}
