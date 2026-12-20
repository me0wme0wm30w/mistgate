using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Mistgate.Admin.Auth;
using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Components.Pages.Account;

public partial class ChangePassword
{
    private string? _error;
    private bool _changed;

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = null!;

    [Inject]
    private AdminAuthService Auth { get; set; } = null!;

    [SupplyParameterFromForm(Name = "Form")]
    private PasswordInput? Input { get; set; }

    /// <summary>The posted form, or an empty one.</summary>
    private PasswordInput Form => Input ??= new();

    private async Task ChangeAsync()
    {
        var accountId = AdminPrincipal.IdOf(HttpContext.User);
        var outcome = await Auth.ChangePasswordAsync(accountId, new AdminPasswordRequest(Form.CurrentPassword, Form.NewPassword));
        Input = null;

        if (outcome.Value is not { } account)
        {
            _error = Display.Sentence(outcome.Error ?? "the password was not changed") + ".";
            return;
        }

        // The change ended every session of the account: this one continues with the new security stamp.
        await AccountForms.SignInAsync(HttpContext, account);
        _changed = true;
    }
}
