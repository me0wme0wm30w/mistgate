using Mistgate.Game.Force;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_FORCE_DATA -> learned force panels with level and running training timer.</summary>
[Packet(PacketType.ClientGameCharacterForceData)]
public sealed class CharacterForceDataHandler(ForceService forces) : PacketHandler<CLIENT_GAME_CHARACTER_FORCE_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_FORCE_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_FORCE_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var panels = await forces.ListAsync(characterId);
            reply.ForceInfoList.AddRange(panels.Select(ForceService.View));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterForceData, reply);
    }
}
