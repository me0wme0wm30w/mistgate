using Microsoft.AspNetCore.Components;
using Mistgate.Admin.Auth;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Components.Pages.Admins;

public partial class AdminsPage
{
    /// <summary>What the page is for, under its title.</summary>
    private const string Intro = "Panel accounts and their roles. Owners: everything; gamemasters: player actions, announcements "
        + "and world events; viewers: read only.";

    private List<AdminAccountView>? _admins;
    private bool _creating;
    private string _newUsername = "";
    private string _newPassword = "";
    private AdminRole _newRole = AdminRole.Gamemaster;
    private AdminAccountView? _resetting;
    private string _resetPassword = "";
    private AdminAccountView? _asked;
    private AdminChange _change;

    private string AskTitle => _change == AdminChange.Delete
        ? $"Delete {_asked?.Username}?"
        : $"{(_asked?.Disabled == true ? "Enable" : "Disable")} {_asked?.Username}?";

    private string AskButton => _change == AdminChange.Delete ? "Delete" : _asked?.Disabled == true ? "Enable" : "Disable";

    private string AskBody => _change == AdminChange.Delete
        ? "The account is removed. Its entries in the audit log stay."
        : _asked?.Disabled == true
            ? "The admin can sign in again."
            : "The admin's sessions end and they cannot sign in until enabled again.";

    protected override async Task LoadAsync() =>
        _admins = await Services.RunAsync<AdminAccountService, List<AdminAccountView>>(service => service.ListAsync());

    private void OpenCreate()
    {
        _newUsername = "";
        _newPassword = "";
        _newRole = AdminRole.Gamemaster;
        _creating = true;
    }

    private async Task CreateAsync()
    {
        var request = new AdminAccountCreateRequest(_newUsername.Trim(), _newPassword, _newRole);
        var outcome = await ActAsync<AdminAccountService, AdminAccountView>(
            AdminRoles.OwnerPolicy,
            service => service.CreateAsync(request, Actor),
            created => $"{created.Username} created as {created.Role}.");

        if (outcome.Succeeded)
        {
            _creating = false;
            await LoadAsync();
        }
    }

    private async Task ChangeRoleAsync(AdminAccountView admin, ChangeEventArgs args)
    {
        if (!Enum.TryParse<AdminRole>(args.Value?.ToString(), out var role) || role == admin.Role)
        {
            return;
        }

        await UpdateAsync(admin, new AdminAccountUpdateRequest(Role: role), updated => $"{updated.Username} is now {updated.Role}.");
    }

    private void CloseReset(bool visible)
    {
        if (!visible)
        {
            _resetting = null;
            _resetPassword = "";
        }
    }

    private async Task ResetPasswordAsync()
    {
        var outcome = await UpdateAsync(_resetting!, new AdminAccountUpdateRequest(Password: _resetPassword),
            updated => $"New password set for {updated.Username}.");

        if (outcome.Succeeded)
        {
            CloseReset(false);
        }
    }

    private void Ask(AdminAccountView admin, AdminChange change)
    {
        _asked = admin;
        _change = change;
    }

    private void CloseAsk(bool visible)
    {
        if (!visible)
        {
            _asked = null;
        }
    }

    private async Task ConfirmAsync()
    {
        var admin = _asked!;

        if (_change == AdminChange.Delete)
        {
            await ActAsync<AdminAccountService, AdminAccountView>(
                AdminRoles.OwnerPolicy,
                service => service.DeleteAsync(admin.Id, ActorId, Actor),
                deleted => $"{deleted.Username} deleted.");
            await LoadAsync();
        }
        else
        {
            await UpdateAsync(admin, new AdminAccountUpdateRequest(Disabled: !admin.Disabled),
                updated => $"{updated.Username} {(updated.Disabled ? "disabled" : "enabled")}.");
        }

        _asked = null;
    }

    private async Task<AdminOutcome<AdminAccountView>> UpdateAsync(
        AdminAccountView admin,
        AdminAccountUpdateRequest request,
        Func<AdminAccountView, string> describe)
    {
        var outcome = await ActAsync<AdminAccountService, AdminAccountView>(
            AdminRoles.OwnerPolicy,
            service => service.UpdateAsync(admin.Id, request, ActorId, Actor),
            describe);

        // A refused role change leaves the select showing the old role again.
        await LoadAsync();

        return outcome;
    }
}
