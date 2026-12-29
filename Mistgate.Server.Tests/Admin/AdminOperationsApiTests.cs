using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Admin.Announcements;
using Mistgate.Admin.Maintenance;
using Mistgate.Admin.Players;
using Mistgate.Admin.Status;
using Mistgate.Admin.WorldEvents;
using Mistgate.Domain.Admin;
using Mistgate.Game.Bosses;
using Mistgate.Game.GuildWars;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Status, announcements (now and scheduled), world bosses, guild war overrides, maintenance state, the audit log and
/// the OpenAPI document.
/// </summary>
public sealed class AdminOperationsApiTests : IAsyncLifetime
{
    /// <summary>A world boss schedule with a place on its stage.</summary>
    private const int BossTimeline = 30110;

    private AdminTestHost _host = null!;

    private AdminApiClient Owner => _host.Client;

    public async Task InitializeAsync()
    {
        _host = await AdminTestHost.StartAsync();
        await Owner.SetupOwnerAsync();
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [GameDataFact]
    public async Task The_status_lists_the_worlds_and_the_node()
    {
        var status = await Owner.GetJsonAsync<AdminStatusView>("/admin/api/status");

        Assert.Equal(1, Assert.Single(status.Worlds).Id);
        Assert.Equal((0, false), (status.PlayersOnline, status.Draining));
        Assert.True(status.UptimeSeconds >= 0);

        var maintenance = await Owner.GetJsonAsync<AdminMaintenanceView>("/admin/api/maintenance");
        Assert.False(maintenance.Stopping);
    }

    [GameDataFact]
    public async Task A_notice_is_sent_now_and_a_scheduled_one_runs_when_due()
    {
        var now = await Owner.PostAsync("/admin/api/announcements", new { message = "Server event at 20:00", durationSeconds = 30 });
        Assert.Equal(HttpStatusCode.OK, now.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Owner.PostAsync("/admin/api/announcements", new { message = "" })).StatusCode);

        var startsAt = DateTime.UtcNow.AddMinutes(-1);
        var once = await Owner.PostAsync("/admin/api/announcements/scheduled", new { message = "Once", startsAt });
        var repeating = await Owner.PostAsync("/admin/api/announcements/scheduled",
            new { message = "Hourly", startsAt, repeatMinutes = 60 });
        Assert.Equal(HttpStatusCode.OK, once.StatusCode);

        var sent = await _host.InScopeAsync(services =>
            services.GetRequiredService<AdminAnnouncementService>().SendDueAsync(DateTime.UtcNow));

        var left = Assert.Single(await Owner.GetJsonAsync<List<AdminScheduledNoticeView>>("/admin/api/announcements/scheduled"));
        Assert.Equal(2, sent);
        Assert.Equal("Hourly", left.Message);
        Assert.True(left.NextAt > DateTime.UtcNow.AddMinutes(50));

        var repeatingId = (await AdminApiClient.ReadAsync<AdminScheduledNoticeView>(repeating)).Id;
        Assert.Equal(HttpStatusCode.OK, (await Owner.DeleteAsync($"/admin/api/announcements/scheduled/{repeatingId}")).StatusCode);
        Assert.Empty(await Owner.GetJsonAsync<List<AdminScheduledNoticeView>>("/admin/api/announcements/scheduled"));
    }

    [GameDataFact]
    public async Task A_world_boss_is_forced_up_once_and_sent_away()
    {
        var schedules = await Owner.GetJsonAsync<List<AdminBossScheduleView>>("/admin/api/world-bosses");
        Assert.Contains(schedules, schedule => schedule.TimelineId == BossTimeline);

        var spawn = await Owner.PostAsync($"/admin/api/world-bosses/{BossTimeline}/spawn");
        Assert.Equal(HttpStatusCode.OK, spawn.StatusCode);
        Assert.Single(_host.Get<WorldBossSpawnRegistry>().Live, boss => boss.Alive && boss.Schedule.TimelineId == BossTimeline);
        Assert.Equal(HttpStatusCode.Conflict, (await Owner.PostAsync($"/admin/api/world-bosses/{BossTimeline}/spawn")).StatusCode);

        var listed = await Owner.GetJsonAsync<List<AdminBossScheduleView>>("/admin/api/world-bosses");
        Assert.Single(listed.Single(schedule => schedule.TimelineId == BossTimeline).Live);

        var despawn = await AdminApiClient.ReadAsync<AdminActionResult>(
            await Owner.PostAsync($"/admin/api/world-bosses/{BossTimeline}/despawn"));
        Assert.Equal("1 removed", despawn.Outcome);
        Assert.DoesNotContain(_host.Get<WorldBossSpawnRegistry>().Live, boss => boss.Alive);

        Assert.Equal(HttpStatusCode.NotFound, (await Owner.PostAsync("/admin/api/world-bosses/1/spawn")).StatusCode);
    }

    [GameDataFact]
    public async Task A_guild_war_site_is_opened_now_and_handed_back_to_its_schedule()
    {
        var sites = await Owner.GetJsonAsync<List<AdminWarSiteView>>("/admin/api/guild-wars");
        var site = sites.First(candidate => candidate.Kind == GuildWarKind.StrongPoint);
        var path = $"/admin/api/guild-wars/strongpoint/{site.SiteId}";

        var forced = await Owner.PostAsync($"{path}/force", new { readyMinutes = 2, battleMinutes = 20 });

        Assert.Equal(HttpStatusCode.OK, forced.StatusCode);
        var view = await AdminApiClient.ReadAsync<AdminWarSiteView>(forced);
        Assert.Equal((GuildWarPhase.Ready, true), (view.Phase, view.Forced));

        Assert.Equal(HttpStatusCode.OK, (await Owner.DeleteAsync($"{path}/force")).StatusCode);
        Assert.False(_host.Get<GuildWarRegistry>().Current(GuildWarKind.StrongPoint, site.SiteId).Forced);

        Assert.Equal(HttpStatusCode.Conflict, (await Owner.DeleteAsync($"{path}/force")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Owner.PostAsync("/admin/api/guild-wars/castle/1/end")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Owner.PostAsync($"{path}/force", new { battleMinutes = 0 })).StatusCode);
    }

    [GameDataFact]
    public async Task Every_action_is_in_the_audit_log()
    {
        await Owner.PostAsync("/admin/api/announcements", new { message = "Audit me", durationSeconds = 5 });

        var audit = await Owner.GetJsonAsync<List<AdminAuditEntry>>("/admin/api/audit");

        Assert.Equal(["notice.send", "admin.setup"], audit.Select(entry => entry.Action));
        Assert.Equal("owner", audit[0].Actor);
    }

    [GameDataFact]
    public async Task The_openapi_document_describes_the_admin_api_only()
    {
        var response = await Owner.GetAsync("/admin/api/openapi/admin.json");
        var document = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/admin/api/settings/{key}", document);
        Assert.Contains("/admin/api/players/{id}/mail", document);
        Assert.DoesNotContain("/version/check", document);
    }
}
