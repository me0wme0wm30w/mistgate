using System.Text;
using Google.Protobuf;
using Mistgate.Updater.Protocol;
using Xunit;

namespace Mistgate.Updater.Tests.Protocol;

/// <summary>Protocol definitions stored among other bytes are found and compared with the server's by meaning.</summary>
public sealed class ClientProtocolReaderTests
{
    [Fact]
    public void TheServersOwnDefinitionsAreFoundAndMatch()
    {
        var compiled = CompiledProtocol.Load();

        var client = ClientProtocolReader.Read(Embed(compiled.Values.Select(f => f.ToByteArray())));

        Assert.Equal(compiled.Count, client.Count);
        Assert.Empty(ProtocolComparer.Compare(client, compiled));
    }

    [Fact]
    public void AChangedFieldIsReportedByMessage()
    {
        var compiled = CompiledProtocol.Load();
        var file = compiled.Values.First(f => f.MessageType.Any(m => m.Field.Count > 0));
        var changed = file.Clone();
        var message = changed.MessageType.First(m => m.Field.Count > 0);
        message.Field[0].Number += 1000;

        var client = compiled.ToDictionary(f => f.Key, f => f.Key == file.Name ? changed : f.Value);
        var differences = ProtocolComparer.Compare(client, compiled);

        Assert.Equal($"{file.Name}: message {message.Name} changed", Assert.Single(differences));
    }

    [Fact]
    public void AddedAndRemovedFilesAreReported()
    {
        var compiled = CompiledProtocol.Load();
        var first = compiled.Keys.Order(StringComparer.Ordinal).First();
        var client = compiled.Where(f => f.Key != first).ToDictionary();

        Assert.Equal($"{first}: no longer in the client", Assert.Single(ProtocolComparer.Compare(client, compiled)));
    }

    [Fact]
    public void OptionsDoNotCount()
    {
        var compiled = CompiledProtocol.Load();
        var client = compiled.ToDictionary(f => f.Key, f => f.Value.Clone());
        foreach (var file in client.Values)
        {
            file.Options = null;
        }

        Assert.Empty(ProtocolComparer.Compare(client, compiled));
    }

    /// <summary>Definitions separated by unrelated bytes, as they sit inside a larger binary.</summary>
    private static byte[] Embed(IEnumerable<byte[]> definitions)
    {
        using var image = new MemoryStream();
        var filler = Encoding.ASCII.GetBytes("\0\0unrelated data .protocol x.proto\0\0");

        foreach (var definition in definitions)
        {
            image.Write(filler);
            image.Write(definition);
        }

        image.Write(filler);
        return image.ToArray();
    }
}
