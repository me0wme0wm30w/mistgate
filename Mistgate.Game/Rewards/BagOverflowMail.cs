using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Mail;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Rewards;

/// <summary>
/// Items of one request that did not fit in the backpack. Once the request's changes are saved they are sent by
/// system mail, at most SYSTEM_DATA.Mail_INCLUDE_Max_Reward items per mail.
/// </summary>
internal sealed class BagOverflowMail(GameTables data, IServiceScopeFactory scopes, ILogger log)
{
    private const int DefaultPresetId = 3003;
    private const int DefaultRewardsPerMail = 20;

    private readonly List<(long CharacterId, int ItemIndex, int Count)> _pending = [];

    public void Add(long characterId, int itemIndex, int count, RewardBag bag)
    {
        _pending.Add((characterId, itemIndex, count));

        var mailed = bag.Mailed.FirstOrDefault(info => info.Itemindex == itemIndex);
        if (mailed is null)
        {
            bag.Mailed.Add(new _simple_item_info { Itemindex = itemIndex, Itemcount = count });
        }
        else
        {
            mailed.Itemcount += count;
        }
    }

    /// <summary>Sends the pending items in the background. <paramref name="presetOverride"/> 0 = SYSTEM_DATA.Mail_Inven_Full_System.</summary>
    public void Flush(int presetOverride)
    {
        if (_pending.Count == 0)
        {
            return;
        }

        var items = _pending.ToList();
        _pending.Clear();

        var system = data.Table("SYSTEM_DATA").Rows.FirstOrDefault();
        var systemPresetId = system?.Int("Mail_Inven_Full_System") ?? 0;
        var configuredPerMail = system?.Int("Mail_INCLUDE_Max_Reward") ?? 0;

        var presetId = presetOverride > 0
            ? presetOverride
            : systemPresetId > 0 ? systemPresetId : DefaultPresetId;
        var perMail = configuredPerMail > 0 ? configuredPerMail : DefaultRewardsPerMail;
        var preset = data.Table("MAIL_PRESET").Find("MailPresetId", presetId);

        _ = Task.Run(() => SendAsync(items, preset, perMail));
    }

    private async Task SendAsync(List<(long CharacterId, int ItemIndex, int Count)> items, CsvRow? preset, int perMail)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var mail = scope.ServiceProvider.GetRequiredService<MailService>();

            foreach (var characterItems in items.GroupBy(item => item.CharacterId))
            {
                var totals = characterItems
                    .GroupBy(item => item.ItemIndex)
                    .Select(group => (group.Key, group.Sum(item => item.Count)));

                foreach (var chunk in totals.Chunk(perMail))
                {
                    await mail.SendPresetAsync(characterItems.Key, preset, chunk);
                }
            }
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "rewards: bag-full mail failed");
        }
    }
}
