using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>Fails the first SaveChanges of a context with a <see cref="SerializationFailure"/>, as a lost race would.</summary>
public sealed class SerializationFailureOnce(string sqlState = SerializationFailure.Serialization) : SaveChangesInterceptor
{
    private int _failed;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        return Interlocked.Exchange(ref _failed, 1) == 0
            ? throw new SerializationFailure(sqlState)
            : ValueTask.FromResult(result);
    }
}
