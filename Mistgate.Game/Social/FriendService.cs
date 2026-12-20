using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Social;
using Mistgate.Game.Characters;
using Mistgate.Game.Cluster;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Social;

/// <summary>Friend list, friend invites (persistent) and the online notifications that go with them.</summary>
public sealed class FriendService(GameDbContext db, PresenceService presence, SocialCardService cards)
{
    public const int MaxFriends = 50;
    public const int MaxRequests = 30;

    /// <summary>CLIENT_WORLD_FRIEND_REQUEST_LIST.type: invites received by me.</summary>
    public const int RequestsReceived = 0;

    /// <summary>CLIENT_WORLD_FRIEND_REQUEST_LIST.type: invites I sent.</summary>
    public const int RequestsSent = 1;

    private DbSet<Friendship> Friends => db.Set<Friendship>();

    private DbSet<FriendRequest> Requests => db.Set<FriendRequest>();

    /// <summary>
    /// A friend entry; level and stage come from the live player when online (<paramref name="online"/>, else this
    /// node), guild plate, profile and titles from its <paramref name="card"/>.
    /// </summary>
    public _friend_info_base Base(Character character, PresenceEntry? online = null, SocialCard? card = null)
    {
        var live = online ?? presence.Here(character.Id);
        var social = card ?? SocialCard.None;

        return new _friend_info_base
        {
            FriendUid = (ulong)character.Id,
            FriendClass = character.ClassId,
            Level = live?.Level ?? character.Level,
            Nickname = character.Name,
            CustomTitle = social.CustomTitle,
            Stageid = live?.StageId ?? character.Location.StageId,
            Combatpoint = character.CombatPoint,
            GuildUid = social.GuildUid,
            GuildName = social.GuildName,
            GuildMark = social.GuildMark,
            GuildMarkEdge = social.GuildMarkEdge,
            LastLogoutTime = live is null ? (ulong)UnixTime.Seconds(character.LastLogoutAt) : 0,
            Profile = social.Profile,
            EndlessTitleId = social.EndlessTitleId,
        };
    }

    /// <summary>The social card (guild plate, profile, titles) of one character.</summary>
    public Task<SocialCard> CardAsync(long characterId) => cards.ForAsync(characterId);

    public _friend_info Info(Character character, bool favorite, PresenceEntry? online = null, SocialCard? card = null)
    {
        return new _friend_info
        {
            FriendInfoBase = Base(character, online, card),
            Online = (online ?? presence.Here(character.Id)) is not null,
            Favorites = favorite,
        };
    }

    public async Task<List<_friend_info>> ListAsync(long me)
    {
        var friendships = await Friends.AsNoTracking().Where(f => f.CharacterId == me).ToListAsync();

        var friends = (await presence.ManyAsync(friendships.Select(f => f.FriendId))).ToDictionary(c => c.Id);
        var online = await presence.LocateManyAsync(friends.Keys);
        var socialCards = await cards.ForAsync(friends.Keys);

        return friendships
            .Where(f => friends.ContainsKey(f.FriendId))
            .Select(f => Info(friends[f.FriendId], f.Favorite, online.GetValueOrDefault(f.FriendId), socialCards[f.FriendId]))
            .OrderByDescending(info => info.Favorites)
            .ThenByDescending(info => info.Online)
            .ThenBy(info => info.FriendInfoBase.Nickname)
            .ToList();
    }

    public async Task<List<long>> FriendIdsAsync(long me)
    {
        return await Friends
            .AsNoTracking()
            .Where(f => f.CharacterId == me)
            .Select(f => f.FriendId)
            .ToListAsync();
    }

    public async Task<List<_friend_request_info>> RequestListAsync(long me, int type)
    {
        var sent = type == RequestsSent;
        var requests = sent
            ? await Requests.AsNoTracking().Where(r => r.SenderId == me).ToListAsync()
            : await Requests.AsNoTracking().Where(r => r.ReceiverId == me).ToListAsync();

        long OtherSide(FriendRequest request) => sent ? request.ReceiverId : request.SenderId;

        var others = (await presence.ManyAsync(requests.Select(OtherSide))).ToDictionary(c => c.Id);
        var online = await presence.LocateManyAsync(others.Keys);
        var socialCards = await cards.ForAsync(others.Keys);

        return requests
            .Where(request => others.ContainsKey(OtherSide(request)))
            .OrderByDescending(request => request.RequestedAt)
            .Select(request => new _friend_request_info
            {
                FriendInfoBase = Base(
                    others[OtherSide(request)],
                    online.GetValueOrDefault(OtherSide(request)),
                    socialCards[OtherSide(request)]),
                RequestTime = (ulong)UnixTime.Seconds(request.RequestedAt),
            })
            .ToList();
    }

