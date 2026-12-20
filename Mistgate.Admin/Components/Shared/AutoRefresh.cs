namespace Mistgate.Admin.Components.Shared;

/// <summary>
/// Calls a page's refresh every few seconds until the page goes away. A failed refresh keeps the data shown and the
/// next one tries again.
/// </summary>
public sealed class AutoRefresh : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task _loop = Task.CompletedTask;

    public bool Running { get; private set; }

    public void Start(TimeSpan interval, Func<Task> refresh)
    {
        if (Running)
        {
            return;
        }

        Running = true;
        _loop = LoopAsync(interval, refresh);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();

        try
        {
            await _loop;
        }
        catch (OperationCanceledException)
        {
            // Stopped with the page.
        }

        _stop.Dispose();
    }

    private async Task LoopAsync(TimeSpan interval, Func<Task> refresh)
    {
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(_stop.Token))
        {
            try
            {
                await refresh();
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Shown again at the next tick (e.g. the database was busy for a moment).
            }
        }
    }
}
