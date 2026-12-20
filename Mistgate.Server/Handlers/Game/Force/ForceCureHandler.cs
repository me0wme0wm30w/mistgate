using Mistgate.Game.Force;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Force;

/// <summary>
/// CLIENT_GAME_FORCE_CURE -> GAME_CLIENT_FORCE_CURE: cure force slump. Slumps are not inflicted on this server, so the
/// cure succeeds and returns every force panel unchanged.
/// </summary>
[Packet(PacketType.ClientGameForceCure)]
public sealed class ForceCureHandler(ForceService forces, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_FORCE_CURE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FORCE_CURE req)
    {
        var reply = new GAME_CLIENT_FORCE_CURE();
        if (ctx.Session.CharacterId is { } characterId)
        {
            var panels = await forces.ListAsync(characterId);
            reply.UpdateForceList.AddRange(panels.Select(ForceService.View));
        }
        else
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }

        await ctx.SendAsync(PacketType.GameClientForceCure, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
