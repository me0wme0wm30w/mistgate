using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Live.Models;
using Xunit;

namespace Mistgate.Updater.Tests.Live;

public sealed class ClientVersionTests
{
    [Fact]
    public void VersionsCompareNumerically()
    {
        Assert.True(ClientVersion.Parse("1.138.1") < ClientVersion.Parse("1.139.1"));
        Assert.True(ClientVersion.Parse("1.138.10") > ClientVersion.Parse("1.138.9"));
        Assert.Equal("1.138.1", ClientVersion.Parse("1.138.1").ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.138")]
    [InlineData("1.138.x")]
    [InlineData("1.-1.0")]
    public void OnlyThreeNumbersAreAVersion(string text)
    {
        Assert.False(ClientVersion.TryParse(text, out _));
        Assert.Throws<UpdateFailedException>(() => ClientVersion.Parse(text));
    }
}
