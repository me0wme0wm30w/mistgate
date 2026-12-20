namespace Mistgate.Admin.Components.Shared;

/// <summary>
/// The notifications of one panel connection: pages report the results of actions here and the toast area of the
/// layout shows them (the newest few; each disappears after a few seconds).
/// </summary>
public sealed class ToastNotifier
{
    public const int MaxShown = 5;

    private readonly List<ToastMessage> _messages = [];
    private long _nextId;

    public event Action? Changed;

    public IReadOnlyList<ToastMessage> Messages
    {
        get
        {
            lock (_messages)
            {
                return _messages.ToList();
            }
        }
    }

    public void Success(string text) => Show(ToastKind.Success, text);

    public void Error(string text) => Show(ToastKind.Error, text);

    public void Info(string text) => Show(ToastKind.Info, text);

    public void Dismiss(long id)
    {
        lock (_messages)
        {
            _messages.RemoveAll(message => message.Id == id);
        }

        Changed?.Invoke();
    }

    private void Show(ToastKind kind, string text)
    {
        lock (_messages)
        {
            _messages.Add(new ToastMessage(Interlocked.Increment(ref _nextId), kind, text));

            if (_messages.Count > MaxShown)
            {
                _messages.RemoveAt(0);
            }
        }

        Changed?.Invoke();
    }
}
