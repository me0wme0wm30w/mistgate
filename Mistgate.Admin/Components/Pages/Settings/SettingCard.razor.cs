using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Settings;

namespace Mistgate.Admin.Components.Pages.Settings;

public partial class SettingCard
{
    private SettingDraft _draft = new();
    private AdminSettingView? _shown;
    private string? _error;
    private bool _dirty;
    private bool _busy;

    [Parameter, EditorRequired]
    public AdminSettingView Setting { get; set; } = null!;

    /// <summary>The admin may change settings (owners); everyone else sees them read-only.</summary>
    [Parameter]
    public bool CanEdit { get; set; }

    /// <summary>Show the setting's group (search results across groups).</summary>
    [Parameter]
    public bool ShowGroup { get; set; }

    [Parameter, EditorRequired]
    public Func<AdminSettingView, JsonElement, Task<AdminOutcome<AdminSettingView>>> Save { get; set; } = null!;

    [Parameter, EditorRequired]
    public Func<AdminSettingView, Task<AdminOutcome<AdminSettingView>>> Reset { get; set; } = null!;

    [Parameter]
    public EventCallback<AdminSettingView> OnHistory { get; set; }

    protected override void OnParametersSet()
    {
        // A new value from the server (after a save, a reset or a reload) replaces the draft unless it is being edited.
        if (!ReferenceEquals(_shown, Setting) && !_dirty)
        {
            Revert();
        }

        _shown = Setting;
    }

    private void OnDraftChanged()
    {
        _dirty = _draft.Differs(Setting);
        _error = null;
    }

    private void Revert()
    {
        _draft = SettingDraft.From(Setting);
        _dirty = false;
        _error = null;
    }

    private async Task SaveAsync()
    {
        var (value, problem) = _draft.ToJson(Setting.Kind);
        if (value is not { } json)
        {
            _error = problem;
            return;
        }

        await RunAsync(() => Save(Setting, json));
    }

    private Task ResetAsync() => RunAsync(() => Reset(Setting));

    private async Task RunAsync(Func<Task<AdminOutcome<AdminSettingView>>> action)
    {
        _busy = true;
        var outcome = await action();
        _busy = false;

        if (!outcome.Succeeded)
        {
            _error = Display.Sentence(outcome.Error ?? "refused") + ".";
            return;
        }

        _draft = SettingDraft.From(outcome.Value!);
        _dirty = false;
        _error = null;
    }

    private string WithUnit(JsonElement value) =>
        Setting.Unit.Length > 0 && value.ValueKind == JsonValueKind.Number
            ? $"{Display.Value(value)} {Setting.Unit}"
            : Display.Value(value);
}
