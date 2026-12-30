using System.Text.Json;
using Mistgate.Server.Setup;
using Xunit;

namespace Mistgate.Server.Tests.Setup;

/// <summary>The bootstrap field prefix is read from the service field names of the official bootstrap document.</summary>
public sealed class BootstrapPrefixProbeTests
{
    [Fact]
    public void The_prefix_is_the_part_in_front_of_the_service_url_field()
    {
        using var document = JsonDocument.Parse("""
            { "BaseSetting": { "1.2.3": { "AcmeServiceLogin": "x", "AcmeServiceUrl": "https://v.test", "AcmeServiceVersion": "1" } } }
            """);

        Assert.Equal("Acme", BootstrapPrefixProbe.Find(document.RootElement));
    }

    [Fact]
    public void A_document_without_service_fields_has_no_prefix()
    {
        using var document = JsonDocument.Parse("""{ "BaseSetting": { "1.2.3": { "Other": "x" } }, "List": [1, 2] }""");

        Assert.Null(BootstrapPrefixProbe.Find(document.RootElement));
    }
}
