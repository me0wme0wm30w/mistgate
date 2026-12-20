using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// Holds the first query whose SQL matches once its rows are read, until <see cref="Release"/> (at most
/// <paramref name="timeout"/>): another context can act between that read and what the code does with it.
/// </summary>
public sealed class ReaderClosePause(Func<string, bool> matches, TimeSpan timeout) : DbCommandInterceptor
{
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _used;

    /// <summary>Completes when the matching query is being held.</summary>
    public Task Reached => _reached.Task;

    public void Release() => _released.TrySetResult();

    public override async ValueTask<InterceptionResult> DataReaderClosingAsync(
        DbCommand command,
        DataReaderClosingEventData eventData,
        InterceptionResult result)
    {
        if (matches(command.CommandText) && Interlocked.Exchange(ref _used, 1) == 0)
        {
            _reached.TrySetResult();
            await Task.WhenAny(_released.Task, Task.Delay(timeout));
        }

        return result;
    }
}
