using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.HuntingSquad;

/// <summary>
/// CLIENT_WORLD_LOCK_SLOT -> leader closes one free slot (server state only: the client ignores hunting squad replies).
/// </summary>
[Packet(PacketType.ClientWorldLockSlot)]
public sealed class LockSlotHandler(HuntingSquadService squads) : PacketHandler<CLIENT_WORLD_LOCK_SLOT>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_LOCK_SLOT req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return Task.CompletedTask;

        var (result, squad) = squads.Led(characterId, (long)req.HuntingSquadUid);
        if (squad is not null)
        {
            lock (squad.Sync)
            {
                if (squad.LockedSlotCount + squad.Members.Count < HuntingSquadGroup.MaxSlots)
                {
                    squad.LockedSlotCount++;
                }
                else
                {
                    result = (int)PacketError.HuntingSquadNotEnoughEmptySlot;
                }
            }
        }

        ctx.Log.LogInformation(
            "hunting squad {Uid} lock slot: {Result} (locked {Locked})",
            req.HuntingSquadUid,
            (PacketError)result,
            squad?.LockedSlotCount);

        return Task.CompletedTask;
    }
}
