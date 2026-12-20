using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_TRANSLTAE_TEXT (60343) -> GAME_CLIENT_TRANSLATE_TEXT. A saved translation of a guild text, falling back
/// to the original text (contents 1 = PR, otherwise notice) when no translation was saved for that language.
/// </summary>
[Packet(PacketType.ClientGameTransltaeText)]
public sealed class TransltaeTextHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_TRANSLTAE_TEXT>
{
    private const int ContentsPr = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_TRANSLTAE_TEXT req)
    {
        var reply = new GAME_CLIENT_TRANSLATE_TEXT
        {
            GuildUid = req.TargetGuildUid,
            ContentsIndex = req.ContentsIndex,
            LanaguageIdx = req.LanaguageIdx,
        };

        var guildId = (long)req.TargetGuildUid;
        if (await guilds.FindAsync(guildId) is not { } guild)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }
        else
        {
            var translation = await guilds.Db.Set<GuildTranslation>().FirstOrDefaultAsync(saved =>
                saved.GuildId == guildId
                && saved.ContentsIndex == req.ContentsIndex
                && saved.LanguageIdx == req.LanaguageIdx);
            var original = req.ContentsIndex == ContentsPr ? guild.Pr : guild.Notice;
            reply.TranslateText = translation?.Text ?? original;
        }

        await ctx.SendAsync(PacketType.GameClientTranslateText, reply);
    }
}
