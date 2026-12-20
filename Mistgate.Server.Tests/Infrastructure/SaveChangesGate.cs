using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// A save interceptor every context of a <see cref="TestServer"/> carries. A test arms it with a
/// <see cref="SaveChangesPause"/>; the next SaveChanges of any context is then held by that pause.
/// </summary>
public sealed class SaveChangesGate : SaveChangesInterceptor
{
    private SaveChangesPause? _armed;

    public void Arm(SaveChangesPause pause) => Interlocked.Exchange(ref _armed, pause);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var pause = Interlocked.Exchange(ref _armed, null);

        return pause is null
            ? ValueTask.FromResult(result)
            : pause.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
