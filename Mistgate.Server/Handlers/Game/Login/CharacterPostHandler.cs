using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_POST (60103) -> GAME_CLIENT_CHARACTER_POST (13113): the character's post box in the old
/// login-data set (between CHARACTER_SKILL_DECK_SLOT_DATA and CHARACTER_ENERGY_POINT_DATA). The current client neither
/// sends 60103 nor handles 13113 and neither has a message of its own (the post box now loads through
/// CLIENT_GAME_MAIL_LIST), so the request is the empty CLIENT_GAME_MAIL_LIST and the reply streams the same
/// GAME_CLIENT_MAIL_LIST_DATA pages (20 mails each) on 13113.
/// </summary>
[Packet(PacketType.ClientGameCharacterPost)]
public sealed class CharacterPostHandler(MailService mail) : PacketHandler<CLIENT_GAME_MAIL_LIST>
{
    private const int PageSize = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_LIST req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var mails = characterId != 0 ? await mail.ListAsync(characterId) : [];

        var pages = mails.Chunk(PageSize).ToList();
        if (pages.Count == 0)
        {
            pages.Add([]);
        }

        for (var i = 0; i < pages.Count; i++)
        {
            var page = new GAME_CLIENT_MAIL_LIST_DATA { IsStart = i == 0, IsEnd = i == pages.Count - 1 };
            page.MailInfo.AddRange(pages[i].Select(entry => MailService.View(entry, characterId)));

            await ctx.SendAsync(PacketType.GameClientCharacterPost, page);
        }
    }
}
