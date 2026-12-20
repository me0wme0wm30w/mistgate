using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Mistgate.Admin.Auth;

namespace Mistgate.Admin.Components.Pages.Account;

public partial class Login
{
    private string? _error;

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = null!;

    [Inject]
    private AdminAuthService Auth { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [SupplyParameterFromForm(Name = "Form")]
    private LoginInput? Input { get; set; }

    /// <summary>The posted form, or an empty one.</summary>
    private LoginInput Form => Input ??= new();

    [SupplyParameterFromQuery]
    private string? ReturnUrl { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (!HttpMethods.IsGet(HttpContext.Request.Method))
        {
            return;
        }

        if (await Auth.SetupRequiredAsync())
        {
            Navigation.NavigateTo("setup");
        }
        else if (HttpContext.User.Identity?.IsAuthenticated == true)
        {
            Navigation.NavigateTo(AccountForms.SafeReturn(ReturnUrl));
        }
    }

    private async Task SignInAsync()
    {
        var outcome = await Auth.SignInAsync(new AdminLoginRequest(Form.Username.Trim(), Form.Password));

        if (outcome.Value is not { } account)
        {
            _error = "Wrong username or password.";
            Form.Password = "";
            return;
        }

        await AccountForms.SignInAsync(HttpContext, account);
        Navigation.NavigateTo(AccountForms.SafeReturn(ReturnUrl));
    }
}
