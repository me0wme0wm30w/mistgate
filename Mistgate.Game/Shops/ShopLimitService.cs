using Mistgate.Domain.Content;
using Mistgate.Game.Characters;

namespace Mistgate.Game.Shops;

/// <summary>Shop purchase limits (LimitCountType / LimitCountValue), persisted as ContentProgress rows.</summary>
public sealed class ShopLimitService(ContentProgressService progress)
{
    /// <summary>Limit row when a purchase of <paramref name="count"/> fits (limitValue 0 = unlimited), else null.</summary>
    public async Task<ContentProgress?> CheckLimitAsync(
        long characterId,
        string kind,
        long key,
        int limitType,
        int limitValue,
        int count)
    {
        var limit = await progress.GetAsync(characterId, kind, key);
        limit.Value2 = limitType;
        ContentProgressService.ResetIfExpired(limit, limitType);

        var isLimited = limitValue > 0 && limitType > 0;
        if (isLimited && limit.Value + count > limitValue)
        {
            return null;
        }

        return limit;
    }

    public static void Count(ContentProgress limit, int count)
    {
        limit.Value += count;
        limit.Time = UnixTime.Now;
        ContentProgressService.Touch(limit);
    }
}
