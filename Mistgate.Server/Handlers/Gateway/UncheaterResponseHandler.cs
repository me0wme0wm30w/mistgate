using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Gateway;

/// <summary>
/// Answer to GATEWAY_CLIENT_UNCHEATER_COOKIE, which this server never sends, so there is nothing to verify.
/// </summary>
[NoServerEffect("Answer to GATEWAY_CLIENT_UNCHEATER_COOKIE, which this server never sends.")]
[Packet(PacketType.ClientGatewayUncheaterResponse)]
[BeforeAuth]
public sealed class UncheaterResponseHandler : PacketHandler<CLIENT_GATEWAY_UNCHEATER_RESPONSE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GATEWAY_UNCHEATER_RESPONSE req) => Task.CompletedTask;
}
