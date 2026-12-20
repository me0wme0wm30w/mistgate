using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Settings;
using Mistgate.Persistence;

namespace Mistgate.Game.Settings;

/// <summary>
/// Stores the operator's setting overrides (Domain.Settings.GameSettingOverride) and puts them in force through
/// <see cref="GameSettingsRegistry"/>: at boot all of them, afterwards the live ones at once (restart ones wait for
/// the next start). Every write is validated against the setting's definition first. Saving, reading back and putting
/// in force run as one step per node (<see cref="GameSettingsRegistry.CommitAsync"/>), so concurrent changes never
/// undo each other.
/// </summary>
public sealed class GameSettingsService(GameDbContext db, GameSettingsRegistry registry)
{
    private DbSet<GameSettingOverride> Overrides => db.Set<GameSettingOverride>();

    /// <summary>Boot: every stored override in force, restart settings included.</summary>
    public async Task LoadAsync()
    {
        await registry.CommitAsync(null, StoredAsync, atStart: true);
        registry.Start();
    }

    /// <summary>Another node changed a setting: the live ones in force again.</summary>
    public async Task ReloadAsync()
    {
        await registry.CommitAsync(null, StoredAsync, atStart: false);
    }

    /// <summary>Store <paramref name="value"/> for the setting and put it in force when it is live.</summary>
    public async Task<GameSettingChange> SetAsync(string key, JsonElement value, string actor)
    {
        if (GameSettingCatalog.Find(key) is not { } definition)
        {
            return GameSettingChange.Unknown(key);
        }

        var (parsed, error) = GameSettingValidator.Check(definition, value);
        if (parsed is null)
        {
            return GameSettingChange.Refused(definition.Key, error ?? "invalid value");
        }

        var normalized = GameSettingJson.ToElement(parsed, GameSettingAccessor.TypeOf(definition.Key));
        var before = registry.State(definition.Key)!;

        var stored = await Overrides.FindAsync(definition.Key);
        if (stored is null)
        {
            stored = new GameSettingOverride { Key = definition.Key };
            Overrides.Add(stored);
        }

        stored.Value = normalized.GetRawText();
        stored.UpdatedAt = DateTime.UtcNow;
        stored.UpdatedBy = actor;

        return await CommitAsync(before);
    }

    /// <summary>Drop the stored override: the file value is in force again (now for a live setting).</summary>
    public async Task<GameSettingChange> ResetAsync(string key)
    {
        if (GameSettingCatalog.Find(key) is not { } definition)
        {
            return GameSettingChange.Unknown(key);
        }

        var before = registry.State(definition.Key)!;
        if (await Overrides.FindAsync(definition.Key) is { } stored)
        {
            Overrides.Remove(stored);
        }

        return await CommitAsync(before);
    }

    private async Task<GameSettingChange> CommitAsync(GameSettingState before)
    {
        await registry.CommitAsync(() => db.SaveChangesAsync(), StoredAsync, atStart: false);
        await registry.PublishAsync(before.Definition.Key);

        var after = registry.State(before.Definition.Key)!;

        return GameSettingChange.Done(before, after);
    }

    private async Task<Dictionary<string, JsonElement>> StoredAsync()
    {
        var rows = await Overrides.AsNoTracking().ToListAsync();

        return rows
            .Where(row => GameSettingCatalog.Find(row.Key) is not null)
            .ToDictionary(row => row.Key, row => ParseStored(row.Value), StringComparer.OrdinalIgnoreCase);
    }

    private static JsonElement ParseStored(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }
}
