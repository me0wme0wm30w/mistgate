using Microsoft.AspNetCore.Components;
using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Players;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Components.Pages.Players;

public partial class PlayerActions
{
    private const int DefaultMuteMinutes = 60;

    private string? _open;
    private string _reason = "";
    private int? _muteMinutes = DefaultMuteMinutes;
    private int? _banMinutes;

    [Parameter, EditorRequired]
    public AdminPlayerSummary Player { get; set; } = null!;

    [Parameter]
    public AdminAccountDetail? Account { get; set; }

    /// <summary>Something changed: the page reads the character again.</summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    private bool Muted => Player.MutedUntil is { } until && until > DateTime.UtcNow;

    private bool Banned => Player.BannedUntil is { } until && until > DateTime.UtcNow;

    private bool Is(string dialog) => _open == dialog;

    private void Open(string dialog)
    {
        _open = dialog;
        _reason = "";
        _muteMinutes = DefaultMuteMinutes;
        _banMinutes = null;
    }

    private void Close(bool visible)
    {
        if (!visible)
        {
            _open = null;
        }
    }

    private Task KickAsync() => RunAsync<AdminModerationService>(
        service => service.KickAsync(Player.CharacterId, new AdminKickRequest(_reason), Actor),
        result => $"{Player.Name}: {result.Outcome}.");

    private Task MuteAsync() => RunAsync<AdminModerationService>(
        service => service.MuteAsync(Player.CharacterId, new AdminMuteRequest(_muteMinutes ?? 0, _reason), Actor),
        _ => $"{Player.Name} is muted for {Display.Duration((_muteMinutes ?? 0) * 60L)}.");

    private Task UnmuteAsync() => RunAsync<AdminModerationService>(
        service => service.UnmuteAsync(Player.CharacterId, Actor),
        _ => $"{Player.Name} can chat again.");

    private Task BanAsync() => RunAsync<AdminModerationService>(
        service => service.BanAsync(Player.AccountId, new AdminBanRequest(_banMinutes, _reason), Actor),
        result => $"Account #{Player.AccountId}: {result.Outcome}.");

    private Task UnbanAsync() => RunAsync<AdminModerationService>(
        service => service.UnbanAsync(Player.AccountId, Actor),
        _ => $"Account #{Player.AccountId} is no longer banned.");

    private Task TeleportAsync() => RunAsync<AdminPlayerSupportService>(
        service => service.TeleportToSafetyAsync(Player.CharacterId, Actor),
        result => $"{Player.Name}: {result.Outcome}.");

    private async Task RunAsync<TService>(
        Func<TService, Task<AdminOutcome<AdminActionResult>>> action,
        Func<AdminActionResult, string> describe)
        where TService : notnull
    {
        var outcome = await ActAsync(AdminRoles.GamemasterPolicy, action, describe);

        if (outcome.Succeeded)
        {
            await ChangedAsync();
        }
    }

    private async Task ChangedAsync()
    {
        _open = null;
        await OnChanged.InvokeAsync();
    }
}
