using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Chatting;
using Mistgate.Domain.Social;
using Mistgate.Game.Characters;
using Mistgate.Game.Cluster;
using Mistgate.Game.HuntingSquad;
using Mistgate.Game.Party;
using Mistgate.Game.Social;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Chatting;

/// <summary>
/// Chat routing (world / party / squad / zone / whisper), whisper history and the chat block list. In a cluster, members of the
/// sender's clan / alliance / party / squad that play on other nodes get the line through the cluster bus, and so does a world
/// channel this node does not host (Game.Cluster.ClusterDeliveryRegistry); zone chat stays in the zone. Lines and whispers
/// of a character the operator muted (Character.MutedUntil) are dropped.
/// </summary>
public sealed class ChatService(
    GameDbContext db,
    PresenceService presence,
    PartyRegistry parties,
    HuntingSquadRegistry squads,
    GuildChatBacklogRegistry guildBacklog,
    ClusterDeliveryRegistry cluster,
    SocialCardService cards,
    ILogger<ChatService> log)
{
    public const int MaxMessageLength = 200;
    public const int MaxBlocks = 100;
    public const int WhisperHistory = 100;

    private ChatAudience Audience => new(db, presence, parties, squads, cluster);

    private DbSet<ChatBlock> Blocks => db.Set<ChatBlock>();

    private DbSet<WhisperMessage> Whispers => db.Set<WhisperMessage>();

    public static string Clip(string? message)
    {
        var text = message ?? "";

        return text.Length > MaxMessageLength ? text[..MaxMessageLength] : text;
    }

    public static _chatting_header Header(PlayerEntity player, int shareType = 0) => new()
    {
        Uid = (ulong)player.CharacterId,
        Name = player.Name,
        ClassType = player.ClassId,
        Level = player.Level,
        ShareType = shareType,
        SendTime = (ulong)UnixTime.Now,
        WorldId = (uint)player.WorldId,
        ChattingServerWorldId = (uint)PresenceService.PlayWorld(player),
        GuildName = player.Guild?.GuildName ?? "",
        Profile = "",
    };

    /// <summary>Header of a stored character (whispers, whisper history); guild name and profile come from its card.</summary>
    public static _chatting_header Header(
        Character character,
        int shareType = 0,
        DateTime? at = null,
        SocialCard? card = null) => new()
    {
        Uid = (ulong)character.Id,
        Name = character.Name,
        ClassType = character.ClassId,
        Level = character.Level,
        ShareType = shareType,
        SendTime = (ulong)(at is { } sentAt ? UnixTime.Seconds(sentAt) : UnixTime.Now),
        WorldId = (uint)character.WorldId,
        ChattingServerWorldId = (uint)character.WorldId,
        GuildName = card?.GuildName ?? "",
        Profile = card?.Profile ?? "",
    };

    public static _search_user_info SearchInfo(Character character, DateTime? lastChat = null) => new()
    {
        SearchUid = character.Id,
        SearchName = character.Name,
        SearchProfile = "",
        RegDate = UnixTime.Seconds(character.CreatedAt),
        LastChatMsgTime = UnixTime.Seconds(lastChat),
        ClassId = (uint)character.ClassId,
        Level = (uint)character.Level,
        CombatPoint = (uint)Math.Max(0, character.CombatPoint),
    };

    public static _block_user_info BlockInfo(Character character) => new()
    {
        BlockUserUid = (ulong)character.Id,
        BlockUserName = character.Name,
        BlockUserProfile = "",
    };

    // ---- channel chat --------------------------------------------------------------------------------------

    /// <summary>Who receives a message of <paramref name="channel"/> sent by <paramref name="sender"/> (sender included).</summary>
    public Task<List<PlayerEntity>> RecipientsAsync(PlayerEntity sender, int channel) =>
        Audience.RecipientsAsync(sender, channel);

    /// <summary>Deliver GAME_CLIENT_CHATMSG to every recipient that has not blocked the sender.</summary>
    public async Task<int> BroadcastAsync(PlayerEntity sender, int channel, string message, int shareType = 0, ulong targetUid = 0)
    {
        if (await IsMutedAsync(sender.CharacterId))
        {
            log.LogInformation("chat[{Channel}] {Name} is muted: line dropped", channel, sender.Name);
            return 0;
        }

        var recipients = await RecipientsAsync(sender, channel);
        var blockers = await BlockersOfAsync(sender.CharacterId);
        var packet = new GAME_CLIENT_CHATMSG
        {
            ChatHeader = Header(sender, shareType),
            Msg = Clip(message),
            Type = channel,
            TargetUid = targetUid,
        };

        var delivered = 0;
        foreach (var player in recipients.Where(player => !blockers.Contains(player.CharacterId)))
        {
            await presence.SendAsync(player, PacketType.GameClientChatmsg, packet);
            delivered++;
        }

        await Audience.ShareWithOtherNodesAsync(sender, channel, packet, blockers);

        if (channel == ChatChannel.Guild && await Audience.GuildIdOfAsync(sender.CharacterId) is { } guildId)
        {
            guildBacklog.Add(guildId, packet.ChatHeader, packet.Msg, channel);
            await cluster.ShareGuildChatAsync(guildId, packet.ChatHeader, packet.Msg, channel);
        }

        log.LogInformation("chat[{Channel}] {Name}: {Msg} -> {Count}", channel, sender.Name, packet.Msg, delivered);

        return delivered;
    }

    // ---- whisper -------------------------------------------------------------------------------------------

    /// <summary>The social card (guild plate, profile) of a whisper partner.</summary>
    public Task<SocialCard> CardAsync(long characterId) => cards.ForAsync(characterId);

    /// <summary>Persist and deliver a whisper. Returns 0 or a PacketError.</summary>
    public async Task<int> WhisperAsync(Character from, Character to, string message, int shareType = 0)
    {
        if (from.Id == to.Id)
        {
            return (int)PacketError.ChattingNotExistWhisperUser;
        }

        if (from.MutedUntil is { } mutedUntil && mutedUntil > DateTime.UtcNow)
        {
            return (int)PacketError.CommonCanNotUseContents;
        }

        if (await IsBlockedAsync(from.Id, to.Id))
        {
            return (int)PacketError.ChattingWhisperFailTargetIsBlockUser;
        }

        var blockedByTarget = await IsBlockedAsync(to.Id, from.Id);

        var line = new WhisperMessage
        {
            SenderId = from.Id,
            ReceiverId = to.Id,
            Message = Clip(message),
            HiddenForReceiver = blockedByTarget,
        };
        Whispers.Add(line);
        await db.SaveChangesAsync();

        var packet = new GAME_CLIENT_CHATMSG
        {
            ChatHeader = Header(from, shareType, card: await cards.ForAsync(from.Id)),
            Msg = line.Message,
            Type = ChatChannel.Whisper,
            TargetUid = (ulong)to.Id,
        };
        await presence.SendAsync(from.Id, PacketType.GameClientChatmsg, packet);

        if (!blockedByTarget)
        {
            await presence.SendAsync(to.Id, PacketType.GameClientChatmsg, packet);
        }

        log.LogInformation("whisper {From} -> {To}: {Msg}", from.Name, to.Name, line.Message);

        return 0;
    }

    /// <summary>Whisper partners of a character, most recent conversation first.</summary>
    public async Task<List<(long PartnerId, DateTime Last)>> PartnersAsync(long characterId)
    {
        var lines = await Whispers.AsNoTracking()
            .Where(m => (m.SenderId == characterId && !m.HiddenForSender)
                || (m.ReceiverId == characterId && !m.HiddenForReceiver))
            .Select(m => new { m.SenderId, m.ReceiverId, m.SentAt })
            .ToListAsync();

        return lines
            .GroupBy(line => line.SenderId == characterId ? line.ReceiverId : line.SenderId)
            .Select(conversation => (PartnerId: conversation.Key, Last: conversation.Max(line => line.SentAt)))
            .OrderByDescending(partner => partner.Last)
            .ToList();
    }

    public async Task<List<WhisperMessage>> HistoryAsync(long characterId, long partnerId, DateTime? since = null)
    {
        var query = Whispers.AsNoTracking().Where(m =>
            (m.SenderId == characterId && m.ReceiverId == partnerId && !m.HiddenForSender)
            || (m.SenderId == partnerId && m.ReceiverId == characterId && !m.HiddenForReceiver));

        if (since is { } sinceTime)
        {
            query = query.Where(m => m.SentAt > sinceTime);
        }

        var latest = await query
            .OrderByDescending(m => m.SentAt)
            .Take(WhisperHistory)
            .ToListAsync();
        latest.Reverse();

        return latest;
    }

    /// <summary>Hide a whole conversation from one side's whisper list. Returns the number of lines hidden.</summary>
    public async Task<int> DeleteConversationAsync(long characterId, long partnerId)
    {
        var lines = await Whispers
            .Where(m => (m.SenderId == characterId && m.ReceiverId == partnerId)
                || (m.SenderId == partnerId && m.ReceiverId == characterId))
            .ToListAsync();

        foreach (var line in lines)
        {
            if (line.SenderId == characterId)
            {
                line.HiddenForSender = true;
            }
            else
            {
                line.HiddenForReceiver = true;
            }
        }

        // A line hidden from both sides is no longer visible to anyone.
        Whispers.RemoveRange(lines.Where(line => line.HiddenForSender && line.HiddenForReceiver));
        await db.SaveChangesAsync();

        return lines.Count;
    }

    // ---- block list ----------------------------------------------------------------------------------------

    /// <summary>The operator muted the character and the mute still runs.</summary>
    public Task<bool> IsMutedAsync(long characterId)
    {
        var now = DateTime.UtcNow;

        return db.Characters.AnyAsync(character => character.Id == characterId && character.MutedUntil > now);
    }

    public Task<bool> IsBlockedAsync(long characterId, long otherId) =>
        Blocks.AnyAsync(block => block.CharacterId == characterId && block.BlockedId == otherId);

    public async Task<HashSet<long>> BlockersOfAsync(long senderId)
    {
        var blockers = await Blocks.AsNoTracking()
            .Where(block => block.BlockedId == senderId)
            .Select(block => block.CharacterId)
            .ToListAsync();

        return blockers.ToHashSet();
    }

    public Task<List<ChatBlock>> BlockListAsync(long characterId) =>
        Blocks.AsNoTracking()
            .Where(block => block.CharacterId == characterId)
            .OrderBy(block => block.CreatedAt)
            .ToListAsync();

    public async Task<(int Result, Character? Target)> AddBlockAsync(long characterId, string name)
    {
        var target = await presence.ByNameAsync(name);
        if (target is null)
        {
            return ((int)PacketError.BlockFailNotExistUser, null);
        }

        if (target.Id == characterId)
        {
            return ((int)PacketError.BlockFailNotMyself, target);
        }

        if (await IsBlockedAsync(characterId, target.Id))
        {
            return ((int)PacketError.BlockFailAlreadyExistUser, target);
        }

        if (await Blocks.CountAsync(block => block.CharacterId == characterId) >= MaxBlocks)
        {
            return ((int)PacketError.BlockFailListFull, target);
        }

        Blocks.Add(new ChatBlock { CharacterId = characterId, BlockedId = target.Id });
        await db.SaveChangesAsync();

        return (0, target);
    }

    public async Task<int> CancelBlockAsync(long characterId, long blockedId)
    {
        var block = await Blocks.FirstOrDefaultAsync(b => b.CharacterId == characterId && b.BlockedId == blockedId);
        if (block is null)
        {
            return (int)PacketError.BlockCancelNotExistList;
        }

        Blocks.Remove(block);
        await db.SaveChangesAsync();

        return 0;
    }
}
