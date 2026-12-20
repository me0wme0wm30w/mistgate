using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Game.Cluster;

namespace Mistgate.Game.Settings;

/// <summary>
/// The operator settings in force (<see cref="GameSettingCatalog"/>). The shared <see cref="ServerConfig"/> holds the
/// values every service reads; this registry remembers what the configuration files said at boot and lays the stored
/// overrides (Domain.Settings.GameSettingOverride) on top of it. Live settings are written into the shared ServerConfig
/// at once; restart settings only when the server starts. In a cluster every node reloads the overrides when one of
/// them changes a setting.
/// Restart: the overrides are in the database; the file values are read again at boot.
/// </summary>
public sealed class GameSettingsRegistry(
    ServerConfig config,
    ClusterTopologyRegistry topology,
    IClusterBus bus,
    IServiceScopeFactory scopes,
    ILogger<GameSettingsRegistry> log)
{
    private static readonly ServerConfig OfficialDefaults = new();

    private readonly object _gate = new();
    private readonly SemaphoreSlim _commit = new(1, 1);
    private readonly Dictionary<string, JsonElement> _file = Capture(config);
    private Dictionary<string, JsonElement> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private IDisposable? _subscription;

    public IReadOnlyList<GameSettingState> States()
    {
        lock (_gate)
        {
            return GameSettingCatalog.All.Select(StateOf).ToList();
        }
    }

    public GameSettingState? State(string key)
    {
        lock (_gate)
        {
            return GameSettingCatalog.Find(key) is { } definition ? StateOf(definition) : null;
        }
    }

    /// <summary>
    /// Take <paramref name="overrides"/> (by key) as the stored overrides and put every live setting, and at boot
    /// (<paramref name="atStart"/>) every restart setting too, in force: its override, else its file value.
    /// </summary>
    public void Apply(IReadOnlyDictionary<string, JsonElement> overrides, bool atStart)
    {
        lock (_gate)
        {
            _overrides = new Dictionary<string, JsonElement>(overrides, StringComparer.OrdinalIgnoreCase);

            foreach (var definition in GameSettingCatalog.All)
            {
                if (definition.Apply == SettingApply.Live || atStart)
                {
                    WriteInForce(definition);
                }
            }
        }
    }

    /// <summary>
    /// One commit at a time on this node: run <paramref name="save"/> (null = nothing to store), read the stored
    /// overrides and <see cref="Apply"/> them. A commit that read the overrides earlier never puts them in force after
    /// one that read them later.
    /// </summary>
    public async Task CommitAsync(
        Func<Task>? save,
        Func<Task<Dictionary<string, JsonElement>>> stored,
        bool atStart)
    {
        await _commit.WaitAsync();
        try
        {
            if (save is not null)
            {
                await save();
            }

            Apply(await stored(), atStart);
        }
        finally
        {
            _commit.Release();
        }
    }

    /// <summary>Listen for setting changes made on other nodes (idempotent; nothing on a single node).</summary>
    public void Start()
    {
        if (!topology.Clustered || _subscription is not null)
        {
            return;
        }

        _subscription = bus.Subscribe<GameSettingsChanged>(ClusterKeys.Settings, OnChangedAsync);
    }

    /// <summary>Tell the other nodes that a setting changed.</summary>
    public Task PublishAsync(string key)
    {
        return topology.Clustered
            ? bus.PublishAsync(ClusterKeys.Settings, new GameSettingsChanged(topology.NodeId, key))
            : Task.CompletedTask;
    }

    private async Task OnChangedAsync(GameSettingsChanged change)
    {
        if (change.FromNode == topology.NodeId)
        {
            return;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<GameSettingsService>().ReloadAsync();
            log.LogInformation("settings: {Key} changed on {Node}, reloaded", change.Key, change.FromNode);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "settings: reloading after a change of {Key} failed", change.Key);
        }
    }

    private void WriteInForce(GameSettingDefinition definition)
    {
        var type = GameSettingAccessor.TypeOf(definition.Key);
        var json = _overrides.TryGetValue(definition.Key, out var stored) ? stored : _file[definition.Key];
        var (value, error) = GameSettingValidator.Check(definition, json);

        if (value is null)
        {
            log.LogWarning("settings: stored {Key} ignored ({Error})", definition.Key, error);
            (value, _) = GameSettingJson.Parse(_file[definition.Key], type);
        }

        GameSettingAccessor.Write(config, definition.Key, value);
    }

    private GameSettingState StateOf(GameSettingDefinition definition)
    {
        var type = GameSettingAccessor.TypeOf(definition.Key);
        JsonElement? stored = _overrides.TryGetValue(definition.Key, out var value) ? value : null;

        return new GameSettingState(
            definition,
            GameSettingJson.ToElement(GameSettingAccessor.Read(OfficialDefaults, definition.Key), type),
            _file[definition.Key],
            stored,
            GameSettingJson.ToElement(GameSettingAccessor.Read(config, definition.Key), type));
    }

    private static Dictionary<string, JsonElement> Capture(ServerConfig source)
    {
        return GameSettingCatalog.All.ToDictionary(
            definition => definition.Key,
            definition => GameSettingJson.ToElement(
                GameSettingAccessor.Read(source, definition.Key),
                GameSettingAccessor.TypeOf(definition.Key)),
            StringComparer.OrdinalIgnoreCase);
    }
}
