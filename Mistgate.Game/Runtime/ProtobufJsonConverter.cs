using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;

namespace Mistgate.Game.Runtime;

/// <summary>One protobuf message type in a snapshot, in the protobuf JSON format.</summary>
public sealed class ProtobufJsonConverter<TMessage> : JsonConverter<TMessage>
    where TMessage : IMessage<TMessage>, new()
{
    private static readonly MessageParser<TMessage> Parser = new(() => new TMessage());

    public override TMessage? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);

        return Parser.ParseJson(document.RootElement.GetRawText());
    }

    public override void Write(Utf8JsonWriter writer, TMessage value, JsonSerializerOptions options)
    {
        writer.WriteRawValue(JsonFormatter.Default.Format(value));
    }
}
