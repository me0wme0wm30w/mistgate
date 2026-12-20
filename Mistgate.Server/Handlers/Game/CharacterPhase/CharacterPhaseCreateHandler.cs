using Mistgate.Game.Phases;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterPhase;

/// <summary>
/// CLIENT_GAME_CHARACTER_PHASE_CREATE -> GAME_CLIENT_CHARACTER_PHASE_CREATE: unlock another class (CLASS_PHASE cost or
/// item) with the look chosen for it (customize_list), worn whenever the character switches to that class.
/// </summary>
[Packet(PacketType.ClientGameCharacterPhaseCreate)]
public sealed class CharacterPhaseCreateHandler(PhaseService phases) : PacketHandler<CLIENT_GAME_CHARACTER_PHASE_CREATE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_PHASE_CREATE req)
    {
        var reply = new GAME_CLIENT_CHARACTER_PHASE_CREATE { PhaseClass = req.PhaseClass };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var created = await phases.CreateAsync(characterId, req.PhaseClass, req.IsUseItem, req.CustomizeList);
            reply.Result = created.Error;
            reply.CostInfo.AddRange(created.Costs);
        }

        await ctx.SendAsync(PacketType.GameClientCharacterPhaseCreate, reply);
    }
}
