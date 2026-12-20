using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Trigger;

/// <summary>
/// CLIENT_GAME_ACTIVATE_TRIGGER: the client entered a map trigger (TRIGGER_GROUPBASE). Triggers drive client-side
/// phasing/cinematics; logged (no reply id).
/// </summary>
[NoServerEffect("Map triggers drive client-side phasing/cinematics; TRIGGER_GROUPBASE has no server action and the client does not receive GAME_CLIENT_ACTIVATE_TRIGGER.")]
[Packet(PacketType.ClientGameActivateTrigger)]
public sealed class ActivateTriggerHandler : PacketHandler<_packet_c_activate_trigger>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_activate_trigger req)
    {
        ctx.Log.LogDebug(
            "trigger {Group}/{Trigger} activated by {Id} (link {Type}:{Uid})",
            req.TriggerGroupId,
            req.Triggerid,
            ctx.Session.CharacterId,
            req.LinkEntityType,
            req.LinkEntityUid);

        return Task.CompletedTask;
    }
}
