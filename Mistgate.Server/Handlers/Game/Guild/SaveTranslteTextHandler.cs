using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_SAVE_TRANSLTE_TEXT (60344) -> GAME_CLIENT_SAVE_TRANSLATE_TEXT. Store a translated guild text for one
/// language.
/// </summary>
[Packet(PacketType.ClientGameSaveTranslteText)]
public sealed class SaveTranslteTextHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_SAVE_TRANSLTE_TEXT>
{
    private const int MaxLength = 1000;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SAVE_TRANSLTE_TEXT req)
    {
        var reply = new GAME_CLIENT_SAVE_TRANSLATE_TEXT
        {
            TargetGuildUid = req.TargetGuildUid,
            ContentsIndex = req.ContentsIndex,
            LanaguageIdx = req.LanaguageIdx,
        };

        var guildId = (long)req.TargetGuildUid;
        if (await guilds.FindAsync(guildId) is null)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }
        else if (req.TranslateText.Length > MaxLength)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildWrongString);
        }
        else
        {
            await SaveTranslationAsync(guildId, req);
        }

        await ctx.SendAsync(PacketType.GameClientSaveTranslateText, reply);
    }

    private async Task SaveTranslationAsync(long guildId, CLIENT_GAME_SAVE_TRANSLTE_TEXT req)
    {
        var translations = guilds.Db.Set<GuildTranslation>();
        var existing = await translations.FirstOrDefaultAsync(translation =>
            translation.GuildId == guildId
            && translation.ContentsIndex == req.ContentsIndex
            && translation.LanguageIdx == req.LanaguageIdx);

        if (existing is null)
        {
            translations.Add(new GuildTranslation
            {
                GuildId = guildId,
                ContentsIndex = req.ContentsIndex,
                LanguageIdx = req.LanaguageIdx,
                Text = req.TranslateText,
            });
        }
        else
        {
            existing.Text = req.TranslateText;
        }

        await guilds.SaveAsync();
    }
}
