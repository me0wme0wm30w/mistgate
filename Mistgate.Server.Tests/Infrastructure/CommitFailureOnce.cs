using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// Fails the first commit of a context the way PostgreSQL reports a lost serializable race at COMMIT: the transaction
/// is over (rolled back by the database) and a <see cref="SerializationFailure"/> is thrown.
/// </summary>
public sealed class CommitFailureOnce : DbTransactionInterceptor
{
    private int _failed;

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _failed, 1) == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new SerializationFailure();
        }

        return result;
    }
}
