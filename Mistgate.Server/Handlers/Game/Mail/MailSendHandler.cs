using Mistgate.Game.Characters;
using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_SEND -> stores the mail for the named receiver; GAME_CLIENT_MAIL_SEND, and GAME_CLIENT_MAIL_NEW to
/// the receiver when online.
/// </summary>
[Packet(PacketType.ClientGameMailSend)]
public sealed class MailSendHandler(MailService mail, PresenceService presence) : PacketHandler<CLIENT_GAME_MAIL_SEND>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_SEND req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var sender = await presence.CharacterAsync(me);
        if (sender is null) return;

        var receiver = await presence.ByNameAsync(req.SendMail?.ReceiveNickName ?? "");
        var (result, sent) = req.SendMail is null
            ? ((int)PacketError.MailTitleWrongInputData, null)
            : await mail.SendAsync(sender, receiver, req.SendMail);

        var reply = new GAME_CLIENT_MAIL_SEND { Result = (uint)result };
        if (sent is not null)
        {
            reply.MailData = MailService.View(sent, me);
        }

        await ctx.SendAsync(PacketType.GameClientMailSend, reply);
    }
}
