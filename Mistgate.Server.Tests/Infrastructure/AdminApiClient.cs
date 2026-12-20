using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mistgate.Domain.Admin;
using Xunit;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// An admin API client that keeps the session cookie between requests (the in-memory test client has no cookie jar).
/// </summary>
public sealed class AdminApiClient(HttpClient http)
{
    public const string Password = "correct horse battery";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private string? _cookie;

    /// <summary>Requests carry this source address (null = loopback).</summary>
    public string? RemoteAddress { get; set; }

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<HttpResponseMessage> PutAsync(string path, object? body) => SendAsync(HttpMethod.Put, path, body);

    public Task<HttpResponseMessage> PatchAsync(string path, object? body) => SendAsync(HttpMethod.Patch, path, body);

    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);

    /// <summary>A POST without a body carrying one extra header (e.g. the stop token).</summary>
    public Task<HttpResponseMessage> PostWithHeaderAsync(string path, string header, string value) =>
        SendAsync(HttpMethod.Post, path, extraHeader: (header, value));

    public async Task<T> GetJsonAsync<T>(string path)
    {
        var response = await GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    /// <summary>First-run setup as the owner "owner" (the host must still have no admin account).</summary>
    public async Task SetupOwnerAsync()
    {
        var response = await PostAsync("/admin/api/auth/setup", new
        {
            token = AdminTestHost.SetupToken,
            username = "owner",
            password = Password,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async Task<HttpResponseMessage> LoginAsync(string username, string password = Password) =>
        await PostAsync("/admin/api/auth/login", new { username, password });

    /// <summary>Create an admin with <paramref name="role"/> (this client must be an owner), then sign in as it on a new client.</summary>
    public async Task<AdminApiClient> CreateAndSignInAsync(AdminTestHost host, string username, AdminRole role)
    {
        var created = await PostAsync("/admin/api/admins", new { username, password = Password, role = role.ToString() });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var other = host.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await other.LoginAsync(username)).StatusCode);

        return other;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        object? body = null,
        (string Name, string Value)? extraHeader = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (extraHeader is { } header)
        {
            request.Headers.Add(header.Name, header.Value);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        if (_cookie is not null)
        {
            request.Headers.Add("Cookie", _cookie);
        }

        if (RemoteAddress is not null)
        {
            request.Headers.Add(RemoteAddressStartupFilter.Header, RemoteAddress);
        }

        var response = await http.SendAsync(request);
        KeepCookie(response);

        return response;
    }

    private void KeepCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            return;
        }

        foreach (var cookie in cookies.Where(value => value.StartsWith("mistgate_admin=")))
        {
            var pair = cookie.Split(';')[0];
            _cookie = pair.EndsWith('=') ? null : pair;
        }
    }
}
