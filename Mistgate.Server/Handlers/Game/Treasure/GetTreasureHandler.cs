using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Treasure;

/// <summary>
/// CLIENT_GAME_GET_TREASURE {treasure_id}: mark a treasure as found (<see cref="GrowthKind.Treasure"/> grade 1). No
/// reply.
/// </summary>
[Packet(PacketType.ClientGameGetTreasure)]
public sealed class GetTreasureHandler(GrowthService growth) : PacketHandler<CLIENT_GAME_GET_TREASURE>
{
    private const int NotFound = 0;
    private const int Found = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_TREASURE req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        if (characterId == 0 || req.TreasureId == 0) return;

        var treasure = await growth.GetAsync(characterId, GrowthKind.Treasure, req.TreasureId);
        if (treasure.Grade == NotFound)
        {
            treasure.Grade = Found;
        }

        await growth.SaveAsync();
    }
}
