using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// The appearance schedule of running Dead Valley battles (<see cref="DeadValleyWaveRulesRegistry"/>), checked every
/// second (started with the first battle):
///  - when a moment's battle time left is reached, its bosses appear at their markers, every fighter gets its minimap
///    icon (GAME_CLIENT_MINIMAP_OBJECT_ADD) and its notice (GAME_CLIENT_SYSTEM_MESSAGE); an earlier icon of the same kind
///    gives way to it (GAME_CLIENT_MINIMAP_OBJECT_DEL: the Great Lightning Circle icon of a phase that passed);
///  - a moment's icon goes (GAME_CLIENT_MINIMAP_OBJECT_DEL) once all of its bosses are dead;
///  - a fighter joining a running battle is shown the icons on the map;
///  - from the start of the battle a Cintamani Stone stands on every stone spot, replaced when destroyed until the battle
///    time is over (<see cref="DeadValleyStoneRegistry"/>);
///  - the Great Lightning Circle takes its step every second (<see cref="DeadValleyLightningRegistry"/>).
/// A new battle in a zone runs its moments from the start again; the stones standing in the zone carry over to it. The
/// wave bosses and the lightning of a battle that is gone (dropped or replaced) leave the zone, and so do its icons.
/// Restart: snapshot; a restored battle carries on from its last check (moments due while the server was down come when
/// it is back), its icons stay and its living bosses stand again with their health once its valley zone is up again
/// while its battle time runs; stones stand again at once. A saved schedule is taken up only by its own battle (same
/// valley zone, same end) and dropped once that battle is gone.
/// </summary>
public sealed class DeadValleyWaveRegistry(
    DeadValleyBattleRegistry battles,
    DeadValleyWaveRulesRegistry waveRules,
    DeadValleyLightningRegistry lightning,
    DeadValleyStoneRegistry stones,
    MonsterAiRegistry monsters,
    WorldService world,
    TimeProvider time,
    ILogger<DeadValleyWaveRegistry> log) : ISnapshotState<List<SavedDeadValleyWaves>>
{
    private const string Source = "dead valley";

    private static readonly TimeSpan NoRespawn = MonsterSpawnPoint.NoRespawn;

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<long, DeadValleyWaveState> _states = new();
    private readonly ConcurrentDictionary<long, SavedDeadValleyWaves> _saved = new();
    private int _started;

    public string StateKey => "deadvalley.waves";

    public List<SavedDeadValleyWaves> Capture()
    {
        var running = _states
            .Where(entry => entry.Value.Battle is { } followed && battles.Battles.Contains(followed))
            .Select(entry => Save(entry.Key, entry.Value));
        var waiting = _saved.Values.Where(saved => !_states.ContainsKey(saved.ZoneUid) && StillRunning(saved));

        return running.Concat(waiting).ToList();
    }

    public Task RestoreAsync(List<SavedDeadValleyWaves> snapshot)
    {
        foreach (var saved in snapshot)
        {
            _saved[saved.ZoneUid] = saved;
        }

        return Task.CompletedTask;
    }

    /// <summary>Minimap icons (DEAD_VALLEY_PROGRESS row ids) of the moments already reached with this much time left.</summary>
    public IEnumerable<int> PlacedIcons(int infoId, long remaining) =>
        waveRules.Waves(infoId).Where(wave => wave.RemainingSeconds >= remaining).Select(wave => wave.RowId);

    /// <summary>The icons on the map of the battle in the zone; null before the schedule first checked the battle.</summary>
    public IReadOnlyList<int>? Icons(long zoneUid)
    {
        if (!_states.TryGetValue(zoneUid, out var state) || state.Battle is not { } followed || !battles.Battles.Contains(followed))
        {
            return null;
        }

        lock (state)
        {
            return state.Icons.ToList();
        }
    }

    /// <summary>A fighter joined the battle in the zone: it is shown the icons on the map.</summary>
    public async Task ShowIconsAsync(long zoneUid, PlayerEntity player)
    {
        if (Icons(zoneUid) is not { Count: > 0 } icons)
        {
            return;
        }

        var shown = new GAME_CLIENT_MINIMAP_OBJECT_ADD();
        shown.ObjectIdList.AddRange(icons);
        await player.SendToAsync(PacketType.GameClientMinimapObjectAdd, shown);
    }

    /// <summary>Start the schedule check (idempotent).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        _ = Task.Run(RunAsync);
    }

    /// <summary>One check of every running battle at <paramref name="now"/> (unix seconds).</summary>
    public async Task TickAsync(long now)
    {
        var running = battles.Battles.Where(battle => battle.EndsAt > 0).ToList();

        foreach (var gone in _states.Keys.Where(zoneUid => world.FindZone(zoneUid) is null).ToList())
        {
            _states.TryRemove(gone, out _);
            await lightning.EndAsync(gone, null);
        }

        var over = _states.Where(entry => entry.Value.Battle is { } followed && !running.Contains(followed)).ToList();
        foreach (var (zoneUid, state) in over)
        {
            await DismissAsync(zoneUid, state);
        }

        foreach (var stale in _saved.Values.Where(saved => !StillRunning(saved)).ToList())
        {
            _saved.TryRemove(stale.ZoneUid, out _);
        }

        foreach (var battle in running)
        {
            if (world.FindZone(battle.ZoneUid) is not { } zone)
            {
                continue;
            }

            var remaining = battle.Remaining(now);
            var state = await StateAsync(battle, zone, remaining);

            await RunMomentsAsync(battle, zone, state, remaining);
            await ClearBeatenAsync(battle, zone, state);
            await lightning.TickAsync(battle, zone, remaining);

            if (remaining > 0)
            {
                await stones.KeepAsync(zone, state, DateTimeOffset.FromUnixTimeSeconds(now).UtcDateTime);
            }
        }
    }

    /// <summary>The battle the zone's schedule follows is gone: its wave bosses, icons and lightning leave the zone.</summary>
    private async Task DismissAsync(long zoneUid, DeadValleyWaveState state)
    {
        var zone = world.FindZone(zoneUid);
        await lightning.EndAsync(zoneUid, zone);

        List<ulong> standing;
        lock (state)
        {
            standing = state.Bosses.Values.SelectMany(uids => uids).ToList();
            state.Bosses.Clear();
            state.Icons.Clear();
        }

        if (zone is null)
        {
            return;
        }

        foreach (var uid in standing)
        {
            await monsters.DespawnAsync(zone, uid);
        }
    }

    /// <summary>A saved schedule whose battle (same zone, same end) is still running.</summary>
    private bool StillRunning(SavedDeadValleyWaves saved) =>
        battles.Battles.Any(battle => battle.ZoneUid == saved.ZoneUid && battle.EndsAt == saved.EndsAt);

    /// <summary>
    /// The zone's schedule state following the battle: as it is, or switched to a new battle (the last one dismissed),
    /// from the saved schedule of that battle with its living bosses back, or from the start.
    /// </summary>
    private async Task<DeadValleyWaveState> StateAsync(DeadValleyBattle battle, Zone zone, long remaining)
    {
        var state = _states.GetOrAdd(zone.Uid, _ => new DeadValleyWaveState(remaining + 1));
        if (ReferenceEquals(state.Battle, battle))
        {
            return state;
        }

        if (state.Battle is not null)
        {
            await DismissAsync(zone.Uid, state);
        }

        if (!_saved.TryRemove(zone.Uid, out var saved) || saved.EndsAt != battle.EndsAt)
        {
            lock (state)
            {
                state.Follow(battle, remaining + 1);
            }

            return state;
        }

        lock (state)
        {
            state.Follow(battle, saved.LastRemaining);
            state.Icons.AddRange(saved.Icons);
        }

        var restored = remaining > 0 ? await RestoreBossesAsync(zone, saved.Bosses) : [];

        // a boss moment none of whose bosses stands again has no icon any more
        var beaten = waveRules.Waves(battle.InfoId)
            .Where(wave => wave.Bosses.Count > 0 && !restored.ContainsKey(wave.RowId))
            .Select(wave => wave.RowId)
            .ToHashSet();

        lock (state)
        {
            foreach (var (rowId, uids) in restored)
            {
                state.Bosses[rowId] = uids;
            }

            state.Icons.RemoveAll(beaten.Contains);
        }

        return state;
    }

    /// <summary>The bosses alive at the restart stand again at their markers with their health (monster uids by moment).</summary>
    private async Task<Dictionary<int, List<ulong>>> RestoreBossesAsync(Zone zone, List<SavedDeadValleyBoss> bosses)
    {
        var restored = new Dictionary<int, List<ulong>>();

        foreach (var boss in bosses)
        {
            var marker = new MonsterSpawnPoint(zone.StageId, boss.MonsterId, boss.X, boss.Y, boss.Z, 0, 1, NoRespawn, Source);
            if (await monsters.SpawnAsync(zone, marker, boss.Hp) is not { } back)
            {
                continue;
            }

            restored.TryAdd(boss.RowId, []);
            restored[boss.RowId].Add(back.Uid);
        }

        log.LogInformation("dead valley: zone {Zone} schedule restored with {Bosses} bosses", zone.Uid, bosses.Count);

        return restored;
    }

    private async Task RunMomentsAsync(DeadValleyBattle battle, Zone zone, DeadValleyWaveState state, long remaining)
    {
        if (remaining <= 0)
        {
            return;
        }

        var due = waveRules.Waves(battle.InfoId)
            .Where(wave => wave.RemainingSeconds < state.LastRemaining && wave.RemainingSeconds >= remaining)
            .ToList();
        state.LastRemaining = Math.Min(state.LastRemaining, remaining);

        foreach (var wave in due)
        {
            var bosses = new List<ulong>();
            foreach (var boss in wave.Bosses)
            {
                if (await monsters.SpawnAsync(zone, boss) is { } spawned)
                {
                    bosses.Add(spawned.Uid);
                }
            }

            await PlaceIconAsync(battle, state, wave, bosses);

            if (wave.MessageId > 0)
            {
                var notice = new GAME_CLIENT_SYSTEM_MESSAGE { MessageStringId = wave.MessageId };
                await battles.SendToBattleAsync(battle, PacketType.GameClientSystemMessage, notice);
            }

            log.LogInformation("dead valley: zone {Zone} moment {Row} ({Bosses} bosses)", zone.Uid, wave.RowId, wave.Bosses.Count);
        }
    }

    /// <summary>The moment's icon replaces the icons of the same kind already shown, and its bosses are watched.</summary>
    private async Task PlaceIconAsync(DeadValleyBattle battle, DeadValleyWaveState state, DeadValleyWave wave, List<ulong> bosses)
    {
        var sameKind = waveRules.Waves(battle.InfoId)
            .Where(other => other.IconId == wave.IconId && other.RowId != wave.RowId)
            .Select(other => other.RowId)
            .ToHashSet();

        List<int> replaced;
        lock (state)
        {
            replaced = state.Icons.Where(sameKind.Contains).ToList();
            state.Icons.RemoveAll(sameKind.Contains);
            state.Icons.Add(wave.RowId);

            if (bosses.Count > 0)
            {
                state.Bosses[wave.RowId] = bosses;
            }
        }

        await RemoveIconsAsync(battle, replaced);

        var icon = new GAME_CLIENT_MINIMAP_OBJECT_ADD();
        icon.ObjectIdList.Add(wave.RowId);
        await battles.SendToBattleAsync(battle, PacketType.GameClientMinimapObjectAdd, icon);
    }

    /// <summary>The icon of a moment whose bosses are all dead goes.</summary>
    private async Task ClearBeatenAsync(DeadValleyBattle battle, Zone zone, DeadValleyWaveState state)
    {
        List<int> beaten;
        lock (state)
        {
            beaten = state.Bosses
                .Where(moment => moment.Value.All(uid => zone.Monsters.GetValueOrDefault(uid) is null or { Dead: true }))
                .Select(moment => moment.Key)
                .ToList();

            foreach (var rowId in beaten)
            {
                state.Bosses.Remove(rowId);
                state.Icons.Remove(rowId);
            }
        }

        await RemoveIconsAsync(battle, beaten);
    }

    private async Task RemoveIconsAsync(DeadValleyBattle battle, List<int> rowIds)
    {
        if (rowIds.Count == 0)
        {
            return;
        }

        var gone = new GAME_CLIENT_MINIMAP_OBJECT_DEL();
        gone.ObjectIdList.AddRange(rowIds);
        await battles.SendToBattleAsync(battle, PacketType.GameClientMinimapObjectDel, gone);
    }

    /// <summary>The state as saved: the icons and the living bosses at their markers with their health.</summary>
    private SavedDeadValleyWaves Save(long zoneUid, DeadValleyWaveState state)
    {
        var zone = world.FindZone(zoneUid);

        lock (state)
        {
            var bosses = state.Bosses
                .SelectMany(moment => moment.Value.Select(uid => (RowId: moment.Key, Uid: uid)))
                .Select(boss => (boss.RowId, Monster: zone?.Monsters.GetValueOrDefault(boss.Uid)))
                .Where(boss => boss.Monster is { Dead: false })
                .Select(boss => new SavedDeadValleyBoss(
                    boss.RowId,
                    boss.Monster!.MonsterId,
                    boss.Monster.Spawn.X,
                    boss.Monster.Spawn.Y,
                    boss.Monster.Spawn.Z,
                    boss.Monster.Hp))
                .ToList();

            return new SavedDeadValleyWaves(zoneUid, state.Battle?.EndsAt ?? 0, state.LastRemaining, state.Icons.ToList(), bosses);
        }
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);
        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await TickAsync(UnixTime.Now);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "dead valley: appearance schedule check failed");
            }
        }
    }
}
