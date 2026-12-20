using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Chatting;

/// <summary>
/// Server notices (CHATTING_CLIENT_NOTIFY_NOTICE): the banner every online player sees, shown from now for a duration.
/// Used by the graceful stop (this node's players) and by operator announcements (every node of a cluster).
/// </summary>
public sealed class ServerNoticeRegistry(WorldService world)
{
    /// <summary>The notice type the client shows as the scrolling banner; it ignores notices of any other type.</summary>
    private const int BannerType = 1;

    /// <summary>Banner colours as RRGGBBAA, the form the game's own coloured texts use.</summary>
    private const string FontColor = "FFFFFFFF";
    private const string BackgroundColor = "000000B4";

    public static CHATTING_CLIENT_NOTIFY_NOTICE Build(string text, DateTimeOffset start, TimeSpan duration) => new()
    {
        Message = text,
        NotifyType = BannerType,
        FontColor = FontColor,
        BgColor = BackgroundColor,
        NotifyStartTime = (ulong)start.ToUnixTimeSeconds(),
        NotifyEndTime = (ulong)(start + duration).ToUnixTimeSeconds(),
    };

    /// <summary>Show the notice to the players of this node. Returns how many received it.</summary>
    public async Task<int> SendLocalAsync(string text, TimeSpan duration)
    {
        var notice = Build(text, DateTimeOffset.UtcNow, duration);
        var players = world.Online.ToList();

        foreach (var player in players)
        {
            await player.SendToAsync(PacketType.ChattingClientNotifyNotice, notice);
        }

        return players.Count;
    }

    /// <summary>
    /// Show the notice to every online player: this node's directly, the other nodes' over the cluster bus. Returns how
    /// many players of this node received it.
    /// </summary>
    public async Task<int> SendEverywhereAsync(string text, TimeSpan duration)
    {
        var local = await SendLocalAsync(text, duration);
        var notice = Build(text, DateTimeOffset.UtcNow, duration);

        await world.Delivery.BroadcastAsync(0, PacketType.ChattingClientNotifyNotice, notice.ToByteArray());

        return local;
    }
}
