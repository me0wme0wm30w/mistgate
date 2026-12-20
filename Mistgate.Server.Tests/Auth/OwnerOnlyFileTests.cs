using Mistgate.Game.Auth;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>Replacing an owner-only file never leaves it missing: the new content is moved into place.</summary>
public sealed class OwnerOnlyFileTests : IDisposable
{
    private const int Replacements = 300;

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mistgate-test-{Guid.NewGuid():N}.secret");

    public void Dispose() => File.Delete(_path);

    [Fact]
    public async Task A_reader_never_finds_the_file_missing_while_it_is_replaced()
    {
        OwnerOnlyFile.Write(_path, "first");
        using var stop = new CancellationTokenSource();
        var reader = Task.Run(() => CountMissingReads(stop.Token));

        for (var replacement = 0; replacement < Replacements; replacement++)
        {
            OwnerOnlyFile.Write(_path, $"content {replacement}");
        }

        await stop.CancelAsync();

        Assert.Equal(0, await reader);
        Assert.Equal($"content {Replacements - 1}", File.ReadAllText(_path));
        OwnerOnlyAssert.Holds(_path);
    }

    [Fact]
    public void A_failed_write_reports_its_own_error()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mistgate-missing-{Guid.NewGuid():N}", "auth.secret");

        var error = Assert.ThrowsAny<IOException>(() => OwnerOnlyFile.Write(path, "content"));

        Assert.Contains(nameof(OwnerOnlyFile) + ".CreateNew", error.StackTrace);
    }

    private int CountMissingReads(CancellationToken stop)
    {
        var missing = 0;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                // Like the server's own reads of a secret, the reader lets the file be replaced while it is open.
                using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                stream.ReadByte();
            }
            catch (FileNotFoundException)
            {
                missing++;
            }
            catch (IOException)
            {
                // A replacement in progress may hold the file for a moment; it is still there.
            }
            catch (UnauthorizedAccessException)
            {
                // Likewise while the replaced file is being removed.
            }
        }

        return missing;
    }
}
