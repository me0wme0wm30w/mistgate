using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Mistgate.Admin.Auth;
using Mistgate.Admin.Components.Shared;

namespace Mistgate.Admin.Components.Pages.Account;

public partial class Setup
{
    private string? _error;

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = null!;

    [Inject]
    private AdminAuthService Auth { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [SupplyParameterFromForm(Name = "Form")]
    private SetupInput? Input { get; set; }

    /// <summary>The posted form, or an empty one.</summary>
    private SetupInput Form => Input ??= new();

    protected override async Task OnInitializedAsync()
    {
        if (HttpMethods.IsGet(HttpContext.Request.Method) && !await Auth.SetupRequiredAsync())
        {
            Navigation.NavigateTo("login");
        }
    }

    private async Task SetupAsync()
    {
        var request = new AdminSetupRequest(Form.Token.Trim(), Form.Username.Trim(), Form.Password);
        var outcome = await Auth.SetupAsync(request);

        if (outcome.Value is not { } account)
        {
            _error = Display.Sentence(outcome.Error ?? "setup failed") + ".";
            return;
        }

        await AccountForms.SignInAsync(HttpContext, account);
        Navigation.NavigateTo(AccountForms.Home);
    }
}
