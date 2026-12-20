using Mistgate.Admin.Audit;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Components.Pages.Audit;

public partial class AuditPage
{
    private const int PageSize = 50;

    private static readonly (string Prefix, string Label)[] Areas =
    [
        ("", "Everything"),
        ("admin.", "Sign-ins and admins"),
        ("settings.", "Settings"),
        ("player.", "Players"),
        ("notice.", "Announcements"),
        ("boss.", "World bosses"),
        ("guildwar.", "Guild wars"),
        ("maintenance.", "Maintenance"),
    ];

    /// <summary>The "before" cursors of the newer pages, to go back to them.</summary>
    private readonly Stack<long?> _newer = new();

    private List<AdminAuditEntry>? _entries;
    private long? _beforeId;
    private string _area = "";
    private string _action = "";
    private string _actor = "";
    private string _target = "";

    protected override Task LoadAsync() => ReadAsync();

    private async Task ReadAsync()
    {
        var action = _action.Trim().Length > 0 ? _action.Trim() : _area;
        var query = new AuditQuery(
            Blank(action),
            Blank(_target.Trim()),
            Blank(_actor.Trim()),
            _beforeId,
            PageSize);

        _entries = await Services.RunAsync<AdminAuditService, List<AdminAuditEntry>>(service => service.ListAsync(query));
    }

    private Task ApplyAsync()
    {
        _newer.Clear();
        _beforeId = null;

        return ReadAsync();
    }

    private Task ClearAsync()
    {
        _area = _action = _actor = _target = "";

        return ApplyAsync();
    }

    private Task OlderAsync()
    {
        _newer.Push(_beforeId);
        _beforeId = _entries!.Last().Id;

        return ReadAsync();
    }

    private Task NewerAsync()
    {
        _beforeId = _newer.Pop();

        return ReadAsync();
    }

    private static string? Blank(string text) => text.Length == 0 ? null : text;

    private static string ActionClass(string action) => action.Split('.')[0] switch
    {
        "settings" => "text-bg-primary",
        "player" => "text-bg-warning",
        "notice" => "text-bg-info",
        "boss" or "guildwar" => "text-bg-success",
        "maintenance" => "text-bg-danger",
        _ => "text-bg-secondary",
    };
}
