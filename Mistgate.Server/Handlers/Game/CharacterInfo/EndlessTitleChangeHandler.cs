using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterInfo;

/// <summary>
/// CLIENT_GAME_ENDLESS_TITLE_CHANGE -> GAME_CLIENT_ENDLESS_TITLE_CHANGE: select an owned endless title (0 = none) and
/// background; the players around see it through GAME_CLIENT_ENDLESS_TITLE_CHANGE_FIELD_BROADCAST.
/// </summary>
[Packet(PacketType.ClientGameEndlessTitleChange)]
public sealed class EndlessTitleChangeHandler(
    ProfileService profiles,
    TitleService titles,
    FieldIdentityService fieldIdentity)
    : PacketHandler<CLIENT_GAME_ENDLESS_TITLE_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENDLESS_TITLE_CHANGE req)
    {
        var reply = new GAME_CLIENT_ENDLESS_TITLE_CHANGE { TitleId = req.TitleId, TitleBg = req.TitleBg };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (!await titles.OwnsAsync(characterId, req.TitleId))
        {
            reply.Result = (int)PacketError.EndlessTitleNotHaveTitle;
        }
        else
        {
            var profile = await profiles.GetAsync(characterId);
            profile.EndlessTitleId = req.TitleId;
            profile.EndlessTitleBg = req.TitleBg;
            await profiles.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientEndlessTitleChange, reply);

        if (reply.Result == 0)
        {
            await fieldIdentity.EndlessTitleChangedAsync(ctx.Session.CharacterId!.Value, req.TitleId, req.TitleBg);
        }
    }
}
