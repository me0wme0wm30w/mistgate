namespace Mistgate.Admin.Components.Shared;

public partial class ToastHost
{
    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(6);

    private readonly HashSet<long> _timed = [];

    protected override void OnInitialized() => Notifier.Changed += OnChanged;

    public void Dispose() => Notifier.Changed -= OnChanged;

    private void OnChanged() => _ = InvokeAsync(Refresh);

    private void Refresh()
    {
        foreach (var message in Notifier.Messages.Where(message => _timed.Add(message.Id)))
        {
            _ = DismissLaterAsync(message.Id);
        }

        StateHasChanged();
    }

    private async Task DismissLaterAsync(long id)
    {
        await Task.Delay(ShownFor);
        await InvokeAsync(() =>
        {
            _timed.Remove(id);
            Notifier.Dismiss(id);
        });
    }

    private static string ToastClass(ToastKind kind) => kind switch
    {
        ToastKind.Success => "text-bg-success",
        ToastKind.Error => "text-bg-danger",
        _ => "text-bg-primary",
    };

    private static string ToastIcon(ToastKind kind) => kind switch
    {
        ToastKind.Success => "bi-check-circle",
        ToastKind.Error => "bi-exclamation-octagon",
        _ => "bi-info-circle",
    };
}
