using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Cluster;
using Mistgate.Net;

namespace Mistgate.Game.Cluster;

/// <summary>
/// Cluster-wide "account already logged in": the Gateway connection an account authenticated on last is recorded in the
/// shared store (<see cref="AccountSession"/>, refreshed by the heartbeat); a new authentication on any node closes the
/// previous connection on whichever node holds it (a <see cref="SessionKick"/> for a remote one). A single node records
/// nothing in the store but still closes the account's previous connection on this node.
/// Restart: transient; rebuilt as accounts authenticate again.
/// </summary>
public sealed class AccountSessionRegistry(
    ClusterTopologyRegistry topology,
    IClusterStore store,
    IClusterBus bus,
    ILogger<AccountSessionRegistry> log)
{
    /// <summary>Account -> its Gateway connection on this node.</summary>
    private readonly ConcurrentDictionary<long, Session> _local = new();

    /// <summary>The connection of an account on this node (null = none).</summary>
    public Session? Local(long accountId) => _local.GetValueOrDefault(accountId);

    /// <summary>
    /// <paramref name="session"/> authenticated its account (Gateway auth / trans-server auth): it becomes the
    /// account's only connection.
    /// </summary>
    public async Task ClaimAsync(Session session)
    {
        if (session.AccountId is not { } accountId)
        {
            return;
        }

        var key = ClusterKeys.Account(accountId);
        if (topology.Clustered)
        {
            var previous = ClusterCodec.Decode<AccountSession>(await store.GetAsync(key));
            if (previous is not null && !IsSession(previous, session))
            {
                await ClosePreviousAsync(accountId, previous);
            }
        }

        if (_local.TryGetValue(accountId, out var older) && older != session)
        {
            Close(accountId, older.Id);
        }

        if (_local.GetValueOrDefault(accountId) != session)
        {
            _local[accountId] = session;
            session.Closed += OnSessionClosed;
        }

        if (topology.Clustered)
        {
            await store.SetAsync(key, Value(session.Id), topology.EntryTtl);
        }
    }

    /// <summary>
    /// A kick from another node (or this one): close the account's connection if it is still
    /// <paramref name="sessionId"/>.
    /// </summary>
    public bool Close(long accountId, long sessionId)
    {
        if (!_local.TryGetValue(accountId, out var session) || session.Id != sessionId)
        {
            return false;
        }

        _local.TryRemove(new KeyValuePair<long, Session>(accountId, session));
        session.Close();

        return true;
    }

    /// <summary>A <see cref="SessionKick"/> arrived on this node's kick channel.</summary>
    public Task OnKickAsync(SessionKick kick)
    {
        Close(kick.AccountId, kick.SessionId);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Operator kick in a cluster: close the account's connection on whichever node holds it. False when the account
    /// has no recorded connection (or on a single node, which records nothing).
    /// </summary>
    public async Task<bool> KickAsync(long accountId)
    {
        if (!topology.Clustered)
        {
            return false;
        }

        var recorded = ClusterCodec.Decode<AccountSession>(await store.GetAsync(ClusterKeys.Account(accountId)));
        if (recorded is null)
        {
            return false;
        }

        if (recorded.NodeId == topology.NodeId)
        {
            return Close(accountId, recorded.SessionId);
        }

        var kick = new SessionKick(topology.NodeId, accountId, recorded.SessionId);
        await bus.PublishAsync(ClusterKeys.NodeKicks(recorded.NodeId), kick);

        return true;
    }

    /// <summary>Heartbeat: renew the account entries of this node's connections.</summary>
    public async Task RefreshAsync()
    {
        if (!topology.Clustered)
        {
            return;
        }

        foreach (var (accountId, session) in _local.ToList())
        {
            try
            {
                await store.SetAsync(ClusterKeys.Account(accountId), Value(session.Id), topology.EntryTtl);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "cluster: account session refresh of {Account} failed", accountId);
            }
        }
    }

    private bool IsSession(AccountSession recorded, Session session)
    {
        return recorded.NodeId == topology.NodeId && recorded.SessionId == session.Id;
    }

    private async Task ClosePreviousAsync(long accountId, AccountSession previous)
    {
        log.LogInformation("cluster: account {Account} logged in again on {Node}: closing session {Session} on {Old}",
            accountId, topology.NodeId, previous.SessionId, previous.NodeId);

        if (previous.NodeId == topology.NodeId)
        {
            Close(accountId, previous.SessionId);
            return;
        }

        var kick = new SessionKick(topology.NodeId, accountId, previous.SessionId);
        await bus.PublishAsync(ClusterKeys.NodeKicks(previous.NodeId), kick);
    }

    private string Value(long sessionId) => ClusterCodec.Encode(new AccountSession(topology.NodeId, sessionId));

    /// <summary>Session.Closed is an event, so this must be async void: every exception is caught here.</summary>
    private async void OnSessionClosed(Session session)
    {
        try
        {
            session.Closed -= OnSessionClosed;
            if (session.AccountId is not { } accountId)
            {
                return;
            }

            _local.TryRemove(new KeyValuePair<long, Session>(accountId, session));
            await store.ReleaseIfMatchAsync(ClusterKeys.Account(accountId), Value(session.Id));
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "cluster: releasing the account of session {Session} failed", session.Id);
        }
    }
}
