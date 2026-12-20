using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_LIST -> GAME_CLIENT_MAIL_LIST_DATA pages (is_start on the first, is_end on the last) with the
/// mailbox.
/// </summary>
[Packet(PacketType.ClientGameMailList)]
public sealed class MailListHandler(MailService mail) : PacketHandler<CLIENT_GAME_MAIL_LIST>
{
    private const int MailsPerPage = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_LIST req)
    {
        var mails = ctx.Session.CharacterId is { } me ? await mail.ListAsync(me) : [];

        var pages = mails.Chunk(MailsPerPage).ToList();
        if (pages.Count == 0)
        {
            pages.Add([]);
        }

        for (var i = 0; i < pages.Count; i++)
        {
            var page = new GAME_CLIENT_MAIL_LIST_DATA
            {
                IsStart = i == 0,
                IsEnd = i == pages.Count - 1,
                SendCostType = 0,
                SendCostValue = 0,
            };
            page.MailInfo.AddRange(pages[i].Select(item => MailService.View(item, ctx.Session.CharacterId ?? 0)));
            await ctx.SendAsync(PacketType.GameClientMailListData, page);
        }
    }
}
