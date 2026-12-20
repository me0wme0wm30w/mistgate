using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>CLIENT_GAME_NTF_MAIL_READ -> marks the mail as read.</summary>
[Packet(PacketType.ClientGameNtfMailRead)]
public sealed class NtfMailReadHandler(MailService mail) : PacketHandler<CLIENT_GAME_NTF_MAIL_READ>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_NTF_MAIL_READ req)
    {
        if (ctx.Session.CharacterId is not { } me) return;
        if (await mail.FindAsync(me, (long)req.MailUid) is not { IsRead: false } message) return;

        message.IsRead = true;
        await mail.SaveAsync();
    }
}