    /// <summary>Send a friend invite. Returns 0 or a PacketError.</summary>
    public async Task<int> InviteAsync(long me, long targetId)
    {
        if (me == targetId)
        {
            return (int)PacketError.FriendRequestFailMyself;
        }

        var target = await presence.CharacterAsync(targetId);
        var self = await presence.CharacterAsync(me);
        if (target is null || self is null)
        {
            return (int)PacketError.FriendRequestNotTargetUser;
        }

        var error = await InviteErrorAsync(me, targetId);
        if (error != 0)
        {
            return error;
        }

        var request = new FriendRequest { SenderId = me, ReceiverId = targetId };
        Requests.Add(request);
        await db.SaveChangesAsync();

        var notify = new WORLD_CLIENT_NOTIFY_FRIEND_INVITE
        {
            FriendRequestInfo = new _friend_request_info
            {
                FriendInfoBase = Base(self, card: await cards.ForAsync(self.Id)),
                RequestTime = (ulong)UnixTime.Seconds(request.RequestedAt),
            },
        };
        await presence.SendAsync(targetId, PacketType.WorldClientNotifyFriendInvite, notify);

        return 0;
    }

    /// <summary>Withdraw my invite(s). Returns the receivers whose invite was removed.</summary>
    public async Task<List<long>> CancelAsync(long me, long targetId, bool all)
    {
        var requests = await Requests
            .Where(r => r.SenderId == me && (all || r.ReceiverId == targetId))
            .ToListAsync();

        Requests.RemoveRange(requests);
        await db.SaveChangesAsync();

        var notify = new WORLD_CLIENT_NOTIFY_FRIEND_INVITE_CANCEL { SendUserUid = (ulong)me };
        foreach (var request in requests)
        {
            await presence.SendAsync(request.ReceiverId, PacketType.WorldClientNotifyFriendInviteCancel, notify);
        }

        return requests.Select(r => r.ReceiverId).ToList();
    }

    /// <summary>Accept or refuse received invite(s). Returns (result, new friend) per processed invite.</summary>
    public async Task<List<(int Result, Character? Friend)>> AnswerAsync(long me, long senderId, bool all, bool agree)
    {
        var requests = await Requests
            .Where(r => r.ReceiverId == me && (all || r.SenderId == senderId))
            .OrderBy(r => r.RequestedAt)
            .ToListAsync();

        var self = await presence.CharacterAsync(me);
        if (requests.Count == 0 || self is null)
        {
            return [((int)PacketError.FriendRequestNotTargetUser, null)];
        }

        var results = new List<(int Result, Character? Friend)>();
        var myFriendCount = await Friends.CountAsync(f => f.CharacterId == me);

        foreach (var request in requests)
        {
            Requests.Remove(request);

            var (result, sender) = await AnswerOneAsync(me, request, agree, myFriendCount);
            if (agree && result == 0 && sender is not null)
            {
                myFriendCount++;
            }

            results.Add((result, sender));
        }

        await db.SaveChangesAsync();

        var notify = new WORLD_CLIENT_NOTIFY_FRIEND_INVITE_AGREE
        {
            Agree = agree,
            FriendInfo = Info(self, false, card: await cards.ForAsync(self.Id)),
        };
        var answered = results.Where(answer => answer.Friend is not null && answer.Result == 0);
        foreach (var (_, friend) in answered)
        {
            await presence.SendAsync(friend!.Id, PacketType.WorldClientNotifyFriendInviteAgree, notify);
        }

        return results;
    }

    public async Task<int> DeleteAsync(long me, long friendId)
    {
        var friendships = await Friends
            .Where(f => (f.CharacterId == me && f.FriendId == friendId)
                || (f.CharacterId == friendId && f.FriendId == me))
            .ToListAsync();

        if (friendships.All(f => f.CharacterId != me))
        {
            return (int)PacketError.FriendNotExistFriend;
        }

        Friends.RemoveRange(friendships);
        await db.SaveChangesAsync();

        var notify = new WORLD_CLIENT_NOTIFY_FRIEND_DEL { FriendUid = (ulong)me };
        await presence.SendAsync(friendId, PacketType.WorldClientNotifyFriendDel, notify);

        return 0;
    }

