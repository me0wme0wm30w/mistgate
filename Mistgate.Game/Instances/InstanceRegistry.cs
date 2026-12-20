using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Objects;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;

namespace Mistgate.Game.Instances;

/// <summary>
/// Live private instances (solo/party dungeons, raids). Each one is its own <see cref="Zone"/> with a uid from
/// <see cref="UidBase"/> upwards (never a stage id), registered in <see cref="WorldService"/> so the AOI, monsters and
/// objects work exactly like an open-world zone, but only its members are put into it. Members are assigned before the
/// warp; the warp-ready and end-loading requests then resolve the stage to the member's instance
/// (<see cref="ZoneUidFor"/>, <see cref="ZoneForEnter"/>; guild war battlefields resolve through
/// Game.GuildWars.GuildWarRegistry the same way). A 1 s tick (<see cref="InstanceClockRegistry"/>) ends timed-out /
/// cleared instances (InstanceExitService) and destroys instances that stayed empty for <see cref="EmptyGraceSeconds"/>.
/// Restart: snapshot; every instance comes back with its members, time limit and clear state (its monsters start over),
/// and waits RuntimeStateSettings.RestoredInstanceGraceSeconds for its members to return. Shared timed-dungeon stays
/// are checked again from the saved stay when the character arrives.
/// </summary>
public sealed class InstanceRegistry(
    WorldService world,
    MonsterAiRegistry monsters,
    WorldObjectRegistry objects,
    IServiceScopeFactory scopes,
    ILogger<InstanceRegistry> log,
    GuildWarRegistry wars,
    InstanceDefRegistry defs,
    ServerConfig config) : ISnapshotState<List<SavedInstance>>
{
    /// <summary>First instance zone uid: far above every stage id (max ~5e8) so zone uids never clash.</summary>
    public const long UidBase = 1_000_000_000_000;

    /// <summary>How long an instance survives with nobody inside (disconnect / relog grace).</summary>
    public const int EmptyGraceSeconds = 60;

    private readonly ConcurrentDictionary<long, InstanceZone> _instances = new();

    /// <summary>Character -> instance uid.</summary>
    private readonly ConcurrentDictionary<long, long> _assigned = new();

    /// <summary>Character -> its stay in a shared timed dungeon.</summary>
    private readonly ConcurrentDictionary<long, (int Content, long ExitAt)> _stays = new();

    private long _next = UidBase;

    public string StateKey => "instances";

    /// <summary>Before anything placed inside an instance (drops).</summary>
    public int RestoreOrder => -1;

    public IEnumerable<InstanceZone> All => _instances.Values;

    public InstanceZone? Find(long instanceUid) => _instances.GetValueOrDefault(instanceUid);

    /// <summary>The live instance a character belongs to (null = none / destroyed).</summary>
    public InstanceZone? Of(long characterId)
    {
        return _assigned.TryGetValue(characterId, out var instanceUid)
            && _instances.TryGetValue(instanceUid, out var instance)
            ? instance
            : null;
    }

    /// <summary>The instance running a zone (null = open-world / shared zone).</summary>
    public InstanceZone? ForZone(long zoneUid) => zoneUid >= UidBase ? _instances.GetValueOrDefault(zoneUid) : null;

    /// <summary>Open a new instance of a dungeon (own zone, spawned on first enter).</summary>
    public InstanceZone Create(InstanceDef instanceDef, long partyUid = 0)
    {
        var instanceUid = Interlocked.Increment(ref _next);
        var now = UnixTime.Now;
        var instance = new InstanceZone
        {
            Zone = world.CreateInstanceZone(instanceUid, instanceDef.StageId),
            Def = instanceDef,
            PartyUid = partyUid,
            StartedAt = now,
            EndsAt = now + instanceDef.TimeLimitSeconds,
            EmptySince = now,
        };

        _instances[instanceUid] = instance;

        log.LogInformation("instance {Uid}: dungeon {Dungeon} stage {Stage} opened (party {Party}, {Limit}s)",
            instanceUid, instanceDef.DungeonId, instanceDef.StageId, partyUid, instanceDef.TimeLimitSeconds);

        return instance;
    }

    public List<SavedInstance> Capture() => _instances.Values.Select(SavedInstance.Of).ToList();

    public Task RestoreAsync(List<SavedInstance> snapshot)
    {
        var now = UnixTime.Now;

        // A restored instance waits longer than the usual empty grace for its members to come back.
        var returnGrace = Math.Max(EmptyGraceSeconds, config.RuntimeState.RestoredInstanceGraceSeconds);

        foreach (var saved in snapshot)
        {
            if (defs.Find(saved.DungeonId) is not { } instanceDef || _instances.ContainsKey(saved.Uid))
            {
                continue;
            }

            var instance = new InstanceZone
            {
                Zone = world.CreateInstanceZone(saved.Uid, instanceDef.StageId),
                Def = instanceDef,
                PartyUid = saved.PartyUid,
                StartedAt = saved.StartedAt,
                EndsAt = saved.EndsAt,
                Cleared = saved.Cleared,
                Failed = saved.Failed,
                ExitAt = saved.ExitAt,
                EmptySince = now + returnGrace - EmptyGraceSeconds,
            };

            _instances[saved.Uid] = instance;
            InterlockedMax(ref _next, saved.Uid);

            foreach (var characterId in saved.Members)
            {
                instance.Members.Add(characterId);
                _assigned[characterId] = saved.Uid;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Let a character into an instance; its next arrival on the instance stage lands there.</summary>
    public void Assign(long characterId, InstanceZone instance)
    {
        if (Of(characterId) is { } previous && previous != instance)
        {
            Release(characterId);
        }

        lock (instance.Sync)
        {
            instance.Members.Add(characterId);
        }

        _assigned[characterId] = instance.Uid;
    }

    /// <summary>The character leaves its instance for good (exit / kicked).</summary>
    public void Release(long characterId)
    {
        if (!_assigned.TryRemove(characterId, out var instanceUid)
            || !_instances.TryGetValue(instanceUid, out var instance))
        {
            return;
        }

        lock (instance.Sync)
        {
            instance.Members.Remove(characterId);
        }
    }

    /// <summary>Zone uid the client is told for a stage when warping: its instance or the stage.</summary>
    public long ZoneUidFor(long characterId, int stageId, int worldId = 0)
    {
        if (Of(characterId) is { } instance && instance.StageId == stageId)
        {
            return instance.Uid;
        }

        return wars.ZoneUidFor(characterId, stageId) ?? world.ZoneUidOf(worldId, stageId);
    }

    /// <summary>
    /// The zone a character enters on end-loading: its instance for that stage, else the shared stage zone.
    /// </summary>
    public Zone ZoneForEnter(long characterId, int stageId, int worldId = 0)
    {
        if (Of(characterId) is { } instance && instance.StageId == stageId)
        {
            return instance.Zone;
        }

        return wars.ZoneFor(characterId, stageId) ?? world.ZoneFor(worldId, stageId);
    }

    /// <summary>
    /// Shared timed dungeon (secret peak, magic square, black dragon lair, dead valley; DungeonService stays): throw the
    /// character out when its exit time (unix seconds, the exit time sent to the client) is reached.
    /// </summary>
    public void WatchStay(long characterId, int content, long exitAt)
    {
        if (exitAt <= 0)
        {
            _stays.TryRemove(characterId, out _);
            return;
        }

        _stays[characterId] = (content, exitAt);
    }

    public void UnwatchStay(long characterId) => _stays.TryRemove(characterId, out _);

    private void Destroy(InstanceZone instance)
    {
        if (!_instances.TryRemove(instance.Uid, out _))
        {
            return;
        }

        foreach (var characterId in instance.MemberIds())
        {
            if (_assigned.TryGetValue(characterId, out var instanceUid) && instanceUid == instance.Uid)
            {
                _assigned.TryRemove(characterId, out _);
            }
        }

        monsters.Forget(instance.Uid);
        objects.Forget(instance.Uid);
        world.RemoveZone(instance.Uid);

        log.LogInformation("instance {Uid}: dungeon {Dungeon} destroyed (cleared={Cleared})",
            instance.Uid, instance.Def.DungeonId, instance.Cleared);
    }

    private static void InterlockedMax(ref long target, long value)
    {
        var current = Interlocked.Read(ref target);

        while (value > current)
        {
            var seen = Interlocked.CompareExchange(ref target, value, current);
            if (seen == current)
            {
                return;
            }

            current = seen;
        }
    }

    // ---- tick ----------------------------------------------------------------------------------------------------

    /// <summary>One clock step at <paramref name="now"/> (unix seconds): instances, then shared timed-dungeon stays.</summary>
    public async Task TickAsync(long now)
    {
        await StepInstancesAsync(now);
        await ExpireStaysAsync(now);
    }

    private async Task StepInstancesAsync(long now)
    {
        foreach (var instance in _instances.Values.ToList())
        {
            try
            {
                await StepAsync(instance, now);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "instance {Uid}: tick failed", instance.Uid);
            }
        }
    }

    private async Task ExpireStaysAsync(long now)
    {
        var expired = _stays.Where(stay => stay.Value.ExitAt <= now).ToList();
        foreach (var (characterId, stay) in expired)
        {
            _stays.TryRemove(characterId, out _);

            // Offline: checked again on its next end-loading.
            if (world.Find(characterId) is not { } player)
            {
                continue;
            }

            try
            {
                using var scope = scopes.CreateScope();
                var timers = scope.ServiceProvider.GetRequiredService<InstanceTimerService>();
                await timers.ExpireStayAsync(player, stay.Content);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "instance: stay expiry of {Character} failed", characterId);
            }
        }
    }

    private async Task StepAsync(InstanceZone instance, long now)
    {
        if (instance.Zone.Players.IsEmpty)
        {
            DestroyIfAbandoned(instance, now);
            return;
        }

        instance.EmptySince = 0;

        var timedOut = !instance.Cleared && !instance.Failed && now >= instance.EndsAt;
        var exitDue = instance.ExitAt > 0 && now >= instance.ExitAt;
        if (!timedOut && !exitDue)
        {
            return;
        }

        using var scope = scopes.CreateScope();
        var exits = scope.ServiceProvider.GetRequiredService<InstanceExitService>();

        if (timedOut)
        {
            await exits.FailAsync(instance);
        }
        else
        {
            await exits.ExitAllAsync(instance);
        }
    }

    /// <summary>
    /// Nobody inside: gone after the grace period, or right away once it is over (cleared / failed) and nobody may come
    /// back.
    /// </summary>
    private void DestroyIfAbandoned(InstanceZone instance, long now)
    {
        if (instance.EmptySince == 0)
        {
            instance.EmptySince = now;
        }

        var graceOver = now - instance.EmptySince >= EmptyGraceSeconds;
        var exitDue = instance.ExitAt > 0 && now >= instance.ExitAt;

        if (graceOver || exitDue)
        {
            Destroy(instance);
        }
    }
}
