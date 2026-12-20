using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Game.Chatting;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Runtime;

/// <summary>
/// The graceful stop of the server. Once <see cref="Begin"/> is called the server is draining: new logins are refused
/// (AUTH_ERROR_SERVER_CHECKING), as are new dungeon, Dead Valley and battlefield entries, and everyone online gets the
/// operator's notice (CHATTING_CLIENT_NOTIFY_NOTICE). The host then waits for players to leave
/// (<see cref="WaitForPlayersAsync"/>), saves the runtime state and finally saves and disconnects whoever is still
/// online (<see cref="DisconnectAllAsync"/>).
/// </summary>
public sealed class ServerDrainRegistry(
    WorldService world,
    ServerNoticeRegistry notices,
    ServerConfig config,
    ILogger<ServerDrainRegistry> log)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private int _draining;

    public bool Draining => Volatile.Read(ref _draining) == 1;

    /// <summary>The answer to a new login while draining (0 = let it in).</summary>
    public int LoginRefusal => Draining ? (int)PacketError.AuthErrorServerChecking : 0;

    /// <summary>The answer to a new dungeon / battle entry while draining (0 = let it in).</summary>
    public int EntryRefusal => Draining ? (int)PacketError.CommonCanNotUseContents : 0;

    public TimeSpan Grace => TimeSpan.FromSeconds(Math.Max(0, config.RuntimeState.DrainGraceSeconds));

    /// <summary>Start draining (idempotent) and tell everyone online. False when it was already draining.</summary>
    public async Task<bool> BeginAsync()
    {
        if (Interlocked.Exchange(ref _draining, 1) == 1)
        {
            return false;
        }

        log.LogInformation("drain: refusing new logins and entries, {Count} players online", world.Online.Count());
        await NotifyAsync();

        return true;
    }

    /// <summary>Wait until nobody is online any more, at most <paramref name="grace"/>. True when everyone left.</summary>
    public async Task<bool> WaitForPlayersAsync(TimeSpan grace, CancellationToken cancellation)
    {
        var deadline = DateTime.UtcNow + grace;

        while (world.Online.Any() && DateTime.UtcNow < deadline && !cancellation.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(PollInterval, cancellation);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        return !world.Online.Any();
    }

    /// <summary>Save every player still online as a logout does, then close its connection. Returns how many.</summary>
    public async Task<int> DisconnectAllAsync()
    {
        var players = world.Online.ToList();

        foreach (var player in players)
        {
            try
            {
                await world.LeaveAsync(player, reason: 0);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "drain: saving {Name} failed", player.Name);
            }

            player.Session.Close();
        }

        return players.Count;
    }

    private async Task NotifyAsync()
    {
        var text = config.RuntimeState.DrainNotice;
        if (!string.IsNullOrWhiteSpace(text))
        {
            await notices.SendLocalAsync(text, Grace);
        }
    }
}
