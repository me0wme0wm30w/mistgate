using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_DEL -> deletes the listed mails (mails still holding gifts are kept); GAME_CLIENT_MAIL_DEL {deleted
/// uids}.
/// </summary>
[Packet(PacketType.ClientGameMailDel)]
public sealed class MailDelHandler(MailService mail) : PacketHandler<_packet_c_mail_del>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_mail_del req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var wanted = req.MailUid.Select(uid => (long)uid).ToHashSet();
        var mailbox = await mail.ListAsync(me);
        var found = mailbox.Where(item => wanted.Contains(item.Id)).ToList();

        var (deleted, keptGift) = await mail.DeleteAsync(found);

        var reply = new _packet_s_mail_del { Result = ResultOf(deleted.Count == wanted.Count, keptGift) };
        reply.DelMailUid.AddRange(deleted.Select(id => (ulong)id));
        await ctx.SendAsync(PacketType.GameClientMailDel, reply);
    }

    private static uint ResultOf(bool allDeleted, bool keptGift)
    {
        if (allDeleted)
        {
            return 0u;
        }

        return keptGift ? (uint)PacketError.MailExistsGift : (uint)PacketError.MailSystemError;
    }
}
