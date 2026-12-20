using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Policy;
using Mistgate.Updater.Policy.Enums;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Protocol.Models;
using Xunit;

namespace Mistgate.Updater.Tests.Policy;

public sealed class UpdatePolicyTests
{
    private const string Path = "resource/100/a/";

    private static readonly InstalledData Installed = new(
        "1.138.1",
        "100",
        "https://cdn.test/",
        Path,
        new Dictionary<string, string> { ["A.csv"] = "aa" },
        [],
        DateTimeOffset.UnixEpoch);

    [Fact]
    public void TheSameReleaseIsUpToDate()
    {
        var plan = UpdatePolicy.Decide(Installed, Live("1.138.1", "100", "aa"), null);

        Assert.Equal(UpdateDecision.UpToDate, plan.Decision);
    }

    [Fact]
    public void ANewDataRevisionOfTheSameClientIsApplied()
    {
        var plan = UpdatePolicy.Decide(Installed, Live("1.138.1", "101", "bb", "resource/101/b/"), null);

        Assert.Equal(UpdateDecision.Apply, plan.Decision);
        Assert.True(plan.Tables);
    }

    [Fact]
    public void AChangedTableWithTheSameRevisionIsApplied()
    {
        var plan = UpdatePolicy.Decide(Installed, Live("1.138.1", "100", "cc"), null);

        Assert.Equal(UpdateDecision.Apply, plan.Decision);
        Assert.True(plan.Tables);
    }

    [Fact]
    public void ANewPatchPathWithTheSameTablesIsAppliedWithoutTables()
    {
        var plan = UpdatePolicy.Decide(Installed, Live("1.138.1", "100", "aa", "resource/100/b/"), null);

        Assert.Equal(UpdateDecision.Apply, plan.Decision);
        Assert.False(plan.Tables);
    }

    [Fact]
    public void ANewClientWithAnUnchangedProtocolIsApplied()
    {
        var live = Live("1.139.1", "101", "bb", "resource/101/b/");

        Assert.True(UpdatePolicy.IsNewClient(Installed, live));

        var plan = UpdatePolicy.Decide(Installed, live, Verdict(ProtocolStatus.Unchanged));
        Assert.Equal(UpdateDecision.Apply, plan.Decision);
        Assert.True(plan.Tables);
    }

    [Theory]
    [InlineData(ProtocolStatus.Differs)]
    [InlineData(ProtocolStatus.ClientUnavailable)]
    public void ANewClientThatIsNotVerifiedIsKept(ProtocolStatus status)
    {
        var plan = UpdatePolicy.Decide(Installed, Live("1.139.1", "101", "bb"), Verdict(status));

        Assert.Equal(UpdateDecision.Keep, plan.Decision);
        Assert.Contains("detail", plan.Reason);
    }

    [Fact]
    public void ANewClientWithoutAnyCheckIsKept()
    {
        Assert.Equal(UpdateDecision.Keep, UpdatePolicy.Decide(Installed, Live("1.139.1", "101", "bb"), null).Decision);
    }

    [Fact]
    public void AnOlderLiveClientIsKept()
    {
        var live = Live("1.137.1", "99", "aa");

        Assert.False(UpdatePolicy.IsNewClient(Installed, live));
        Assert.Equal(UpdateDecision.Keep, UpdatePolicy.Decide(Installed, live, null).Decision);
    }

    private static LiveRelease Live(string version, string revision, string md5, string subPath = Path)
    {
        var tables = new DataInfo(revision, [new DataInfoGroup("", new Dictionary<string, string> { ["A.csv"] = md5 })]);

        return new LiveRelease(ClientVersion.Parse(version), new PatchLocation("https://cdn.test/", subPath), tables, []);
    }

    private static ProtocolVerdict Verdict(ProtocolStatus status) => new(status, "detail", []);
}
