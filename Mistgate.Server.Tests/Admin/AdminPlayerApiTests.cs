using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Admin.Players;
using Mistgate.Domain.Accounts;
using Mistgate.Domain.Admin;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Mail;
using Mistgate.Game.Accounts;
using Mistgate.Game.Chatting;
using Mistgate.Game.Costs;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>/admin/api/players and /admin/api/accounts: search, view, ban, mute, kick, gift mail and the safe-spot move.</summary>
public sealed class AdminPlayerApiTests : IAsyncLifetime
{
    private AdminTestHost _host = null!;

    private long _characterId;

    private long _accountId;

    private AdminApiClient Owner => _host.Client;

    public async Task InitializeAsync()
    {
        _host = await AdminTestHost.StartAsync();
        await Owner.SetupOwnerAsync();
        (_characterId, _accountId) = await CreateCharacterAsync("Hero", 42);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [GameDataFact]
    public async Task Players_are_found_by_name_and_id_and_shown_in_full()
    {
        var byName = await Owner.GetJsonAsync<List<AdminPlayerSummary>>("/admin/api/players?query=her");
        var byId = await Owner.GetJsonAsync<List<AdminPlayerSummary>>($"/admin/api/players?query={_characterId}");

        Assert.Equal(_characterId, Assert.Single(byName).CharacterId);
        Assert.Equal("Hero", Assert.Single(byId).Name);

        var detail = await Owner.GetJsonAsync<AdminPlayerDetail>($"/admin/api/players/{_characterId}");
        Assert.Equal((42, false), (detail.Summary.Level, detail.Summary.Online));
        Assert.Equal(1234, Assert.Single(detail.Currencies).Amount);

        var account = await Owner.GetJsonAsync<AdminAccountDetail>($"/admin/api/accounts/{_accountId}");
        Assert.Equal(_characterId, Assert.Single(account.Characters).CharacterId);

        Assert.Equal(HttpStatusCode.NotFound, (await Owner.GetAsync("/admin/api/players/999999")).StatusCode);
    }

    [GameDataFact]
    public async Task A_ban_refuses_the_account_logins_until_it_is_lifted()
    {
        var ban = await Owner.PostAsync($"/admin/api/accounts/{_accountId}/ban", new { minutes = 60, reason = "botting" });

        Assert.Equal(HttpStatusCode.OK, ban.StatusCode);
        var banned = await AccountAsync();
        Assert.Equal("botting", banned.BanReason);
        Assert.NotEqual(0, AccountService.LoginRefusal(banned));

        Assert.Equal(HttpStatusCode.OK, (await Owner.DeleteAsync($"/admin/api/accounts/{_accountId}/ban")).StatusCode);
        Assert.Equal(0, AccountService.LoginRefusal(await AccountAsync()));

        var audit = await Owner.GetJsonAsync<List<AdminAuditEntry>>("/admin/api/audit?action=player.");
        Assert.Equal(["player.unban", "player.ban"], audit.Select(entry => entry.Action));
    }

    [GameDataFact]
    public async Task A_mute_silences_the_character_until_it_is_lifted()
    {
        var mute = await Owner.PostAsync($"/admin/api/players/{_characterId}/mute", new { minutes = 30 });

        Assert.Equal(HttpStatusCode.OK, mute.StatusCode);
        Assert.True(await IsMutedAsync());

        Assert.Equal(HttpStatusCode.OK, (await Owner.DeleteAsync($"/admin/api/players/{_characterId}/mute")).StatusCode);
        Assert.False(await IsMutedAsync());

        var invalid = await Owner.PostAsync($"/admin/api/players/{_characterId}/mute", new { minutes = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [GameDataFact]
    public async Task A_gift_arrives_by_system_mail_and_unknown_items_are_refused()
    {
        var itemId = TestServer.Data.Table("ITEM").Rows.First().Int("ItemId");
        var gift = new
        {
            title = "Sorry for the downtime",
            message = "Enjoy",
            items = new[] { new { itemId, count = 2 } },
            currencies = new[] { new { costSubType = MoneyId.Copper, amount = 5000 } },
        };

        var sent = await Owner.PostAsync($"/admin/api/players/{_characterId}/mail", gift);

        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var mail = await _host.WithDbAsync(db => db.Set<MailMessage>().Include(message => message.Attachments)
            .SingleAsync(message => message.ReceiverId == _characterId));
        Assert.Equal(("GM", 2), (mail.SenderName, mail.Attachments.Count));

        var unknown = await Owner.PostAsync($"/admin/api/players/{_characterId}/mail",
            new { title = "x", message = "", items = new[] { new { itemId = -5, count = 1 } } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [GameDataFact]
    public async Task A_kick_and_a_ban_revoke_the_account_reconnect_keys()
    {
        Assert.Null((await AccountAsync()).KeysRevokedAt);

        await Owner.PostAsync($"/admin/api/players/{_characterId}/kick", new { reason = "test" });
        var kicked = (await AccountAsync()).KeysRevokedAt;
        await Owner.PostAsync($"/admin/api/accounts/{_accountId}/ban", new { minutes = 60 });
        var banned = (await AccountAsync()).KeysRevokedAt;

        Assert.NotNull(kicked);
        Assert.True(banned >= kicked);
    }

    [GameDataFact]
    public async Task An_offline_character_is_kicked_nowhere_and_moved_to_a_safe_spot_for_its_next_login()
    {
        var kick = await AdminApiClient.ReadAsync<AdminActionResult>(
            await Owner.PostAsync($"/admin/api/players/{_characterId}/kick", new { reason = "test" }));
        Assert.Equal("not online", kick.Outcome);

        var move = await Owner.PostAsync($"/admin/api/players/{_characterId}/teleport-to-safety");

        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        var moved = await _host.WithDbAsync(db => db.Characters.AsNoTracking().SingleAsync(character => character.Id == _characterId));
        Assert.True(moved.Location.StageId > 0);
    }

    [GameDataFact]
    public async Task A_viewer_may_look_but_not_act()
    {
        var viewer = await Owner.CreateAndSignInAsync(_host, "watcher", AdminRole.Viewer);

        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync($"/admin/api/players/{_characterId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync($"/admin/api/players/{_characterId}/kick", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync($"/admin/api/accounts/{_accountId}/ban", new { })).StatusCode);
    }

    private Task<Account> AccountAsync() =>
        _host.WithDbAsync(db => db.Accounts.AsNoTracking().SingleAsync(account => account.Id == _accountId));

    private Task<bool> IsMutedAsync() =>
        _host.InScopeAsync(services => services.GetRequiredService<ChatService>().IsMutedAsync(_characterId));

    private Task<(long CharacterId, long AccountId)> CreateCharacterAsync(string name, int level)
    {
        return _host.WithDbAsync(async db =>
        {
            var account = new Account { Login = $"test:{Guid.NewGuid():N}", PlayerKey = Guid.NewGuid().ToString("N") };
            var character = new Character { Account = account, Name = name, ClassId = 1, Level = level };
            character.Currencies.Add(new CharacterCurrency { CostSubType = MoneyId.Copper, Amount = 1234 });

            db.Characters.Add(character);
            await db.SaveChangesAsync();

            return (character.Id, account.Id);
        });
    }
}
