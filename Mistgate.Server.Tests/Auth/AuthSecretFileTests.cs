using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Game.Auth;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>The auth secret next to the database is readable by the account running the server only.</summary>
public sealed class AuthSecretFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"mistgate-test-{Guid.NewGuid():N}");

    public AuthSecretFileTests() => Directory.CreateDirectory(_folder);

    private string SecretPath => Path.Combine(_folder, "auth.secret");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_new_secret_is_owner_only()
    {
        _ = Tickets();

        Assert.Equal(32, File.ReadAllBytes(SecretPath).Length);
        OwnerOnlyAssert.Holds(SecretPath);
    }

    [Fact]
    public async Task An_existing_secret_is_tightened_and_kept()
    {
        var secret = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        await File.WriteAllBytesAsync(SecretPath, secret);

        var key = await Tickets().IssueAsync(5, 6, 1);

        Assert.Equal(secret, await File.ReadAllBytesAsync(SecretPath));
        Assert.True(Tickets().Verify(key, 5, 6, 1, TimeSpan.FromMinutes(1)));
        OwnerOnlyAssert.Holds(SecretPath);
    }

    private AuthTickets Tickets()
    {
        var config = new ServerConfig { ConnectionString = $"Data Source={Path.Combine(_folder, "game.db")}" };

        return new AuthTickets(config, new InProcessCluster());
    }
}
