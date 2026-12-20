using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;

namespace Mistgate.Game.Runtime;

/// <summary>Lets snapshots hold protobuf messages: each is written and read in the protobuf JSON format.</summary>
public sealed class ProtobufJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeof(IMessage).IsAssignableFrom(typeToConvert);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var converterType = typeof(ProtobufJsonConverter<>).MakeGenericType(typeToConvert);

        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }
}
