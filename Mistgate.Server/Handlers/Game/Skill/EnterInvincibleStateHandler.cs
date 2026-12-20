using Mistgate.Game.Combat;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_ENTER_INVINCIBLE_STATE: mark the character invincible (cinematics, loading). No reply.
/// </summary>
[Packet(PacketType.ClientGameEnterInvincibleState)]
public sealed class EnterInvincibleStateHandler(CombatStateRegistry combat)
    : PacketHandler<_packet_c_enter_invincible_state>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_enter_invincible_state req)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            combat.SetInvincible(characterId, true);
        }

        return Task.CompletedTask;
    }
}
