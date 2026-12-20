using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Buffs;
using Mistgate.Persistence;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Buffs with KeepType_LogOut 1 in character_buff: saved on leave, restored on the next login (wall-clock buffs keep running
/// offline, TimeType 1 buffs only count play time).
/// Restart: checkpoint; changed buffs are saved by the buff loop and when the drain saves every player.
/// </summary>
public sealed class BuffPersistenceRegistry(
    BuffStateRegistry state,
    BuffDataRegistry defs,
    IServiceScopeFactory scopes,
    ILogger<BuffPersistenceRegistry> log)
{
    private bool _tableWarned;

    public async Task LoadAsync(long characterId, BuffHolder holder)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
            var rows = await db.Set<CharacterBuff>()
                .AsNoTracking()
                .Where(row => row.CharacterId == characterId)
                .ToListAsync();
            var now = DateTime.UtcNow;

            lock (holder)
            {
                foreach (var row in rows)
                {
                    if (Restore(row, now) is { } buff)
                    {
                        holder.Buffs[row.BuffId] = buff;
                    }
                }
            }
        }
        catch (Exception exception)
        {
            WarnTable(exception);
        }
    }

    /// <summary>Write a character's logout-surviving buffs (replaces its rows).</summary>
    public async Task PersistAsync(long characterId)
    {
        state.ClearPersistDirty(characterId);
        if (!state.TryGet(BuffRegistry.Player(characterId), out var holder))
        {
            return;
        }

        var now = DateTime.UtcNow;

        List<CharacterBuff> keep;
        lock (holder)
        {
            keep = holder.Buffs.Values
                .Where(buff => buff.Def.KeepOnLogout && (buff.Infinite || buff.EndsAt > now))
                .Select(buff => ToRow(characterId, buff, now))
                .ToList();
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
            var buffRows = db.Set<CharacterBuff>();

            buffRows.RemoveRange(await buffRows.Where(row => row.CharacterId == characterId).ToListAsync());
            buffRows.AddRange(keep);

            await db.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            WarnTable(exception);
        }
    }

    /// <summary>The live buff of a saved row, or null when the buff is unknown, no longer saved or already over.</summary>
    private ActiveBuff? Restore(CharacterBuff row, DateTime now)
    {
        if (defs.Def(row.BuffId) is not { KeepOnLogout: true } buffDef)
        {
            return null;
        }

        DateTime? end = buffDef.PlayTimeOnly
            ? row.RemainingMs is { } remainingMs ? now.AddMilliseconds(remainingMs) : null
            : row.EndsAt is { } endsAt ? DateTime.SpecifyKind(endsAt, DateTimeKind.Utc) : null;

        if (end is { } knownEnd && knownEnd <= now)
        {
            return null;
        }

        bool lostTimer = end is null
            && buffDef.DurationAt(row.Level) > 0
            && row.RemainingMs is null
            && row.EndsAt is null;
        if (lostTimer)
        {
            return null;
        }

        return new ActiveBuff
        {
            Def = buffDef,
            Level = Math.Max(1, row.Level),
            Stacks = Math.Max(1, row.StackCount),
            EndsAt = end,
            OwnerType = row.OwnerType,
            OwnerUid = (ulong)row.OwnerUid,
            AttachedAt = now,
            NextTickAt = now + BuffRegistry.PeriodicInterval,
        };
    }

    private static CharacterBuff ToRow(long characterId, ActiveBuff buff, DateTime now)
    {
        bool playTimeOnly = buff.Def.PlayTimeOnly;

        return new CharacterBuff
        {
            CharacterId = characterId,
            BuffId = buff.Id,
            Level = buff.Level,
            StackCount = buff.Stacks,
            OwnerType = buff.OwnerType,
            OwnerUid = (long)buff.OwnerUid,
            EndsAt = playTimeOnly ? null : buff.EndsAt,
            RemainingMs = playTimeOnly && buff.EndsAt is { } end ? (long)(end - now).TotalMilliseconds : null,
            UpdatedAt = now,
        };
    }

    private void WarnTable(Exception exception)
    {
        if (_tableWarned)
        {
            log.LogDebug(exception, "buffs: character_buff unavailable");

            return;
        }

        _tableWarned = true;
        log.LogWarning(exception, "buffs: character_buff table unavailable (migration pending?) - long buffs are not saved");
    }
}
