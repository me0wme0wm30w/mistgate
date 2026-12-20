using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Google.Protobuf.Reflection;

namespace Mistgate.Net;

/// <summary>
/// Masks credentials in what is logged: account keys, device ids, tokens and auth keys, in HTTP bodies and in packet
/// JSON. A field counts as a credential by its name, compared without case and underscores (PlayerKey, player_key and
/// playerKey are the same field); its value is replaced by <see cref="Mask"/>, everything else is kept for debugging.
/// </summary>
public static class LogRedaction
{
    public const string Mask = "***";

    private static readonly HashSet<string> SecretFields =
    [
        "playerkey", "cskey", "deviceid", "device", "linkid", "linkpw", "tokenid", "idtoken", "accesstoken",
        "accesssecret", "fcmtoken", "authkey", "password", "verifyid",
    ];

    private static readonly ConcurrentDictionary<string, bool> SecretMessages = new();

    /// <summary>True when the field name is one of the credential fields.</summary>
    public static bool IsSecret(string fieldName) => SecretFields.Contains(fieldName.Replace("_", "").ToLowerInvariant());

    /// <summary>
    /// <paramref name="json"/> with every credential value masked (at any depth). Text that is not JSON is masked as a
    /// whole when <paramref name="sensitive"/> (e.g. a body sent to the account endpoints), else returned as it is.
    /// </summary>
    public static string Json(string json, bool sensitive = false)
    {
        try
        {
            var node = JsonNode.Parse(json);
            if (node is null)
            {
                return json;
            }

            MaskSecrets(node);

            return node.ToJsonString();
        }
        catch (JsonException)
        {
            return sensitive && json.Length > 0 ? Mask : json;
        }
    }

    /// <summary>
    /// A URL query string (<c>?name=value&amp;...</c>) with the value of every credential parameter masked; the rest is kept.
    /// </summary>
    public static string Query(string query)
    {
        if (query.Length <= 1)
        {
            return query;
        }

        var parameters = query.TrimStart('?').Split('&').Select(parameter =>
        {
            var separator = parameter.IndexOf('=');
            return separator > 0 && IsSecret(Uri.UnescapeDataString(parameter[..separator]))
                ? parameter[..(separator + 1)] + Mask
                : parameter;
        });

        return "?" + string.Join('&', parameters);
    }

    /// <summary>True when a message (or a message inside it) has a credential field: its JSON needs masking.</summary>
    public static bool HasSecrets(MessageDescriptor descriptor) =>
        SecretMessages.GetOrAdd(descriptor.FullName, _ => HasSecrets(descriptor, []));

    private static bool HasSecrets(MessageDescriptor descriptor, HashSet<string> seen)
    {
        if (!seen.Add(descriptor.FullName))
        {
            return false;
        }

        return descriptor.Fields.InFieldNumberOrder().Any(field =>
            IsSecret(field.Name)
            || (field.FieldType == FieldType.Message && HasSecrets(field.MessageType, seen)));
    }

    private static void MaskSecrets(JsonNode node)
    {
        switch (node)
        {
            case JsonObject fields:
                foreach (var (name, value) in fields.ToList())
                {
                    if (IsSecret(name) && value is JsonValue)
                    {
                        fields[name] = Mask;
                    }
                    else if (value is not null)
                    {
                        MaskSecrets(value);
                    }
                }

                break;

            case JsonArray items:
                foreach (var item in items.OfType<JsonNode>())
                {
                    MaskSecrets(item);
                }

                break;
        }
    }
}
