using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_COMPOSE_POINT_DATA -> accumulated compose fail points per type (GrowthKind.ComposeFail).
/// </summary>
[Packet(PacketType.ClientGameCharacterComposePointData)]
public sealed class CharacterComposePointDataHandler(GrowthService growth)
    : PacketHandler<CLIENT_GAME_CHARACTER_COMPOSE_POINT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_COMPOSE_POINT_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_COMPOSE_POINT_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var failPoints = await growth.ListAsync(characterId, GrowthKind.ComposeFail);

            reply.ComposeFailInfo.AddRange(failPoints.Select(point => new _compose_fail_data
            {
                FailPointType = (int)point.Key,
                CorrentFailPoint = (int)point.Exp,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterComposePointData, reply);
    }
}
