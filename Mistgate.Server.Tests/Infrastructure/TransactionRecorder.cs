using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>Records the isolation level of every transaction a context starts.</summary>
public sealed class TransactionRecorder : DbTransactionInterceptor
{
    public List<IsolationLevel> Started { get; } = [];

    public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
        DbConnection connection,
        TransactionStartingEventData eventData,
        InterceptionResult<DbTransaction> result,
        CancellationToken cancellationToken = default)
    {
        Started.Add(eventData.IsolationLevel);

        return ValueTask.FromResult(result);
    }
}
