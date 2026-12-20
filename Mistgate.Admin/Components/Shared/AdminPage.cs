using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging;
using Mistgate.Admin.Components.Hosting;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Components.Shared;

/// <summary>
/// Base of the panel pages: the signed-in admin, admin services of a fresh scope per action, and actions that check
/// the role again, show their result as a notification and never break the page on an unexpected error.
/// </summary>
public abstract class AdminPage : ComponentBase
{
    [Inject]
    protected AdminScopeRunner Services { get; set; } = null!;

    [Inject]
    protected ToastNotifier Toasts { get; set; } = null!;

    [Inject]
    private IAuthorizationService Authorization { get; set; } = null!;

    [Inject]
    private ILogger<AdminPage> Log { get; set; } = null!;

    [CascadingParameter]
    private Task<AuthenticationState>? AuthenticationState { get; set; }

    protected ClaimsPrincipal User { get; private set; } = new(new ClaimsIdentity());

    /// <summary>Name the audit log records for actions of this admin.</summary>
    protected string Actor => AdminPrincipal.ActorOf(User);

    protected long ActorId => AdminPrincipal.IdOf(User);

    /// <summary>An action is running (buttons show it and stay disabled).</summary>
    protected bool Busy { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        if (AuthenticationState is not null)
        {
            User = (await AuthenticationState).User;
        }

        await LoadAsync();
    }

    /// <summary>Reads the page's data (at first render and after actions).</summary>
    protected virtual Task LoadAsync() => Task.CompletedTask;

    protected async Task<bool> MayAsync(string policy) => (await Authorization.AuthorizeAsync(User, policy)).Succeeded;

    /// <summary>
    /// Runs an admin action when the admin's role allows it (<paramref name="policy"/>), then notifies its result:
    /// <paramref name="describe"/> of the value, or the service's reason for refusing.
    /// </summary>
    protected async Task<AdminOutcome<T>> ActAsync<TService, T>(
        string policy,
        Func<TService, Task<AdminOutcome<T>>> action,
        Func<T, string> describe)
        where TService : notnull
    {
        if (!await MayAsync(policy))
        {
            Toasts.Error("Your role does not allow this action.");
            return AdminOutcome<T>.Fail(AdminFailure.Forbidden, "forbidden");
        }

        Busy = true;

        try
        {
            var outcome = await Services.RunAsync(action);
            Notify(outcome, describe);

            return outcome;
        }
        catch (Exception exception)
        {
            Log.LogError(exception, "admin panel: action failed for {Actor}", Actor);
            Toasts.Error("The action failed: " + exception.Message);

            return AdminOutcome<T>.Fail(AdminFailure.Invalid, exception.Message);
        }
        finally
        {
            Busy = false;
        }
    }

    private void Notify<T>(AdminOutcome<T> outcome, Func<T, string> describe)
    {
        if (outcome.Succeeded)
        {
            Toasts.Success(describe(outcome.Value!));
            return;
        }

        Toasts.Error(Display.Sentence(outcome.Error ?? "refused"));
    }
}
