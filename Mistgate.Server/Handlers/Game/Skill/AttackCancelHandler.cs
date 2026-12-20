using Mistgate.Game.Combat;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_ATTACK_CANCEL: the client aborted an attack in flight; drop it from the combat state. No reply.
/// </summary>
[Packet(PacketType.ClientGameAttackCancel)]
public sealed class AttackCancelHandler(CombatStateRegistry combat) : PacketHandler<_packet_c_attackcancel>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_attackcancel req)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            combat.CancelAttack(characterId, req.AttackId);
        }

        return Task.CompletedTask;
    }
}
