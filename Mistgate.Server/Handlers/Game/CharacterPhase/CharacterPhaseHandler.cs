using Mistgate.Game.Phases;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterPhase;

/// <summary>
/// CLIENT_GAME_CHARACTER_PHASE -> GAME_CLIENT_CHARACTER_PHASE: switch to an unlocked class (or back to the origin
/// class).
/// </summary>
[Packet(PacketType.ClientGameCharacterPhase)]
public sealed class CharacterPhaseHandler(PhaseService phases) : PacketHandler<CLIENT_GAME_CHARACTER_PHASE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_PHASE req)
    {
        var result = ctx.Session.CharacterId is { } characterId
            ? await phases.SwitchAsync(characterId, req.PhaseClass)
            : (int)PacketError.CommonNotExistsCharacter;

        await ctx.SendAsync(PacketType.GameClientCharacterPhase, new GAME_CLIENT_CHARACTER_PHASE
        {
            Result = result,
            PhaseClass = req.PhaseClass,
        });
    }
}
