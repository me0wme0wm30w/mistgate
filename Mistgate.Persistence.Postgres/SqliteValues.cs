using Microsoft.Data.Sqlite;

namespace Mistgate.Persistence.Postgres;

/// <summary>
/// Reads a SQLite column as the CLR type EF Core stores it as (SQLite keeps dates as text, booleans as integers...).
/// </summary>
public static class SqliteValues
{
    public static object Read(SqliteDataReader reader, int ordinal, Type type)
    {
        if (reader.IsDBNull(ordinal))
        {
            return DBNull.Value;
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Boolean => reader.GetBoolean(ordinal),
            TypeCode.Byte => reader.GetByte(ordinal),
            TypeCode.Int16 => reader.GetInt16(ordinal),
            TypeCode.Int32 => reader.GetInt32(ordinal),
            TypeCode.Int64 => reader.GetInt64(ordinal),
            TypeCode.Single => reader.GetFloat(ordinal),
            TypeCode.Double => reader.GetDouble(ordinal),
            TypeCode.Decimal => reader.GetDecimal(ordinal),
            TypeCode.String => reader.GetString(ordinal),
            TypeCode.DateTime => reader.GetDateTime(ordinal),
            _ when type == typeof(Guid) => reader.GetGuid(ordinal),
            _ when type == typeof(DateTimeOffset) => reader.GetDateTimeOffset(ordinal),
            _ when type == typeof(TimeSpan) => reader.GetTimeSpan(ordinal),
            _ => reader.GetValue(ordinal),
        };
    }
}
