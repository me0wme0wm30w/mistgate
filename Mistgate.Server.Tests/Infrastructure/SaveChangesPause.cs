using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// Holds the first SaveChanges of a context before anything is written, until <see cref="Release"/> (at most
/// <paramref name="timeout"/>): another context can check and save in between.
/// </summary>
public sealed class SaveChangesPause(TimeSpan timeout) : SaveChangesInterceptor
{
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _used;

    /// <summary>Completes when the save is being held.</summary>
    public Task Reached => _reached.Task;

    public void Release() => _released.TrySetResult();

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _used, 1) == 0)
        {
            _reached.TrySetResult();
            await Task.WhenAny(_released.Task, Task.Delay(timeout, cancellationToken));
        }

        return result;
    }
}
