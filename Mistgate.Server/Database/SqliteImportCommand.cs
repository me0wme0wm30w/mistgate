using Mistgate.Config;
using Mistgate.Persistence;
using Mistgate.Persistence.Postgres;

namespace Mistgate.Server.Database;

/// <summary>
/// <c>Mistgate.Server copy-sqlite-to-postgres &lt;mistgate.db&gt; [--Mistgate:Key=value ...]</c>: copies an existing SQLite save
/// into
/// the configured (empty) PostgreSQL database, then exits. Configuration is read like the server does
/// (appsettings.json,
/// environment variables such as Mistgate__ConnectionString, command line), and Mistgate:DatabaseProvider must be Postgres.
/// The SQLite file is only read (see <see cref="SqliteToPostgresCopier"/>); stop the server that uses it first.
/// </summary>
public static class SqliteImportCommand
{
    public const string Name = "copy-sqlite-to-postgres";

    private const int Succeeded = 0;
    private const int Failed = 1;
    private const int UsageError = 2;

    public static async Task<int> RunAsync(string[] args)
    {
        using var logs = CreateLoggerFactory();
        var log = logs.CreateLogger("Mistgate");

        if (args.Length == 0 || args[0].StartsWith('-'))
        {
            log.LogError("usage: Mistgate.Server {Command} <path to mistgate.db> [--Mistgate:ConnectionString=...]", Name);
            return UsageError;
        }

        var config = ReadConfig(args[1..]);
        if (config.DatabaseProvider != DatabaseProvider.Postgres)
        {
            log.LogError("{Command}: Mistgate:DatabaseProvider must be Postgres (target database)", Name);
            return UsageError;
        }

        try
        {
            var options = PostgresDatabase.Options(PostgresDatabase.ConnectionString(config));
            await using var target = new GameDbContext(options);
            await new SqliteToPostgresCopier(target, log).CopyAsync(Path.GetFullPath(args[0]));

            return Succeeded;
        }
        catch (Exception exception)
        {
            log.LogError(exception, "{Command} failed; nothing was committed to PostgreSQL", Name);
            return Failed;
        }
    }

    private static ILoggerFactory CreateLoggerFactory()
    {
        return LoggerFactory.Create(logging => logging
            .AddSimpleConsole(options =>
            {
                options.SingleLine = true;
                options.TimestampFormat = "HH:mm:ss.fff ";
            })
            .AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning));
    }

    private static ServerConfig ReadConfig(string[] overrides)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .AddCommandLine(overrides)
            .Build();

        return config.GetSection("Mistgate").Get<ServerConfig>() ?? new ServerConfig();
    }
}
