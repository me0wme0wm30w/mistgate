using Mistgate.Config;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Protocol;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Protocol;

public sealed class ProtocolVerifierTests
{
    [Fact]
    public void WithoutAClientNothingIsVerified()
    {
        var verdict = new ProtocolVerifier(new UpdaterSettings()).Verify(ClientVersion.Parse("1.139.1"));

        Assert.Equal(ProtocolStatus.ClientUnavailable, verdict.Status);
        Assert.Contains("ClientExePath", verdict.Detail);
    }

    [Fact]
    public void AClientNotYetUpdatedProvesNothing()
    {
        using var dir = new TempDirectory();
        var exe = dir.Write("GameClient/Binaries/Win64/Game.exe", "x");
        dir.Write("GameClient/Content/additional/buildversion.ini", "[Build]\nMajorVersion=1\nMinorVersion=138\nPatchVersion=1\n");

        var verdict = new ProtocolVerifier(new UpdaterSettings { ClientExePath = exe }).Verify(ClientVersion.Parse("1.139.1"));

        Assert.Equal(ProtocolStatus.ClientUnavailable, verdict.Status);
        Assert.Contains("1.138.1", verdict.Detail);
    }

    [FactWhen(TestAsset.ClientExe)]
    public void TheInstalledClientSpeaksTheServersProtocol()
    {
        var exe = TestData.ClientExe!;
        var version = ClientBuildInfo.ReadVersion(exe)!.Value;

        var verdict = new ProtocolVerifier(new UpdaterSettings { ClientExePath = exe }).Verify(version);

        Assert.True(verdict.Status == ProtocolStatus.Unchanged, string.Join("\n", verdict.Differences.Prepend(verdict.Detail)));
    }
}
