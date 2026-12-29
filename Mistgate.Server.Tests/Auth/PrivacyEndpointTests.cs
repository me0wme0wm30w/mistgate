using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Accounts;
using Mistgate.Server.Http.Auth;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// The personal details screen: the check (GET /auth/privacy?playerkey=) answers {Code, ZipCode, Birth} with what the
/// account holds, the change (POST /auth/privacy) stores the birth date and the postal code and answers the same shape.
/// </summary>
public sealed class PrivacyEndpointTests : IAsyncLifetime
{
    private AdminTestHost _host = null!;
    private HttpClient _http = null!;
    private Account _account = null!;

    public async Task InitializeAsync()
    {
        _host = await AdminTestHost.StartAsync(endpoints: app => new PrivacyEndpoints().Map(app));
        _http = _host.App.GetTestClient();
        _account = await _host.WithDbAsync(async db =>
        {
            var account = new Account { Login = "guest:privacy", PlayerKey = Guid.NewGuid().ToString("N") };
            db.Accounts.Add(account);
            await db.SaveChangesAsync();

            return account;
        });
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private async Task<JsonElement> CheckAsync()
    {
        var response = await _http.GetAsync($"/auth/privacy?playerkey={_account.PlayerKey}");

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private static void AssertShape(JsonElement reply, string zipCode, string birth)
    {
        Assert.Equal(200, reply.GetProperty("Code").GetInt32());
        Assert.Equal(zipCode, reply.GetProperty("ZipCode").GetString());
        Assert.Equal(birth, reply.GetProperty("Birth").GetString());
    }

    [GameDataFact]
    public async Task The_check_of_an_account_without_details_answers_empty_details()
    {
        AssertShape(await CheckAsync(), "", "");
    }

    [GameDataFact]
    public async Task Details_stored_by_the_change_are_answered_by_the_check()
    {
        var response = await _http.PostAsync("/auth/privacy",
            JsonContent.Create(new { PlayerKey = _account.PlayerKey, Birth = "19900101", ZipCode = "12345" }));
        var changed = (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();

        AssertShape(changed, "12345", "19900101");
        AssertShape(await CheckAsync(), "12345", "19900101");
        var stored = await _host.WithDbAsync(db => db.Accounts.AsNoTracking().FirstAsync(row => row.Id == _account.Id));
        Assert.Equal(("12345", "19900101"), (stored.ZipCode, stored.BirthDate));
    }
}
