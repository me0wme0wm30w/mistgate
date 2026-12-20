using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mistgate.Server.Http;

/// <summary>
/// JSON conventions for the HTTP services the client talks to. Field names are the wire names (the client's JSON
/// reader is case-sensitive). Live is inconsistent about "Code": most endpoints send the string "200", a few the number
/// 200; endpoints pick <see cref="CodeResponse"/> or <see cref="NumericCodeResponse"/> accordingly.
/// </summary>
public static class Api
{
    public const string Success = "200";

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = null,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static IResult Ok<T>(T body) => Results.Json(body, Json);

    /// <summary>Reads the request body; a missing or malformed body yields an empty request.</summary>
    public static async Task<T> Read<T>(HttpContext ctx) where T : new()
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<T>(ctx.Request.Body, Json) ?? new T();
        }
        catch (JsonException)
        {
            return new T();
        }
    }
}