    public async Task<int> SetFavoriteAsync(long me, long friendId, bool favorite)
    {
        var friendship = await Friends.FirstOrDefaultAsync(f => f.CharacterId == me && f.FriendId == friendId);
        if (friendship is null)
        {
            return (int)PacketError.FriendNotExistFriend;
        }

        friendship.Favorite = favorite;
        await db.SaveChangesAsync();

        return 0;
    }

    /// <summary>
    /// Online players of the same world closest in level, leaving out me, my friends, players I already sent an invite
    /// to and players I blocked.
    /// </summary>
    public async Task<List<_recommend_friend_info>> RecommendAsync(long me, int max = 10)
    {
        var self = await presence.CharacterAsync(me);
        if (self is null)
        {
            return [];
        }

        var invited = await Requests.Where(request => request.SenderId == me).Select(request => request.ReceiverId).ToListAsync();
        var blocked = await db.Set<ChatBlock>().Where(block => block.CharacterId == me).Select(block => block.BlockedId).ToListAsync();
        var excluded = (await FriendIdsAsync(me)).Concat(invited).Concat(blocked).Append(me).ToHashSet();

        var candidates = (await presence.AllOnlineAsync(self.WorldId))
            .Where(player => !excluded.Contains(player.CharacterId))
            .OrderBy(player => Math.Abs(player.Level - self.Level))
            .Take(max)
            .Select(player => player.CharacterId)
            .ToList();

        var characters = await presence.ManyAsync(candidates);
        var socialCards = await cards.ForAsync(candidates);

        return characters
            .Select(character => new _recommend_friend_info
            {
                FriendInfoBase = Base(character, card: socialCards[character.Id]),
                Online = true,
            })
            .ToList();
    }

    /// <summary>Tell my online friends (on any node) that I just came online.</summary>
    public async Task AnnounceOnlineAsync(long me)
    {
        var friendIds = await FriendIdsAsync(me);
        var notify = new WORLD_CLIENT_FRIEND_ENTER_NOTIFY { EnterFriendUid = (ulong)me };

        await presence.SendManyAsync(friendIds, PacketType.WorldClientFriendEnterNotify, notify);
    }

    private async Task<int> InviteErrorAsync(long me, long targetId)
    {
        if (await Friends.AnyAsync(f => f.CharacterId == me && f.FriendId == targetId))
        {
            return (int)PacketError.FriendAlreadyExist;
        }

        if (await Requests.AnyAsync(r => r.SenderId == me && r.ReceiverId == targetId))
        {
            return (int)PacketError.FriendRequestAlreadyExist;
        }

        if (await Friends.CountAsync(f => f.CharacterId == me) >= MaxFriends)
        {
            return (int)PacketError.FriendListFull;
        }

        if (await Requests.CountAsync(r => r.SenderId == me) >= MaxRequests)
        {
            return (int)PacketError.FriendRequestSendListFull;
        }

        if (await Requests.CountAsync(r => r.ReceiverId == targetId) >= MaxRequests)
        {
            return (int)PacketError.FriendRequestRecvListFull;
        }

        return 0;
    }

    /// <summary>Answers one received invite; on acceptance both sides become friends.</summary>
    private async Task<(int Result, Character? Sender)> AnswerOneAsync(
        long me,
        FriendRequest request,
        bool agree,
        int myFriendCount)
    {
        var sender = await presence.CharacterAsync(request.SenderId);
        if (sender is null)
        {
            return ((int)PacketError.FriendRequestNotTargetUser, null);
        }

        if (!agree)
        {
            return (0, sender);
        }

        if (await Friends.AnyAsync(f => f.CharacterId == me && f.FriendId == sender.Id))
        {
            return ((int)PacketError.FriendAlreadyExist, sender);
        }

        var senderFriendCount = await Friends.CountAsync(f => f.CharacterId == sender.Id);
        if (myFriendCount >= MaxFriends || senderFriendCount >= MaxFriends)
        {
            return ((int)PacketError.FriendListFull, sender);
        }

        Friends.Add(new Friendship { CharacterId = me, FriendId = sender.Id });
        Friends.Add(new Friendship { CharacterId = sender.Id, FriendId = me });

        // A crossing invite in the other direction is now moot.
        var crossing = await Requests.Where(r => r.SenderId == me && r.ReceiverId == sender.Id).ToListAsync();
        Requests.RemoveRange(crossing);

        return (0, sender);
    }
}
