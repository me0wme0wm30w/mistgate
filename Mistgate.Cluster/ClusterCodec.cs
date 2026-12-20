using System.Text;
using System.Text.Json;

namespace Mistgate.Cluster;

/// <summary>
/// Wire format of the cluster messages and stored values: compact JSON (camelCase), UTF-8 for the bus.
/// </summary>
public static class ClusterCodec
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Encode<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Decode<T>(string? json)
    {
        return string.IsNullOrEmpty(json) ? default : JsonSerializer.Deserialize<T>(json, Options);
    }

    public static byte[] ToBytes<T>(T value) => Encoding.UTF8.GetBytes(Encode(value));

    public static T? FromBytes<T>(byte[] payload) => Decode<T>(Encoding.UTF8.GetString(payload));
}
