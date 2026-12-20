using System.Security.Cryptography;
using Mistgate.Config;

namespace Mistgate.Admin.Security;

/// <summary>
/// The one-time token that creates the first owner account while no admin account exists: Mistgate:Admin:SetupToken, or a
/// random one generated at boot (written to the log by <see cref="AdminBootstrapHost"/>). Used up by the first setup.
/// </summary>
public sealed class AdminSetupToken(ServerConfig config)
{
    private const int TokenBytes = 24;

    private string? _token = config.Admin.SetupToken is { Length: > 0 } configured
        ? configured
        : Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes)).ToLowerInvariant();

    /// <summary>The token while it can still be used (null once used).</summary>
    public string? Current => Volatile.Read(ref _token);

    /// <summary>The configured token is used instead of a generated one (then it is not written to the log).</summary>
    public bool Configured => config.Admin.SetupToken.Length > 0;

    public bool Matches(string? candidate) => Current is { } token && TokenComparer.Same(token, candidate);

    public void Consume() => Volatile.Write(ref _token, null);
}
