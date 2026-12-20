using System.Data.Common;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// What a database reports when a transaction lost a race: a serialization failure (SQLSTATE 40001) or a deadlock
/// (40P01).
/// </summary>
public sealed class SerializationFailure(string sqlState = SerializationFailure.Serialization)
    : DbException("could not serialize access due to concurrent update")
{
    public const string Serialization = "40001";

    public const string Deadlock = "40P01";

    public override string SqlState => sqlState;
}
