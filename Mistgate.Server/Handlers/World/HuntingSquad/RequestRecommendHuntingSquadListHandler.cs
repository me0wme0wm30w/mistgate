using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.HuntingSquad;

/// <summary>
/// CLIENT_WORLD_REQUEST_RECOMMEND_HUNTING_SQUAD_LIST -> picks the fullest open squads for the dungeon (server state
/// only: the client ignores hunting squad replies).
/// </summary>
[Packet(PacketType.ClientWorldRequestRecommendHuntingSquadList)]
public sealed class RequestRecommendHuntingSquadListHandler(HuntingSquadService squads)
    : PacketHandler<CLIENT_WORLD_REQUEST_RECOMMEND_HUNTING_SQUAD_LIST>
{
    private const int MaxRecommendations = 5;

    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQUEST_RECOMMEND_HUNTING_SQUAD_LIST req)
    {
        var dungeons = req.RecommendDungeonIndex.ToHashSet();

        var recommended = squads.Open(0, ctx.Session.CharacterId ?? 0)
            .Where(squad => dungeons.Count == 0 || dungeons.Contains(squad.TargetDungeonIndex))
            .Take(MaxRecommendations)
            .ToList();

        ctx.Log.LogInformation(
            "hunting squad recommend for dungeons {Dungeons}: {Uids}",
            string.Join(",", dungeons),
            string.Join(",", recommended.Select(squad => squad.Uid)));

        return Task.CompletedTask;
    }
}
