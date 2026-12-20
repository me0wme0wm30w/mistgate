using System.Text.Json;

namespace Mistgate.Game.Runtime;

/// <summary>
/// JSON settings of runtime state snapshots: fields included (tuples keep their values), protobuf messages written in
/// their canonical JSON form (<see cref="ProtobufJsonConverterFactory"/>).
/// </summary>
public static class RuntimeStateJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        Converters = { new ProtobufJsonConverterFactory() },
    };
}
