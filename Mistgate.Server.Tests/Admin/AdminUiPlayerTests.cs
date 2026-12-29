using Bunit;
using Microsoft.EntityFrameworkCore;
using Mistgate.Admin.Components.Pages.Players;
using Mistgate.Domain.Admin;
using Mistgate.Domain.Mail;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>The player page's actions go through the moderation and support services (seen in the database).</summary>
public sealed class AdminUiPlayerTests : IAsyncLifetime
{
    private AdminUiContext _ui = null!;
    private long _characterId;

    public async Task InitializeAsync()
    {
        _ui = await AdminUiContext.StartAsync();
        _ui.SignIn("gm", AdminRole.Gamemaster);
        _characterId = await AdminUiData.CreateCharacterAsync(_ui.Host, "Target");
    }

    public async Task DisposeAsync() => await _ui.DisposeAsync();

    [GameDataFact]
    public async Task Mute_and_ban_are_applied_after_their_dialog()
    {
        var page = await OpenAsync();

        await page.Button("Mute").ClickAsync(new());
        await page.Find(".modal-footer").ButtonIn("Mute").ClickAsync(new());

        await page.Button("Ban account").ClickAsync(new());
        await page.Find("#ban-reason").ChangeAsync(new() { Value = "botting" });
        await page.Find(".modal-footer").ButtonIn("Ban account").ClickAsync(new());

        var character = await _ui.Host.WithDbAsync(db => db.Characters.Include(found => found.Account).AsNoTracking()
            .SingleAsync(found => found.Id == _characterId));
        Assert.True(character.MutedUntil > DateTime.UtcNow);
        Assert.True(character.Account!.BannedUntil > DateTime.UtcNow.AddYears(1));
        Assert.Equal("botting", character.Account.BanReason);
        Assert.Contains(_ui.Toasts.Messages, toast => toast.Text.Contains("banned"));
    }

    [GameDataFact]
    public async Task A_kick_is_confirmed_first_and_written_to_the_audit_log()
    {
        var page = await OpenAsync();

        await page.Button("Kick").ClickAsync(new());
        Assert.Empty(await AuditAsync("player.kick"));

        await page.Find(".modal-footer").ButtonIn("Kick").ClickAsync(new());

        Assert.Equal("gm", Assert.Single(await AuditAsync("player.kick")).Actor);
    }

    [GameDataFact]
    public async Task A_gift_mail_carries_the_item_picked_by_name()
    {
        var page = await OpenAsync();

        await page.Button("Send gift mail").ClickAsync(new());
        await page.Find("#mail-title").ChangeAsync(new() { Value = "Sorry for the downtime" });
        await page.Find("#item-search").InputAsync(new() { Value = "Iron Sword" });
        await page.FindAll(".list-group-item-action").First(match => match.TextContent.Contains("Iron Sword")).ClickAsync(new());
        await page.Find(".modal-footer").ButtonIn("Send mail").ClickAsync(new());

        var mail = await _ui.Host.WithDbAsync(db => db.Set<MailMessage>().Include(message => message.Attachments)
            .SingleAsync(message => message.ReceiverId == _characterId));
        Assert.Equal(("Sorry for the downtime", 1), (mail.Title, mail.Attachments.Count));
    }

    private async Task<IRenderedComponent<PlayerDetailPage>> OpenAsync()
    {
        var page = _ui.Render<PlayerDetailPage>(parameters => parameters.Add(found => found.CharacterId, _characterId));
        await page.WaitForAssertionAsync(() => Assert.NotEmpty(page.Buttons("Kick")));

        return page;
    }

    private Task<List<AdminAuditEntry>> AuditAsync(string action) =>
        _ui.Host.WithDbAsync(db => db.Set<AdminAuditEntry>().Where(entry => entry.Action == action).ToListAsync());
}
