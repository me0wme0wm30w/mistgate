using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_DELETE_ALL -> deletes every read mail without pending gifts (of the type, 0 = all);
/// GAME_CLIENT_MAIL_DEL {deleted uids}.
/// </summary>
[Packet(PacketType.ClientGameMailDeleteAll)]
public sealed class MailDeleteAllHandler(MailService mail) : PacketHandler<CLIENT_GAME_MAIL_DELETE_ALL>
{
    private const uint AllMailTypes = 0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_DELETE_ALL req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var mailbox = await mail.ListAsync(me);
        var targets = mailbox
            .Where(item => item.IsRead && !item.HasPendingGift)
            .Where(item => req.MailType == AllMailTypes || item.MailType == (int)req.MailType)
            .ToList();

        var (deleted, _) = await mail.DeleteAsync(targets);

        var reply = new _packet_s_mail_del();
        reply.DelMailUid.AddRange(deleted.Select(id => (ulong)id));
        await ctx.SendAsync(PacketType.GameClientMailDel, reply);
    }
}
