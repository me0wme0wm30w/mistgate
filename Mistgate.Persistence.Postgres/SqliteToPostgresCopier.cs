using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Mistgate.Persistence.Postgres;

/// <summary>
/// One-shot move of an existing SQLite save (mistgate.db) into an empty PostgreSQL database, table by table, driven by the
/// GameDbContext relational model (so every table / column of the current schema is covered, nothing hand-listed).
/// <list type="number">
/// <item>The SQLite file is copied to a temp file (with its -wal) and brought to the latest SQLite migration; the
/// original is never written.</item>
/// <item>The PostgreSQL database is migrated and must hold no game rows yet.</item>
/// <item>Rows are inserted parent tables first (foreign keys) in one transaction, keeping their ids; identity sequences
/// are then moved past the copied ids.</item>
/// </list>
/// </summary>
public sealed class SqliteToPostgresCopier(GameDbContext target, ILogger log)
{
    private const int MaxParameters = 30000;
    private const int MaxRowsPerInsert = 1000;

    private const string IdentityColumnsQuery =
        "SELECT table_name, column_name FROM information_schema.columns "
        + "WHERE table_schema = current_schema() AND is_identity = 'YES'";

    public async Task CopyAsync(string sqlitePath)
    {
        if (!File.Exists(sqlitePath))
        {
            throw new FileNotFoundException($"SQLite database not found: {sqlitePath}");
        }

        var workCopy = Path.Combine(Path.GetTempPath(), $"mistgate-import-{Guid.NewGuid():N}.db");
        try
        {
            File.Copy(sqlitePath, workCopy);
            if (File.Exists(sqlitePath + "-wal"))
            {
                File.Copy(sqlitePath + "-wal", workCopy + "-wal");
            }

            var sourceOptions = new DbContextOptionsBuilder<GameDbContext>()
                .UseSqlite($"Data Source={workCopy};Pooling=False")
                .Options;
            await using var source = new GameDbContext(sourceOptions);

            await source.Database.MigrateAsync();
            await target.Database.MigrateAsync();

            await CopyTablesAsync((SqliteConnection)source.Database.GetDbConnection());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            DeleteWorkFiles(workCopy);
        }
    }

    private static void DeleteWorkFiles(string workCopy)
    {
        foreach (var file in new[] { workCopy, workCopy + "-wal", workCopy + "-shm" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    private async Task CopyTablesAsync(SqliteConnection source)
    {
        var tables = TableOrder.ParentsFirst(target.Model.GetRelationalModel().Tables.ToList());
        var postgres = (NpgsqlConnection)target.Database.GetDbConnection();

        await source.OpenAsync();
        await postgres.OpenAsync();
        await EnsureEmptyAsync(postgres, tables);

        await using var transaction = await postgres.BeginTransactionAsync();
        long total = 0;

        foreach (var table in tables)
        {
            var rows = await CopyTableAsync(source, postgres, transaction, table);
            if (rows > 0)
            {
                log.LogInformation("import: {Table} {Rows} rows", table.Name, rows);
            }

            total += rows;
        }

        await ResetIdentitiesAsync(postgres, transaction);
        await transaction.CommitAsync();

        log.LogInformation("import: {Tables} tables, {Rows} rows copied", tables.Count, total);
    }

    private static async Task EnsureEmptyAsync(NpgsqlConnection postgres, List<ITable> tables)
    {
        foreach (var table in tables)
        {
            if (await CountAsync(postgres, $"SELECT COUNT(*) FROM {Quote(table.Name)}") > 0)
            {
                throw new InvalidOperationException(
                    $"target table {table.Name} is not empty: import into a fresh PostgreSQL database");
            }
        }
    }

    private static async Task<long> CopyTableAsync(
        SqliteConnection source,
        NpgsqlConnection postgres,
        NpgsqlTransaction transaction,
        ITable table)
    {
        var columns = table.Columns.ToList();
        var types = columns.Select(c => Nullable.GetUnderlyingType(c.ProviderClrType) ?? c.ProviderClrType).ToArray();
        var columnList = string.Join(", ", columns.Select(c => Quote(c.Name)));

        await using var select = source.CreateCommand();
        select.CommandText = $"SELECT {columnList} FROM {Quote(table.Name)}";
        await using var reader = await select.ExecuteReaderAsync();

        var rowsPerInsert = Math.Max(1, Math.Min(MaxRowsPerInsert, MaxParameters / columns.Count));
        var batch = new List<object[]>(rowsPerInsert);
        long copied = 0;

        while (await reader.ReadAsync())
        {
            var row = new object[columns.Count];
            for (var i = 0; i < row.Length; i++)
            {
                row[i] = SqliteValues.Read(reader, i, types[i]);
            }

            batch.Add(row);
            if (batch.Count == rowsPerInsert)
            {
                copied += await InsertAsync(postgres, transaction, table.Name, columnList, batch);
            }
        }

        return copied + await InsertAsync(postgres, transaction, table.Name, columnList, batch);
    }

    /// <summary>Inserts the batch as one multi-row INSERT and clears it.</summary>
    private static async Task<int> InsertAsync(
        NpgsqlConnection postgres,
        NpgsqlTransaction transaction,
        string table,
        string columns,
        List<object[]> rows)
    {
        if (rows.Count == 0)
        {
            return 0;
        }

        await using var command = new NpgsqlCommand { Connection = postgres, Transaction = transaction };
        var values = new List<string>(rows.Count);

        foreach (var row in rows)
        {
            var names = new string[row.Length];
            for (var i = 0; i < row.Length; i++)
            {
                names[i] = $"@p{command.Parameters.Count}";
                command.Parameters.Add(new NpgsqlParameter(names[i], row[i]));
            }

            values.Add($"({string.Join(", ", names)})");
        }

        command.CommandText = $"INSERT INTO {Quote(table)} ({columns}) VALUES {string.Join(", ", values)}";
        var inserted = await command.ExecuteNonQueryAsync();
        rows.Clear();

        return inserted;
    }

    /// <summary>
    /// Identity columns continue after the highest copied id (otherwise the next insert collides with a copied row).
    /// </summary>
    private static async Task ResetIdentitiesAsync(NpgsqlConnection postgres, NpgsqlTransaction transaction)
    {
        var identities = await IdentityColumnsAsync(postgres, transaction);

        foreach (var (table, column) in identities)
        {
            var sequence = $"pg_get_serial_sequence('{Quote(table).Replace("'", "''")}', '{column.Replace("'", "''")}')";
            var sql = $"SELECT setval({sequence}, MAX({Quote(column)})) "
                + $"FROM {Quote(table)} HAVING MAX({Quote(column)}) IS NOT NULL";

            await using var setValue = new NpgsqlCommand(sql, postgres, transaction);
            await setValue.ExecuteNonQueryAsync();
        }
    }

    private static async Task<List<(string Table, string Column)>> IdentityColumnsAsync(
        NpgsqlConnection postgres,
        NpgsqlTransaction transaction)
    {
        var identities = new List<(string Table, string Column)>();

        await using var command = new NpgsqlCommand(IdentityColumnsQuery, postgres, transaction);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            identities.Add((reader.GetString(0), reader.GetString(1)));
        }

        return identities;
    }

    private static async Task<long> CountAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static string Quote(string name) => $"\"{name.Replace("\"", "\"\"")}\"";
}
