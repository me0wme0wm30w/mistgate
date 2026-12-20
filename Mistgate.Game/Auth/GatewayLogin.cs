using Mistgate.Game.WorldServers;

namespace Mistgate.Game.Auth;

/// <summary>
/// Who a new Gateway connection authenticated as: the account, and either the character / world its key was handed out
/// for or the pending transit that decides the world instead.
/// </summary>
public sealed record GatewayLogin(long AccountId, long? CharacterId, int WorldId, WorldTransit? Transit = null)
{
    public static GatewayLogin From(AuthTicket ticket) => new(ticket.AccountId, ticket.CharacterId, ticket.WorldId);

    public static GatewayLogin On(WorldTransit transit) => new(transit.AccountId, null, transit.WorldId, transit);
}
