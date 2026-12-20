using Mistgate.Game.Characters;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_PK_TRACEABLILITY_CHECK -> GAME_CLIENT_PK_TRACEABLILITY_CHECK: where an online opponent from the PK
/// history is now, within PK_SYSTEM.AdditionActionAbleTime of the event.
/// </summary>
[Packet(PacketType.ClientGamePkTraceablilityCheck)]
public sealed class PkTraceablilityCheckHandler(
    PlayerKillService playerKill,
    WantedRulesRegistry wantedRules,
    WorldService world,
    CharacterService characters) : PacketHandler<CLIENT_GAME_PK_TRACEABLILITY_CHECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_TRACEABLILITY_CHECK req)
    {
        var reply = new GAME_CLIENT_PK_TRACEABLILITY_CHECK();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (await playerKill.EventAsync(characterId, req.EventTime, req.TargetUid) is not { } pkEvent)
        {
            reply.Result = (uint)PacketError.PkInvalidTargetCharacter;
        }
        else if (!wantedRules.ActionOpen(pkEvent.At, DateTime.UtcNow))
        {
            reply.Result = (uint)PacketError.PkUntrackableStateCharacter;
        }
        else if (world.Find((long)req.TargetUid) is not { } target
            || await characters.FindAsync(target.CharacterId) is not { } targetCharacter)
        {
            reply.Result = (uint)PacketError.PkUntrackableStateCharacter;
        }
        else
        {
            reply.TargetStageid = (uint)targetCharacter.Location.StageId;
            reply.TargetPosition = target.Position;
        }

        await ctx.SendAsync(PacketType.GameClientPkTraceablilityCheck, reply);
    }
}
