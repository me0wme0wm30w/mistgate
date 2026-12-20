using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Game.Cluster;

namespace Mistgate.Game.Auth;

/// <summary>
/// Keys handed to the client when it is redirected (Front -> Gateway on world select, Lobby -> Game on character
/// select).
/// <para>
/// A key is 16 bytes as 32 hex chars: the issue time (unix seconds, 4 bytes) + the first 12 bytes of
/// HMAC-SHA256(secret, "mistgate-ticket|account|character|world|issued"). The secret is 32 random bytes kept in
/// <c>auth.secret</c> next to the database (or at ServerConfig.AuthSecretPath; a generated one is owner-only:
/// <see cref="OwnerOnlyFile"/>), so keys stay verifiable across server restarts while remaining unguessable (96-bit MAC)
/// and bound to the account + character + world they were issued for.
/// </para>
/// Two uses: <see cref="RedeemAsync"/> (one-shot, 5 min: game auth on the next socket) and <see cref="Verify"/>
/// (stateless: a reconnect request re-sends the character-select key after a disconnect). Outstanding one-shot keys
/// live in the cluster store (Cluster.IClusterStore, with a TTL): process memory on a single node, Redis in a cluster,
/// so a key issued by the Front of one node is redeemed by the Gateway of another.
/// </summary>
public sealed class AuthTickets
{
    private const int IssuedBytes = 4;
    private const int MacBytes = 12;
    private const int KeyBytes = IssuedBytes + MacBytes;
    private const int SecretBytes = 32;

    /// <summary>Clock skew tolerated for keys issued "in the future" by another node.</summary>
    private const int MaxClockSkewSeconds = 60;

    private const string SecretFileName = "auth.secret";

    /// <summary>How long a key handed out on a redirect may be presented.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly IClusterStore _store;
    private readonly byte[] _secret;

    public AuthTickets(ServerConfig config, IClusterStore store)
    {
        _store = store;
        _secret = string.IsNullOrEmpty(config.AuthSecretPath)
            ? LoadSecret(DefaultSecretPath(config))
            : ReadSecret(config.AuthSecretPath);
    }

    public async Task<string> IssueAsync(long accountId, long? characterId = null, int worldId = 0)
    {
        var now = DateTime.UtcNow;
        var issued = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var key = new byte[KeyBytes];
        BinaryPrimitives.WriteUInt32BigEndian(key, issued);
        Mac(accountId, characterId ?? 0, worldId, issued).AsSpan(0, MacBytes).CopyTo(key.AsSpan(IssuedBytes));
        var hex = Convert.ToHexString(key);

        var ticket = new AuthTicket(accountId, characterId, now + Lifetime, worldId, issued);
        await _store.SetAsync(ClusterKeys.Ticket(hex), ClusterCodec.Encode(ticket), Lifetime);

        return hex;
    }

    /// <summary>One-shot redemption of a key issued (by any node of the cluster) within its lifetime.</summary>
    public async Task<AuthTicket?> RedeemAsync(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        var stored = await _store.TakeAsync(ClusterKeys.Ticket(key));
        var ticket = ClusterCodec.Decode<AuthTicket>(stored);
        if (ticket is null || ticket.ExpiresAt <= DateTime.UtcNow)
        {
            return null;
        }

        await SpendAsync(key);

        return ticket;
    }

    /// <summary>
    /// True when <paramref name="key"/> was issued (by any run of this server sharing the secret) for exactly this
    /// account/character/world, is younger than <paramref name="maxAge"/> and was issued after
    /// <paramref name="revokedAt"/> (the account's keys revoked up to then). Not consumed.
    /// </summary>
    public bool Verify(string key, long accountId, long characterId, int worldId, TimeSpan maxAge, DateTime? revokedAt = null)
    {
        if (key is null || key.Length != KeyBytes * 2)
        {
            return false;
        }

        byte[] raw;
        try
        {
            raw = Convert.FromHexString(key);
        }
        catch (FormatException)
        {
            return false;
        }

        var issued = BinaryPrimitives.ReadUInt32BigEndian(raw);
        var age = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - issued;
        if (age < -MaxClockSkewSeconds || age > maxAge.TotalSeconds)
        {
            return false;
        }

        if (revokedAt is { } revoked && issued <= UnixTime.Seconds(revoked))
        {
            return false;
        }

        var mac = Mac(accountId, characterId, worldId, issued);

        return CryptographicOperations.FixedTimeEquals(raw.AsSpan(IssuedBytes), mac.AsSpan(0, MacBytes));
    }

    /// <summary>True when <paramref name="key"/> is well-formed and younger than <see cref="Lifetime"/> (no signature check).</summary>
    public bool IsFresh(string key) =>
        IssuedAt(key) is { } issued && Math.Abs(UnixTime.Now - issued) <= Lifetime.TotalSeconds;

    /// <summary>
    /// Mark a one-shot key as used (in the cluster store, for its lifetime). False when it was used already, so a key
    /// accepted by its signature alone (its stored copy lost with an earlier run) still logs in only once.
    /// </summary>
    public Task<bool> SpendAsync(string key) => _store.SetIfAbsentAsync(ClusterKeys.SpentTicket(key), "1", Lifetime);

    /// <summary>The issue time (unix seconds) a well-formed key carries, else null.</summary>
    public static long? IssuedAt(string? key)
    {
        if (key is null || key.Length != KeyBytes * 2)
        {
            return null;
        }

        try
        {
            return BinaryPrimitives.ReadUInt32BigEndian(Convert.FromHexString(key));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private byte[] Mac(long accountId, long characterId, int worldId, uint issued)
    {
        var message = Encoding.ASCII.GetBytes($"mistgate-ticket|{accountId}|{characterId}|{worldId}|{issued}");

        return HMACSHA256.HashData(_secret, message);
    }

    /// <summary>
    /// Configured secret (ServerConfig.AuthSecretPath, e.g. a read-only Docker secret): must exist, never generated.
    /// </summary>
    private static byte[] ReadSecret(string path)
    {
        if (File.Exists(path) && File.ReadAllBytes(path) is { Length: SecretBytes } secret)
        {
            return secret;
        }

        throw new InvalidOperationException($"auth secret {path} must exist and hold exactly 32 bytes "
            + "(e.g. head -c 32 /dev/urandom > auth.secret)");
    }

    /// <summary>
    /// Where the secret is kept when ServerConfig.AuthSecretPath is empty: next to the SQLite database, or in the working
    /// directory for PostgreSQL. Other generated server files (the admin stop token) live in the same folder.
    /// </summary>
    public static string DefaultSecretPath(ServerConfig config)
    {
        if (config.DatabaseProvider != DatabaseProvider.Sqlite)
        {
            return Path.GetFullPath(SecretFileName);
        }

        var database = new SqliteConnectionStringBuilder(config.ConnectionString).DataSource;
        var directory = string.IsNullOrEmpty(database) || database == ":memory:"
            ? AppContext.BaseDirectory
            : Path.GetDirectoryName(Path.GetFullPath(database))!;

        return Path.Combine(directory, SecretFileName);
    }

    private static byte[] LoadSecret(string path)
    {
        if (File.Exists(path) && File.ReadAllBytes(path) is { Length: SecretBytes } existing)
        {
            OwnerOnlyFile.TryRestrict(path);
            return existing;
        }

        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        OwnerOnlyFile.Write(path, secret);

        return secret;
    }
}
