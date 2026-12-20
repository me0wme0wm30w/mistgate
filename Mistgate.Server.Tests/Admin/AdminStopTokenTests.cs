using Mistgate.Admin.Security;
using Mistgate.Config;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>The stop token file is readable by the account running the server only, new or found from an older run.</summary>
public sealed class AdminStopTokenTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mistgate-test-{Guid.NewGuid():N}.stop-token");

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void A_new_token_file_is_owner_only()
    {
        TokenAt(_path).Ensure();

        OwnerOnlyAssert.Holds(_path);
    }

    [Fact]
    public void An_existing_token_file_is_tightened_and_kept()
    {
        var token = new string('a', 64);
        File.WriteAllText(_path, token);

        var stopToken = TokenAt(_path);
        stopToken.Ensure();

        OwnerOnlyAssert.Holds(_path);
        Assert.True(stopToken.Matches(token));
    }

    [Fact]
    public void A_token_that_could_not_be_loaded_is_loaded_again_later()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"mistgate-test-{Guid.NewGuid():N}");
        var path = Path.Combine(folder, AdminStopToken.FileName);
        var stopToken = TokenAt(path);

        Assert.ThrowsAny<IOException>(stopToken.Ensure);
        Directory.CreateDirectory(folder);

        try
        {
            stopToken.Ensure();
            Assert.True(stopToken.Matches(File.ReadAllText(path)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static AdminStopToken TokenAt(string path) => new(new ServerConfig { Admin = { StopTokenPath = path } });
}
