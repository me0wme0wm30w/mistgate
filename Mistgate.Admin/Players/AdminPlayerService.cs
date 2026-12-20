using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.World;
using Mistgate.Persistence;

namespace Mistgate.Admin.Players;

/// <summary>Read-only player lookups for the admin panel: search, a character in full, an account.</summary>
public sealed class AdminPlayerService(GameDbContext db, WorldService world)
{
    public const int MaxResults = 200;

    /// <summary>
    /// Characters whose name contains <paramref name="query"/> (any case), or whose character / account id it is.
    /// </summary>
    public async Task<List<AdminPlayerSummary>> SearchAsync(string? query, int limit)
    {
        var text = (query ?? "").Trim();
        var characters = db.Characters.AsNoTracking().Include(character => character.Account).AsQueryable();

        if (long.TryParse(text, out var id))
        {
            characters = characters.Where(character => character.Id == id || character.AccountId == id);
        }
        else if (text.Length > 0)
        {
            var lowered = text.ToLowerInvariant();
            characters = characters.Where(character => character.Name.ToLower().Contains(lowered));
        }

        var found = await characters
            .OrderByDescending(character => character.LastLoginAt)
            .ThenBy(character => character.Id)
            .Take(Math.Clamp(limit, 1, MaxResults))
            .ToListAsync();

        return found.Select(Summary).ToList();
    }

    public async Task<AdminPlayerDetail?> GetAsync(long characterId)
    {
        var character = await db.Characters
            .AsNoTracking()
            .Include(candidate => candidate.Account)
            .Include(candidate => candidate.Items)
            .Include(candidate => candidate.Currencies)
            .AsSplitQuery()
            .FirstOrDefaultAsync(candidate => candidate.Id == characterId);

        return character is null ? null : Detail(character);
    }

    public async Task<AdminAccountDetail?> AccountAsync(long accountId)
    {
        var account = await db.Accounts
            .AsNoTracking()
            .Include(candidate => candidate.Characters)
            .FirstOrDefaultAsync(candidate => candidate.Id == accountId);

        if (account is null)
        {
            return null;
        }

        foreach (var character in account.Characters)
        {
            character.Account = account;
        }

        return new AdminAccountDetail(
            account.Id,
            account.Login,
            account.CreatedAt,
            account.LastLoginAt,
            account.BannedUntil,
            account.BanReason,
            account.Characters.OrderBy(character => character.Id).Select(Summary).ToList());
    }

    private AdminPlayerSummary Summary(Character character) => new(
        character.Id,
        character.Name,
        character.AccountId,
        character.WorldId,
        character.ClassId,
        world.Find(character.Id)?.Level ?? character.Level,
        world.Find(character.Id) is not null,
        character.DeletedAt is not null,
        character.MutedUntil,
        character.Account?.BannedUntil,
        character.LastLoginAt);

    private AdminPlayerDetail Detail(Character character)
    {
        var position = world.Find(character.Id)?.Position;
        var location = new AdminLocation(
            character.Location.StageId,
            position?.X ?? character.Location.X,
            position?.Y ?? character.Location.Y,
            position?.Z ?? character.Location.Z);

        var items = character.Items
            .OrderByDescending(item => item.IsEquipped)
            .ThenBy(item => item.ItemIndex)
            .Select(item => new AdminItemLine(
                item.Id, item.ItemIndex, item.StackCount, item.IsEquipped, item.EquipSlot, item.SmeltingLevel))
            .ToList();

        var currencies = character.Currencies
            .OrderBy(currency => currency.CostSubType)
            .Select(currency => new AdminCurrencyLine(currency.CostSubType, currency.Amount))
            .ToList();

        return new AdminPlayerDetail(
            Summary(character),
            character.Exp,
            character.CombatPoint,
            character.PlaytimeSeconds,
            character.CreatedAt,
            location,
            currencies,
            items);
    }
}
