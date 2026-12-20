using Mistgate.Game.Combat;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>CLIENT_GAME_LEAVE_INVINCIBLE_STATE: clear the invincible flag. No reply.</summary>
[Packet(PacketType.ClientGameLeaveInvincibleState)]
public sealed class LeaveInvincibleStateHandler(CombatStateRegistry combat)
    : PacketHandler<_packet_c_leave_invincible_state>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_leave_invincible_state req)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            combat.SetInvincible(characterId, false);
        }

        return Task.CompletedTask;
    }
}
