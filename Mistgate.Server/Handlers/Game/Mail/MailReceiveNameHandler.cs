using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_RECEIVE_NAME -> receiver name check (the client ignores the reply, so the result is only logged).
/// </summary>
[Packet(PacketType.ClientGameMailReceiveName)]
public sealed class MailReceiveNameHandler(PresenceService presence) : PacketHandler<CLIENT_GAME_MAIL_RECEIVE_NAME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_RECEIVE_NAME req)
    {
        var target = await presence.ByNameAsync(req.ReceiveNickName);

        string result;
        if (target is null)
        {
            result = "not found";
        }
        else
        {
            result = target.Id == ctx.Session.CharacterId ? "self" : "ok";
        }

        ctx.Log.LogInformation("mail receiver check {Name}: {Result}", req.ReceiveNickName, result);
    }
}
