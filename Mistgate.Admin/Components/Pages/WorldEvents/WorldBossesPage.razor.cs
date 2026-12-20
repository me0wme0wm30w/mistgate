using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Players;
using Mistgate.Admin.Security;
using Mistgate.Admin.WorldEvents;

namespace Mistgate.Admin.Components.Pages.WorldEvents;

public partial class WorldBossesPage
{
    private const int PageSize = 25;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly AutoRefresh _refresh = new();
    private IReadOnlyList<AdminBossScheduleView>? _schedules;
    private AdminBossScheduleView? _asked;
    private bool _spawn;
    private string _filter = "";
    private bool _upOnly;
    private int _page;

    private List<AdminBossScheduleView> Shown => (_schedules ?? [])
        .Where(boss => !_upOnly || boss.Live.Count > 0)
        .Where(boss => _filter.Trim().Length == 0
            || Names.MonsterName(boss.BossId).Contains(_filter.Trim(), StringComparison.OrdinalIgnoreCase)
            || Names.StageName(boss.StageId).Contains(_filter.Trim(), StringComparison.OrdinalIgnoreCase)
            || boss.TimelineId.ToString() == _filter.Trim())
        .OrderBy(boss => boss.NextStartUtc ?? DateTime.MaxValue)
        .ToList();

    protected override async Task LoadAsync() =>
        _schedules = await Services.GetAsync<AdminWorldBossService, IReadOnlyList<AdminBossScheduleView>>(
            service => service.List());

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender && RendererInfo.IsInteractive)
        {
            _refresh.Start(Interval, () => InvokeAsync(async () =>
            {
                await LoadAsync();
                StateHasChanged();
            }));
        }
    }

    public ValueTask DisposeAsync() => _refresh.DisposeAsync();

    private static string Days(IReadOnlyList<DayOfWeek> days) =>
        days.Count is 0 or 7 ? "every day" : string.Join(", ", days.Select(day => day.ToString()[..3]));

    private void Ask(AdminBossScheduleView boss, bool spawn)
    {
        _asked = boss;
        _spawn = spawn;
    }

    private void Close(bool visible)
    {
        if (!visible)
        {
            _asked = null;
        }
    }

    private async Task ConfirmAsync()
    {
        var timelineId = _asked!.TimelineId;
        var name = Names.MonsterName(_asked.BossId);

        if (_spawn)
        {
            await ActAsync<AdminWorldBossService, AdminActionResult>(AdminRoles.GamemasterPolicy,
                service => service.SpawnAsync(timelineId, Actor), result => $"{name}: {result.Outcome}.");
        }
        else
        {
            await ActAsync<AdminWorldBossService, AdminActionResult>(AdminRoles.GamemasterPolicy,
                service => service.DespawnAsync(timelineId, Actor), result => $"{name}: {result.Outcome}.");
        }

        _asked = null;
        await LoadAsync();
    }
}
