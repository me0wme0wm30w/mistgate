using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.HuntingSquad;

/// <summary>
/// CLIENT_WORLD_HUNTING_SQUAD_NOTIFY_READY -> sets the member's ready flag (server state only: the client ignores
/// hunting squad replies).
/// </summary>
[Packet(PacketType.ClientWorldHuntingSquadNotifyReady)]
public sealed class HuntingSquadNotifyReadyHandler(HuntingSquadService squads)
    : PacketHandler<CLIENT_WORLD_HUNTING_SQUAD_NOTIFY_READY>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_HUNTING_SQUAD_NOTIFY_READY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return Task.CompletedTask;
        if (squads.Registry.Get((long)req.HuntingSquadUid) is not { } squad) return Task.CompletedTask;

        int readyCount;
        int memberCount;
        lock (squad.Sync)
        {
            var member = squad.Members.FirstOrDefault(other => other.CharacterId == characterId);
            if (member is null)
            {
                return Task.CompletedTask;
            }

            member.IsReady = req.IsReady;
            readyCount = squad.Members.Count(other => other.IsReady);
            memberCount = squad.Members.Count;
        }

        ctx.Log.LogInformation("hunting squad {Uid}: {Ready}/{Total} ready", squad.Uid, readyCount, memberCount);

        return Task.CompletedTask;
    }
}
