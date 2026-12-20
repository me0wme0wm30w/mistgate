using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Stats;

/// <summary>
/// The exp booster ("Vigor", CHARACTER_EXPBOOSTER row 1): a pool of seconds (max EnergyTimeMax, 72 h) that is spent while
/// the character hunts. A kill starts spending (GAME_CLIENT_EXPBOOSTER_SPEND_START) and every kill while it runs gets
/// BoosterExpBonusRate / 10000 extra hunting EXP (_packet_s_gainexp.exp_booster_value); spending stops
/// (GAME_CLIENT_EXPBOOSTER_SPEND_END) EnergyTime_BoosterStop seconds after the last kill or when the pool is empty.
/// Vigor recharge items (CHARACTER_EXPBOOSTER_ITEM.EnergyTime_Charge) and gathering (EnergyTime_GatherCharge per gather,
/// at most EnergyTime_GatherMax per day) refill it (GAME_CLIENT_EXPBOOSTER_CHANGE_NOTIFY). Stored as GrowthKind.ExpBooster.
/// Restart: checkpoint; the seconds left of a pool being spent are written out by every checkpoint and on a graceful
/// stop, so the stored pool is never more than one checkpoint behind.
/// </summary>
public sealed class ExpBoosterRegistry(
    GameTables data,
    WorldService world,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ExpBoosterRegistry> log) : IRuntimeCheckpoint
{
    private const long DefaultMaxSeconds = 259200;
    private const int DefaultStopSeconds = 30;
    private const int RateDenominator = 10000;

    private sealed class State
    {
        public long Left;
        public bool Spending;
        public DateTime LastKill;
        public DateTime LastTick;
    }

    private readonly ConcurrentDictionary<long, State> _states = new();
    private int _started;

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private CsvRow? Row => data.Table("CHARACTER_EXPBOOSTER").Rows.FirstOrDefault();

    public long MaxSeconds => Row?.Long("EnergyTimeMax") is > 0 and var seconds ? seconds : DefaultMaxSeconds;

    public int BonusRate => Row?.Int("BoosterExpBonusRate") ?? 0;

    private int StopSeconds => Row?.Int("EnergyTime_BoosterStop") is > 0 and var seconds ? seconds : DefaultStopSeconds;

    /// <summary>Seconds a vigor item adds (CHARACTER_EXPBOOSTER_ITEM), 0 when the item is not one.</summary>
    public long ChargeOf(int itemId)
    {
        var chargeRow = data.Table("CHARACTER_EXPBOOSTER_ITEM").Find("ItemId", itemId);

        return chargeRow?.Long("EnergyTime_Charge") ?? 0;
    }

    /// <summary>Seconds left (loads the stored value on first use).</summary>
    public async Task<long> LeftAsync(long characterId)
    {
        var state = await StateAsync(characterId);

        return state.Left;
    }

    /// <summary>
    /// Add vigor seconds (item use or gathering). Returns 0, or ITEM_USE_FAIL_EXP_BOOSTER_TIME_FULL when the pool is already
    /// full (items) / CHARACTER_EXP_BOOSTER_CHANGE_FAIL_FULL_GATHER_TIME when today's gather charge is used up.
    /// </summary>
    public async Task<int> ChargeAsync(long characterId, long seconds, bool fromItem)
    {
        var state = await StateAsync(characterId);

        long added;
        lock (state)
        {
            if (state.Left >= MaxSeconds)
            {
                return (int)PacketError.ItemUseFailExpBoosterTimeFull;
            }

            added = Math.Min(seconds, MaxSeconds - state.Left);
            state.Left += added;
        }

        await SaveAsync(characterId, state, fromItem ? 0 : added);

        var notify = new GAME_CLIENT_EXPBOOSTER_CHANGE_NOTIFY
        {
            ExpBoosterLeftTime = (uint)state.Left,
            AddExpBoosterTime = (uint)added,
            IsItemUse = fromItem,
            Result = 0,
        };
        await SendAsync(characterId, PacketType.GameClientExpboosterChangeNotify, notify);

        return 0;
    }

    /// <summary>Gathering refill (EnergyTime_GatherCharge per gather, capped at EnergyTime_GatherMax per day).</summary>
    public async Task<int> ChargeFromGatherAsync(long characterId)
    {
        var perGather = Row?.Long("EnergyTime_GatherCharge") ?? 0;
        var dailyMax = Row?.Long("EnergyTime_GatherMax") ?? 0;
        if (perGather <= 0)
        {
            return 0;
        }

        await using var scope = scopes.CreateAsyncScope();
        var growthService = scope.ServiceProvider.GetRequiredService<GrowthService>();
        var booster = await growthService.GetAsync(characterId, GrowthKind.ExpBooster, 0);

        // Grade holds the day of the gather counter and Level the seconds gathered that day.
        var today = int.Parse(Now.ToString("yyyyMMdd"));
        if (booster.Grade != today)
        {
            booster.Grade = today;
            booster.Level = 0;
        }

        if (dailyMax > 0 && booster.Level >= dailyMax)
        {
            return (int)PacketError.CharacterExpBoosterChangeFailFullGatherTime;
        }

        await scope.ServiceProvider.GetRequiredService<GameDbContext>().SaveChangesAsync();

        var seconds = dailyMax > 0 ? Math.Min(perGather, dailyMax - booster.Level) : perGather;

        return await ChargeAsync(characterId, seconds, fromItem: false);
    }

    /// <summary>
    /// A hunting kill: starts / keeps spending and returns the booster's extra EXP for <paramref name="exp"/> (0 when empty).
    /// </summary>
    public async Task<long> OnKillAsync(long characterId, long exp)
    {
        var state = await StateAsync(characterId);

        bool starting;
        lock (state)
        {
            if (state.Left <= 0)
            {
                return 0;
            }

            starting = !state.Spending;
            state.Spending = true;
            state.LastKill = Now;

            if (starting)
            {
                state.LastTick = state.LastKill;
            }
        }

        if (starting)
        {
            var spendStart = new GAME_CLIENT_EXPBOOSTER_SPEND_START { ExpBoosterLeftTime = (uint)state.Left };
            await SendAsync(characterId, PacketType.GameClientExpboosterSpendStart, spendStart);

            if (Interlocked.Exchange(ref _started, 1) == 0)
            {
                _ = Task.Run(LoopAsync);
            }
        }

        return exp * BonusRate / RateDenominator;
    }

    private async Task<State> StateAsync(long characterId)
    {
        if (_states.TryGetValue(characterId, out var cached))
        {
            return cached;
        }

        long left = 0;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var growthService = scope.ServiceProvider.GetRequiredService<GrowthService>();
            var stored = await growthService.FindAsync(characterId, GrowthKind.ExpBooster, 0);
            left = stored?.Exp ?? 0;
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "exp booster: load of {Cid} failed", characterId);
        }

        return _states.GetOrAdd(characterId, _ => new State { Left = Math.Clamp(left, 0, MaxSeconds) });
    }

    private async Task LoopAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), time);

        while (await timer.WaitForNextTickAsync())
        {
            foreach (var (characterId, state) in _states.ToArray())
            {
                try
                {
                    await TickAsync(characterId, state);
                }
                catch (Exception exception)
                {
                    log.LogDebug(exception, "exp booster: tick of {Cid} failed", characterId);
                }
            }
        }
    }

    private async Task TickAsync(long characterId, State state)
    {
        var now = Now;

        bool stopped;
        lock (state)
        {
            if (!state.Spending)
            {
                return;
            }

            var online = world.Find(characterId) is not null;
            Spend(state, now);

            stopped = !online || state.Left <= 0 || (now - state.LastKill).TotalSeconds >= StopSeconds;
            if (stopped)
            {
                state.Spending = false;
            }
        }

        if (!stopped)
        {
            return;
        }

        await SaveAsync(characterId, state, 0);

        var spendEnd = new GAME_CLIENT_EXPBOOSTER_SPEND_END { ExpBoosterLeftTime = (uint)state.Left };
        await SendAsync(characterId, PacketType.GameClientExpboosterSpendEnd, spendEnd);

        if (world.Find(characterId) is null)
        {
            _states.TryRemove(characterId, out _);
        }
    }

    /// <summary>Write the pools being spent (their seconds left so far).</summary>
    public async Task CheckpointAsync()
    {
        var now = Now;

        foreach (var (characterId, state) in _states.ToArray())
        {
            lock (state)
            {
                if (!state.Spending)
                {
                    continue;
                }

                Spend(state, now);
            }

            await SaveAsync(characterId, state, 0);
        }
    }

    /// <summary>Take the whole seconds elapsed since the last step off the pool. The caller holds the state lock.</summary>
    private static void Spend(State state, DateTime now)
    {
        var elapsedSeconds = (long)(now - state.LastTick).TotalSeconds;
        state.Left = Math.Max(0, state.Left - elapsedSeconds);
        state.LastTick = state.LastTick.AddSeconds(elapsedSeconds);
    }

    private async Task SaveAsync(long characterId, State state, long gathered)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var growthService = scope.ServiceProvider.GetRequiredService<GrowthService>();
            var booster = await growthService.GetAsync(characterId, GrowthKind.ExpBooster, 0);

            booster.Exp = state.Left;
            if (gathered > 0)
            {
                booster.Level += (int)gathered;
            }

            await scope.ServiceProvider.GetRequiredService<GameDbContext>().SaveChangesAsync();
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "exp booster: save of {Cid} failed", characterId);
        }
    }

    private async Task SendAsync(long characterId, PacketType id, IMessage message)
    {
        if (world.Find(characterId) is not { } player)
        {
            return;
        }

        try
        {
            await player.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch
        {
            // The session is gone; nothing to tell.
        }
    }
}
