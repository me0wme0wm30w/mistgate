using System.Net;
using Microsoft.EntityFrameworkCore;
using Mistgate.Admin.Api;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Auth;
using Mistgate.Domain.Admin;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Admin sign-in: the one-time setup token creates the first owner, passwords are checked, roles gate the actions,
/// a password change ends older sessions, sign-in attempts are rate limited and the last owner cannot be removed.
/// </summary>
public sealed class AdminAuthTests : IAsyncLifetime
{
    private AdminTestHost _host = null!;

    private AdminApiClient Owner => _host.Client;

    public async Task InitializeAsync() => _host = await AdminTestHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [GameDataFact]
    public async Task The_setup_token_creates_the_first_owner_once()
    {
        Assert.True((await Owner.GetJsonAsync<AdminSetupState>("/admin/api/auth/setup")).SetupRequired);

        var wrong = await Owner.PostAsync("/admin/api/auth/setup",
            new { token = "nope", username = "owner", password = AdminApiClient.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        await Owner.SetupOwnerAsync();

        var me = await Owner.GetJsonAsync<AdminAccountView>("/admin/api/auth/me");
        Assert.Equal(("owner", AdminRole.Owner), (me.Username, me.Role));
        Assert.False((await Owner.GetJsonAsync<AdminSetupState>("/admin/api/auth/setup")).SetupRequired);

        var again = await _host.NewClient().PostAsync("/admin/api/auth/setup",
            new { token = AdminTestHost.SetupToken, username = "second", password = AdminApiClient.Password });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [GameDataFact]
    public async Task Sign_in_needs_the_right_password_and_sign_out_ends_the_session()
    {
        await Owner.SetupOwnerAsync();
        var other = _host.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/admin/api/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.LoginAsync("owner", "wrong password!")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.LoginAsync("owner")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync("/admin/api/status")).StatusCode);

        await other.PostAsync("/admin/api/auth/logout");

        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/admin/api/status")).StatusCode);
    }

    [GameDataFact]
    public async Task A_failed_sign_in_with_an_overlong_username_is_audited_within_the_column_limits()
    {
        await Owner.SetupOwnerAsync();

        var refused = await _host.NewClient().LoginAsync(new string('a', 500));

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        var entry = await _host.WithDbAsync(db => db.Set<AdminAuditEntry>()
            .AsNoTracking()
            .OrderByDescending(candidate => candidate.Id)
            .FirstAsync());
        Assert.Equal(AdminActions.LoginFailed, entry.Action);
        Assert.InRange(entry.Actor.Length, 1, AdminAuditEntry.MaxActorLength);
        Assert.InRange(entry.Target.Length, 1, AdminAuditEntry.MaxTargetLength);
    }

    [GameDataFact]
    public async Task Roles_gate_reading_player_actions_and_settings()
    {
        await Owner.SetupOwnerAsync();
        var viewer = await Owner.CreateAndSignInAsync(_host, "viewer1", AdminRole.Viewer);
        var gamemaster = await Owner.CreateAndSignInAsync(_host, "gm1", AdminRole.Gamemaster);
        var notice = new { message = "hello", durationSeconds = 10 };
        var setting = new { value = 150 };

        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/admin/api/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync("/admin/api/announcements", notice)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PutAsync("/admin/api/settings/ExpRatePercent", setting)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await gamemaster.PostAsync("/admin/api/announcements", notice)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gamemaster.PutAsync("/admin/api/settings/ExpRatePercent", setting)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gamemaster.GetAsync("/admin/api/admins")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Owner.PutAsync("/admin/api/settings/ExpRatePercent", setting)).StatusCode);
    }

    [GameDataFact]
    public async Task A_password_change_ends_the_other_sessions()
    {
        await Owner.SetupOwnerAsync();
        var second = _host.NewClient();
        await second.LoginAsync("owner");

        var changed = await Owner.PostAsync("/admin/api/auth/password",
            new { currentPassword = AdminApiClient.Password, newPassword = "a brand new password" });

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Owner.GetAsync("/admin/api/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/admin/api/status")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.LoginAsync("owner", "a brand new password")).StatusCode);
    }

    [GameDataFact]
    public async Task Sign_in_attempts_are_rate_limited_per_address()
    {
        await Owner.SetupOwnerAsync();
        var attacker = _host.NewClient();
        attacker.RemoteAddress = "127.0.0.2";
        var limit = _host.Config.Admin.LoginAttemptsPerMinute;

        for (var attempt = 0; attempt < limit; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.LoginAsync("owner", "guess " + attempt)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await attacker.LoginAsync("owner")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _host.NewClient().LoginAsync("owner")).StatusCode);
    }

    [GameDataFact]
    public async Task The_last_enabled_owner_stays_and_nobody_removes_themselves()
    {
        await Owner.SetupOwnerAsync();
        var me = await Owner.GetJsonAsync<AdminAccountView>("/admin/api/auth/me");

        var demote = await Owner.PatchAsync($"/admin/api/admins/{me.Id}", new { role = "Viewer" });
        var delete = await Owner.DeleteAsync($"/admin/api/admins/{me.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, demote.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [GameDataFact]
    public async Task A_disabled_account_loses_its_session()
    {
        await Owner.SetupOwnerAsync();
        var gamemaster = await Owner.CreateAndSignInAsync(_host, "gm2", AdminRole.Gamemaster);
        var accounts = await Owner.GetJsonAsync<List<AdminAccountView>>("/admin/api/admins");
        var id = accounts.Single(account => account.Username == "gm2").Id;

        Assert.Equal(HttpStatusCode.OK, (await Owner.PatchAsync($"/admin/api/admins/{id}", new { disabled = true })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await gamemaster.GetAsync("/admin/api/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await gamemaster.LoginAsync("gm2")).StatusCode);
    }
}
