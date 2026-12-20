using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.HuntingSquad;

/// <summary>
/// CLIENT_WORLD_UNLOCK_SLOT -> leader reopens a locked slot (server state only: the client ignores hunting squad
/// replies).
/// </summary>
[Packet(PacketType.ClientWorldUnlockSlot)]
public sealed class UnlockSlotHandler(HuntingSquadService squads) : PacketHandler<CLIENT_WORLD_UNLOCK_SLOT>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNLOCK_SLOT req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return Task.CompletedTask;

        var (result, squad) = squads.Led(characterId, (long)req.HuntingSquadUid);
        if (squad is not null)
        {
            lock (squad.Sync)
            {
                if (squad.LockedSlotCount > 0)
                {
                    squad.LockedSlotCount--;
                }
                else
                {
                    result = (int)PacketError.HuntingSquadChangeSameValue;
                }
            }
        }

        ctx.Log.LogInformation(
            "hunting squad {Uid} unlock slot: {Result} (locked {Locked})",
            req.HuntingSquadUid,
            (PacketError)result,
            squad?.LockedSlotCount);

        return Task.CompletedTask;
    }
}
