using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Installation;

/// <summary>The staged set replaces the live one as a whole, the replaced set is kept, and an interrupted swap is rolled back.</summary>
public sealed class InstallationSwapperTests
{
    private const string Tables = InstallationLayout.TablesName;
    private const string State = InstallationLayout.StateName;

    [Fact]
    public void TheStagedSetReplacesTheLiveOneAndTheOldSetIsKept()
    {
        using var dir = new TempDirectory();
        var (layout, swapper) = Create(dir);
        dir.Write("tables/A.csv", "old");
        dir.Write(".update/staging/tables/A.csv", "new");
        dir.Write(".update/staging/update-state.json", "{}");

        swapper.Swap([Tables, State]);

        Assert.Equal("new", File.ReadAllText(Path.Combine(layout.Tables, "A.csv")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(layout.Replaced(Tables), "A.csv")));
        Assert.True(File.Exists(layout.StateFile));
        Assert.False(File.Exists(layout.Journal));
        Assert.False(swapper.RecoverInterrupted());
    }

    [Fact]
    public void AFailedSwapRestoresTheLiveSet()
    {
        using var dir = new TempDirectory();
        var (layout, swapper) = Create(dir);
        dir.Write("tables/A.csv", "old");
        dir.Write(".update/staging/tables/A.csv", "new");

        Assert.ThrowsAny<IOException>(() => swapper.Swap([Tables, State]));

        Assert.Equal("old", File.ReadAllText(Path.Combine(layout.Tables, "A.csv")));
        Assert.False(File.Exists(layout.StateFile));
        Assert.False(File.Exists(layout.Journal));
    }

    [Fact]
    public void AnInterruptedSwapIsRolledBackOnTheNextBoot()
    {
        using var dir = new TempDirectory();
        var (layout, swapper) = Create(dir);

        // a crash after the old tables moved out and the new ones moved in, before the state file was swapped
        dir.Write(".update/previous/tables/A.csv", "old");
        dir.Write("tables/A.csv", "new");
        dir.Write("update-state.json", "old state");
        dir.Write(".update/swap.json", """{"Items":[{"Name":"tables","HadLive":true},{"Name":"update-state.json","HadLive":true}]}""");

        Assert.True(swapper.RecoverInterrupted());

        Assert.Equal("old", File.ReadAllText(Path.Combine(layout.Tables, "A.csv")));
        Assert.Equal("old state", File.ReadAllText(layout.StateFile));
        Assert.False(File.Exists(layout.Journal));
    }

    [Fact]
    public void ANewItemIsRemovedByTheRollback()
    {
        using var dir = new TempDirectory();
        var (layout, swapper) = Create(dir);
        dir.Write("update-state.json", "new state");
        dir.Write(".update/swap.json", """{"Items":[{"Name":"update-state.json","HadLive":false}]}""");

        swapper.RecoverInterrupted();

        Assert.False(File.Exists(layout.StateFile));
    }

    private static (InstallationLayout Layout, InstallationSwapper Swapper) Create(TempDirectory dir)
    {
        var layout = new InstallationLayout(dir.Path);

        return (layout, new InstallationSwapper(layout, NullLogger<InstallationSwapper>.Instance));
    }
}
