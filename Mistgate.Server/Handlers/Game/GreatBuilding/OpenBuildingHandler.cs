using Mistgate.Game.Characters;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_OPEN_BUILDING (60578) -> GAME_CLIENT_OPEN_BUILDING. Open a great building once its open conditions are
/// met.
/// </summary>
[Packet(PacketType.ClientGameOpenBuilding)]
public sealed class OpenBuildingHandler(GreatBuildingService buildings, CharacterService characters)
    : PacketHandler<CLIENT_GAME_OPEN_BUILDING>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_OPEN_BUILDING req)
    {
        var reply = new GAME_CLIENT_OPEN_BUILDING { BuildingUid = req.BuildingUid };
        var buildingId = (int)req.BuildingUid;
        var character = ctx.Session.CharacterId is { } characterId ? await characters.FindAsync(characterId) : null;

        if (character is null || buildings.Def(buildingId) is not { } definition)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundBuilding;
        }
        else if (!await buildings.CanOpenAsync(character.Id, definition, character.Level))
        {
            reply.Result = (uint)PacketError.GreatBuildingOpenConditionNotMet;
        }
        else
        {
            var building = await buildings.GetAsync(character.Id, buildingId);
            building.Opened = true;
            await buildings.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientOpenBuilding, reply);
    }
}
