using System.Text.Json;

namespace Mistgate.Server.Setup;

/// <summary>
/// Reads Mistgate:BootstrapFieldPrefix from the official bootstrap document: the part in front of the first field name that
/// ends in <see cref="Suffix"/>. Null when the document cannot be loaded or holds no such field.
/// </summary>
public static class BootstrapPrefixProbe
{
    private const string Suffix = "ServiceUrl";

    /// <summary>The user agent the game's own requests send, as the updater does.</summary>
    private const string UserAgent = "UnrealEngine";

    public static async Task<string?> FindAsync(string bootstrapUrl, CancellationToken ct)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);

            await using var body = await http.GetStreamAsync(bootstrapUrl, ct);
            using var document = await JsonDocument.ParseAsync(body, cancellationToken: ct);

            return Find(document.RootElement);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException or UriFormatException
                                      or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The prefix of the first field ending in <see cref="Suffix"/> anywhere in <paramref name="element"/>, or null.</summary>
    public static string? Find(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().Select(FromProperty).FirstOrDefault(prefix => prefix is not null),
            JsonValueKind.Array => element.EnumerateArray().Select(Find).FirstOrDefault(prefix => prefix is not null),
            _ => null,
        };
    }

    private static string? FromProperty(JsonProperty property)
    {
        if (property.Name.EndsWith(Suffix, StringComparison.Ordinal) && property.Value.ValueKind == JsonValueKind.String)
        {
            return property.Name[..^Suffix.Length];
        }

        return Find(property.Value);
    }
}
