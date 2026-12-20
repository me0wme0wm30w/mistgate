using Microsoft.AspNetCore.Components;
using Mistgate.Admin.Lookups;
using Mistgate.Admin.Players;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Components.Pages.Players;

public partial class MailComposer
{
    private const int ItemMatchLimit = 12;

    private readonly List<MailAttachmentDraft> _attachments = [];
    private string _title = "";
    private string _message = "";
    private string _itemQuery = "";
    private bool _wasVisible;

    [Parameter]
    public bool Visible { get; set; }

    [Parameter]
    public EventCallback<bool> VisibleChanged { get; set; }

    [Parameter, EditorRequired]
    public AdminPlayerSummary Player { get; set; } = null!;

    [Parameter]
    public EventCallback OnSent { get; set; }

    private IReadOnlyList<AdminItemOption> ItemMatches => Names.SearchItems(_itemQuery, ItemMatchLimit);

    protected override void OnParametersSet()
    {
        // A fresh mail each time the dialog opens.
        if (Visible && !_wasVisible)
        {
            _attachments.Clear();
            _title = "";
            _message = "";
            _itemQuery = "";
        }

        _wasVisible = Visible;
    }

    private void AddItem(AdminItemOption item)
    {
        _attachments.Add(new MailAttachmentDraft { Id = item.ItemId, Name = item.Name });
        _itemQuery = "";
    }

    private void AddCurrency(ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), out var costSubType))
        {
            return;
        }

        _attachments.Add(new MailAttachmentDraft
        {
            IsCurrency = true,
            Id = costSubType,
            Name = Names.CurrencyName(costSubType),
            Amount = 1000,
        });
    }

    private async Task SendAsync()
    {
        var items = _attachments.Where(attachment => !attachment.IsCurrency)
            .Select(attachment => new AdminMailItem(attachment.Id, (int)Math.Clamp(attachment.Amount, 0, int.MaxValue)))
            .ToList();
        var currencies = _attachments.Where(attachment => attachment.IsCurrency)
            .Select(attachment => new AdminMailCurrency(attachment.Id, attachment.Amount))
            .ToList();
        var request = new AdminMailRequest(_title, _message, items, currencies);

        var outcome = await ActAsync<AdminPlayerSupportService, AdminActionResult>(
            AdminRoles.GamemasterPolicy,
            service => service.SendMailAsync(Player.CharacterId, request, Actor),
            result => $"Mail #{result.Id} sent to {Player.Name}.");

        if (outcome.Succeeded)
        {
            await VisibleChanged.InvokeAsync(false);
            await OnSent.InvokeAsync();
        }
    }
}
