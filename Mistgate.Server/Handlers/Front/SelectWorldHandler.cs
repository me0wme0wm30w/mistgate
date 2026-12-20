using Mistgate.Config;
using Mistgate.Game.Auth;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_SELECT_WORLD -> FRONT_CLIENT_SELECT_WORLD (the world's Gateway address + one-shot auth key carrying the
/// world, so the Gateway session lists and creates characters of that world). A session that has not signed in is refused
/// with AUTH_UNAUTHORIZED, an unknown world with AUTH_ERROR_NOT_EXIST_SELECT_WORLD and a closed one with
/// AUTH_ERROR_SERVER_CHECKING ("Server under maintenance.").
/// </summary>
[Packet(PacketType.ClientFrontSelectWorld)]
public sealed class SelectWorldHandler(AuthTickets tickets, WorldRegistry worlds)
    : PacketHandler<CLIENT_FRONT_SELECT_WORLD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_SELECT_WORLD req)
    {
        var selected = worlds.Find((int)req.WorldId) ?? (req.WorldId == 0 ? worlds.Default : null);
        var refusal = Refusal(ctx.Session.AccountId, selected);
        var accepted = refusal == 0;
        if (accepted)
        {
            ctx.Session.WorldId = selected!.Id;
        }

        var authKey = accepted && ctx.Session.AccountId is { } accountId
            ? await tickets.IssueAsync(accountId, worldId: selected!.Id)
            : "";

        await ctx.SendAsync(new FRONT_CLIENT_SELECT_WORLD
        {
            Result = refusal,
            WorldId = req.WorldId,
            Ip = worlds.HostOf(selected?.Id ?? 0),
            Port = worlds.PortOf(selected?.Id ?? 0),
            AuthKey = authKey,
        });
    }

    private static int Refusal(long? accountId, WorldSettings? selected)
    {
        if (accountId is null)
        {
            return (int)PacketError.AuthUnauthorized;
        }

        if (selected is null)
        {
            return (int)PacketError.AuthErrorNotExistSelectWorld;
        }

        return selected.Open ? 0 : (int)PacketError.AuthErrorServerChecking;
    }
}
