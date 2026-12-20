using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// The panel's live connections in progress (the interactive pages' connection under /admin/_blazor). A graceful stop
/// closes them once the game has drained (<see cref="PanelConnectionCloser"/>): the web server would otherwise wait for
/// an open panel tab until its shutdown timeout.
/// </summary>
public sealed class PanelConnections
{
    private readonly ConcurrentDictionary<long, HttpContext> _open = new();
    private long _nextId;

    public int Count => _open.Count;

    public long Add(HttpContext context)
    {
        var id = Interlocked.Increment(ref _nextId);
        _open[id] = context;

        return id;
    }

    public void Remove(long id) => _open.TryRemove(id, out _);

    /// <summary>Close every open connection (the tabs show their reconnect prompt).</summary>
    public int AbortAll()
    {
        var open = _open.Values.ToList();
        foreach (var context in open)
        {
            context.Abort();
        }

        return open.Count;
    }
}
