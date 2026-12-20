using Mistgate.Domain.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;
using CharacterRecord = Mistgate.Domain.Characters.Character;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_SEND_GIFT_GUILD_FRIENDSHIP_LIST -> GAME_CLIENT_SEND_GIFT_GUILD_FRIENDSHIP_LIST: other live characters of
/// this world as gift targets, with their guild plate and last logout time (0 while online).
/// </summary>
[Packet(PacketType.ClientGameSendGiftGuildFriendshipList)]
public sealed class SendGiftGuildFriendshipListHandler(GameDbContext db, SocialCardService cards, GuildViewService guildViews)
    : PacketHandler<CLIENT_GAME_SEND_GIFT_GUILD_FRIENDSHIP_LIST>
{
    private const int MaxTargets = 100;
    private const int FriendshipTypeWorld = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEND_GIFT_GUILD_FRIENDSHIP_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var me = db.Characters
            .Where(character => character.Id == characterId)
            .Select(character => new { character.WorldId })
            .FirstOrDefault();

        var reply = new GAME_CLIENT_SEND_GIFT_GUILD_FRIENDSHIP_LIST { Result = 0 };

        if (me is not null)
        {
            var others = db.Characters
                .Where(character => character.WorldId == me.WorldId
                    && character.Id != characterId
                    && character.DeletedAt == null)
                .OrderByDescending(character => character.Level)
                .Take(MaxTargets)
                .ToList();

            var socialCards = await cards.ForAsync(others.Select(character => character.Id));
            reply.FriendshipList.AddRange(others.Select(character => ToFriendshipInfo(character, socialCards[character.Id])));
        }

        await ctx.SendAsync(PacketType.GameClientSendGiftGuildFriendshipList, reply);
    }

    private _guild_friendship_info ToFriendshipInfo(CharacterRecord character, SocialCard card)
    {
        return new _guild_friendship_info
        {
            FriendshipType = FriendshipTypeWorld,
            UserUid = (ulong)character.Id,
            Nickname = character.Name,
            Level = (uint)character.Level,
            ClassId = (uint)character.ClassId,
            CombatPoint = (uint)character.CombatPoint,
            LogoutTime = guildViews.LogoutTime(character),
            GuildNameInfo = card.Guild ?? new _guild_name_ui_info(),
        };
    }
}
