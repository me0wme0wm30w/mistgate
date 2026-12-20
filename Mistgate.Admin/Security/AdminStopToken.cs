using System.Security.Cryptography;
using Mistgate.Config;
using Mistgate.Game.Auth;

namespace Mistgate.Admin.Security;

/// <summary>
/// The local stop token: a random value kept in a file next to the auth secret (Mistgate:Admin:StopTokenPath overrides the
/// place), readable only by the account running the server (<see cref="OwnerOnlyFile"/>; a file left by an older run
/// is tightened too). A loopback request carrying it may stop the server gracefully without signing in, so deploy
/// scripts on the same machine can replace a running server without losses.
/// </summary>
public sealed class AdminStopToken(ServerConfig config)
{
    public const string FileName = "admin.stop-token";

    private const int TokenBytes = 32;

    // A failed load (e.g. the folder is missing) is not remembered: the next use tries again.
    private readonly Lazy<string> _token = new(() => LoadOrCreate(PathOf(config)), LazyThreadSafetyMode.PublicationOnly);

    public string FilePath => PathOf(config);

    /// <summary>Make sure the token file exists (boot).</summary>
    public void Ensure() => _ = _token.Value;

    public bool Matches(string? candidate) => TokenComparer.Same(_token.Value, candidate);

    private static string PathOf(ServerConfig config)
    {
        if (config.Admin.StopTokenPath.Length > 0)
        {
            return Path.GetFullPath(config.Admin.StopTokenPath);
        }

        var folder = Path.GetDirectoryName(AuthTickets.DefaultSecretPath(config))!;

        return Path.Combine(folder, FileName);
    }

    private static string LoadOrCreate(string path)
    {
        if (File.Exists(path) && File.ReadAllText(path).Trim() is { Length: >= TokenBytes } existing)
        {
            OwnerOnlyFile.TryRestrict(path);
            return existing;
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes)).ToLowerInvariant();
        OwnerOnlyFile.Write(path, token);

        return token;
    }
}
