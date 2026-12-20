using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.HuntingSquad;

/// <summary>
/// CLIENT_WORLD_HUNTING_SQUAD_LIST -> collects the open squads for the dungeon (server state only: the client ignores
/// hunting squad replies).
/// </summary>
[Packet(PacketType.ClientWorldHuntingSquadList)]
public sealed class HuntingSquadListHandler(HuntingSquadService squads) : PacketHandler<CLIENT_WORLD_HUNTING_SQUAD_LIST>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_HUNTING_SQUAD_LIST req)
    {
        var openSquads = squads.Open(req.DungeonIndex, ctx.Session.CharacterId ?? 0);
        ctx.Log.LogInformation(
            "hunting squad list for dungeon {Dungeon}: {Count} open",
            req.DungeonIndex,
            openSquads.Count);

        return Task.CompletedTask;
    }
}
