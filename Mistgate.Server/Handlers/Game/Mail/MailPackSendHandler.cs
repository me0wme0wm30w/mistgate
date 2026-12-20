using Mistgate.Game.Characters;
using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_PACK_SEND -> the same mail to every listed receiver (each online receiver gets
/// GAME_CLIENT_MAIL_NEW).
/// </summary>
[Packet(PacketType.ClientGameMailPackSend)]
public sealed class MailPackSendHandler(MailService mail, PresenceService presence)
    : PacketHandler<CLIENT_GAME_MAIL_PACK_SEND>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_PACK_SEND req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var sender = await presence.CharacterAsync(me);
        if (sender is null || req.SendMail is null) return;

        var receivers = await presence.ManyAsync(req.RecvUserIdList.Select(uid => (long)uid));
        var sent = 0;
        foreach (var receiver in receivers)
        {
            var copy = req.SendMail.Clone();
            copy.ReceiveNickName = receiver.Name;

            var outcome = await mail.SendAsync(sender, receiver, copy);
            if (outcome.Result == 0)
            {
                sent++;
            }
        }

        ctx.Log.LogInformation(
            "mail pack from {Name}: {Sent}/{Total} delivered",
            sender.Name,
            sent,
            req.RecvUserIdList.Count);
    }
}
