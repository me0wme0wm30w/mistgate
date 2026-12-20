using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Stats;

/// <summary>
/// Stat-driven HP/MP regeneration for online players. Every <see cref="TickSeconds"/> a living player recovers
/// HpRecovery + MaxHp * RatioMaxHPPerRecovery / 10000 HP and ManaRecovery + MaxMana * RatioMaxMPPerRecovery / 10000 MP
/// (STATUS 3/5 and 8/10, from CLASS + gear) and its dragon rage gauge recovers its <see cref="RageRule.PerTick"/> (the
/// rule of the stage it stands on: Dead Valley has its own, see <see cref="RageRulesRegistry"/>). Changes go out as
/// GAME_CLIENT_CHANGE_INFO to the player and its observers, and to its party members in the zone; vitals (rage included)
/// are written back to the database every <see cref="PersistEveryTicks"/> ticks. HP lives on <see cref="PlayerEntity.Hp"/>
/// (shared with combat); mana lives here. The timer starts with the first registration.
/// Restart: checkpoint; HP and MP are written every few ticks and when the drain saves every player.
/// </summary>
public sealed class VitalsRegenRegistry(
    WorldService world,
    RageRulesRegistry rages,
    PartyMemberNotifyRegistry party,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<VitalsRegenRegistry> log)
{
    public const int TickSeconds = 5;
    public const int PersistEveryTicks = 6;

    /// <summary>
    /// _packet_s_change_info.type for a user: 1 = PC (client: 1 PC incl. self, 2 NPC/monster, else ignored).
    /// </summary>
    public const int ChangeInfoTypeUser = EntityTypes.User;

    private const int RatioDenominator = 10000;

    public sealed class Entry
    {
        public int MaxHp { get; set; }
        public int MaxMana { get; set; }
        public int Mana { get; set; }
        public int Vigor { get; set; }
        public long HpPerTick { get; set; }
        public long ManaPerTick { get; set; }

        /// <summary>
        /// Dragon rage gauge (filled by fighting and by its recovery, spent by the class Ultimate), its maximum and its
        /// recovery per tick under the rule of <see cref="RageStageId"/>.
        /// </summary>
        public int Rage { get; set; }
        public int MaxRage { get; set; }
        public int RagePerTick { get; set; }
        public int RageStageId { get; set; }

        /// <summary>The character's latest stats (class and rage stats for the rage rule).</summary>
        public CharacterStats? Stats { get; set; }

        /// <summary>Rage last sent to the client (the regen tick sends a changed gauge).</summary>
        public int SentRage { get; set; }
    }

    private readonly ConcurrentDictionary<long, Entry> _entries = new();
    private int _started;
    private long _ticks;

    /// <summary>
    /// Record the latest maxima / regen rates of a character standing on <paramref name="stageId"/> (called by every stats
    /// refresh); the rage gauge is taken from <paramref name="rage"/> only when the character starts being tracked.
    /// </summary>
    public void Update(long characterId, CharacterStats stats, int mana, int vigor, int rage = 0, int stageId = 0)
    {
        var added = false;
        var entry = _entries.GetOrAdd(characterId, _ =>
        {
            added = true;
            return new Entry();
        });

        entry.Stats = stats;
        entry.Rage = added ? rage : entry.Rage;
        ApplyRageRule(entry, stageId);
        entry.SentRage = added ? entry.Rage : entry.SentRage;

        entry.MaxHp = stats.MaxHp;
        entry.MaxMana = stats.MaxMana;
        entry.Mana = Math.Clamp(mana, 0, stats.MaxMana);
        entry.Vigor = vigor;
        entry.HpPerTick = stats.HpRecovery
                          + stats.MaxHp * stats.Get(StatusId.RatioMaxHpPerRecovery) / RatioDenominator;
        entry.ManaPerTick = stats.ManaRecovery
                            + stats.MaxMana * stats.Get(StatusId.RatioMaxMpPerRecovery) / RatioDenominator;

        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _ = Task.Run(LoopAsync);
        }
    }

    public Entry? Find(long characterId) => _entries.GetValueOrDefault(characterId);

    /// <summary>
    /// The rage rule of <paramref name="stageId"/> for the entry's character (entering or leaving Dead Valley changes it);
    /// the gauge is kept within the new maximum.
    /// </summary>
    public void ApplyRageRule(Entry entry, int stageId)
    {
        var rule = entry.Stats is { } stats ? rages.For(stats.ClassId, stageId, stats) : RageRule.None;

        lock (entry)
        {
            entry.RageStageId = stageId;
            entry.MaxRage = rule.MaxRage;
            entry.RagePerTick = rule.PerTick;
            entry.Rage = Math.Clamp(entry.Rage, 0, entry.MaxRage);
        }
    }

    /// <summary>Current mana of an online character (null when unknown).</summary>
    public int? Mana(long characterId)
    {
        return _entries.TryGetValue(characterId, out var entry) ? entry.Mana : null;
    }

    /// <summary>Spend mana (skills); false when not enough.</summary>
    public bool TrySpendMana(long characterId, int amount)
    {
        if (!_entries.TryGetValue(characterId, out var entry))
        {
            return true;
        }

        lock (entry)
        {
            if (entry.Mana < amount)
            {
                return false;
            }

            entry.Mana -= amount;

            return true;
        }
    }

    /// <summary>Spend dragon rage (the class Ultimate); false when the gauge holds less. Untracked characters pass.</summary>
    public bool TrySpendRage(long characterId, int amount)
    {
        if (!_entries.TryGetValue(characterId, out var entry))
        {
            return true;
        }

        lock (entry)
        {
            if (entry.Rage < amount)
            {
                return false;
            }

            entry.Rage -= amount;

            return true;
        }
    }

    /// <summary>Fill (or drain) the rage gauge, clamped to 0..MaxRage; returns the new value, null when untracked.</summary>
    public int? AddRage(long characterId, int delta)
    {
        if (!_entries.TryGetValue(characterId, out var entry))
        {
            return null;
        }

        lock (entry)
        {
            entry.Rage = (int)Math.Clamp((long)entry.Rage + delta, 0, entry.MaxRage);

            return entry.Rage;
        }
    }

    /// <summary>
    /// Change mana by <paramref name="delta"/> (clamped to 0..max); returns the new value, null when untracked.
    /// </summary>
    public int? AddMana(long characterId, int delta)
    {
        if (!_entries.TryGetValue(characterId, out var entry))
        {
            return null;
        }

        lock (entry)
        {
            entry.Mana = (int)Math.Clamp((long)entry.Mana + delta, 0, Math.Max(0, entry.MaxMana));

            return entry.Mana;
        }
    }

    /// <summary>
    /// Push a player's current HP / MP / vigor (GAME_CLIENT_CHANGE_INFO) to it and its observers (potions, buffs, skill
    /// costs).
    /// </summary>
    public async Task PushAsync(PlayerEntity player, int reason = 0)
    {
        var entry = _entries.GetValueOrDefault(player.CharacterId);
        var changeInfo = new _packet_s_change_info
        {
            Uid = (ulong)player.CharacterId,
            Hp = (uint)Math.Max(0, player.Hp),
            Mana = (uint)Math.Max(0, entry?.Mana ?? 0),
            Vigor = (uint)Math.Max(0, entry?.Vigor ?? 0),
            Type = ChangeInfoTypeUser,
            ChangeReason = reason,
            MaxHp = (uint)Math.Max(0, player.MaxHp),
            MaxMana = (uint)Math.Max(0, entry?.MaxMana ?? 0),
            Rage = (uint)Math.Max(0, entry?.Rage ?? 0),
        };

        if (entry is not null)
        {
            entry.SentRage = entry.Rage;
        }

        await SendChangeInfoAsync(player, changeInfo);
    }

    public void Forget(long characterId) => _entries.TryRemove(characterId, out _);

    /// <summary>Write online players' HP/MP back to their characters.</summary>
    public async Task PersistAsync()
    {
        var online = world.Online
            .Where(player => _entries.ContainsKey(player.CharacterId))
            .ToDictionary(player => player.CharacterId);
        if (online.Count == 0)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        var characterIds = online.Keys.ToList();
        var characters = await db.Characters.Where(character => characterIds.Contains(character.Id)).ToListAsync();

        foreach (var character in characters)
        {
            character.Vitals.Hp = Math.Max(0, online[character.Id].Hp);

            if (_entries.TryGetValue(character.Id, out var entry))
            {
                character.Vitals.Mana = entry.Mana;
                character.Vitals.Rage = entry.Rage;
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Save one leaving player's live HP/MP/rage immediately; a player leaving the game (<paramref name="stopTracking"/>)
    /// is no longer tracked, one changing zones keeps regenerating.
    /// </summary>
    public async Task PersistOneAsync(PlayerEntity player, bool stopTracking = true)
    {
        Entry? entry;
        if (stopTracking)
        {
            _entries.TryRemove(player.CharacterId, out entry);
        }
        else
        {
            entry = Find(player.CharacterId);
        }

        if (entry is null)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();

        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == player.CharacterId);
        if (character is null)
        {
            return;
        }

        character.Vitals.Hp = Math.Max(0, player.Hp);
        character.Vitals.Mana = entry.Mana;
        character.Vitals.Rage = entry.Rage;

        await db.SaveChangesAsync();
    }

    private async Task LoopAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(TickSeconds), time);

        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await TickAsync();
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "vitals regen tick failed");
            }
        }
    }

    /// <summary>One regeneration step for every living tracked player (the clock runs it every <see cref="TickSeconds"/>).</summary>
    public async Task TickAsync()
    {
        foreach (var player in world.Online.ToList())
        {
            if (!_entries.TryGetValue(player.CharacterId, out var entry) || player.Hp <= 0)
            {
                continue;
            }

            await RegenerateAsync(player, entry);
        }

        if (++_ticks % PersistEveryTicks == 0)
        {
            await PersistAsync();
        }
    }

    private async Task RegenerateAsync(PlayerEntity player, Entry entry)
    {
        if (entry.MaxHp > 0 && player.MaxHp != entry.MaxHp)
        {
            player.MaxHp = entry.MaxHp;
        }

        if (player.StageId != entry.RageStageId)
        {
            ApplyRageRule(entry, player.StageId);
        }

        var hpBefore = player.Hp;
        var hp = player.Heal(entry.HpPerTick);

        int mana;
        int manaBefore;
        lock (entry)
        {
            manaBefore = entry.Mana;
            mana = (int)Math.Min(entry.MaxMana, entry.Mana + Math.Max(0, entry.ManaPerTick));
            entry.Mana = mana;
            entry.Rage = (int)Math.Min(entry.MaxRage, (long)entry.Rage + entry.RagePerTick);
        }

        if (hp == hpBefore && mana == manaBefore && entry.Rage == entry.SentRage)
        {
            return;
        }

        entry.SentRage = entry.Rage;

        var changeInfo = new _packet_s_change_info
        {
            Uid = (ulong)player.CharacterId,
            Hp = (uint)hp,
            Mana = (uint)mana,
            Vigor = (uint)Math.Max(0, entry.Vigor),
            Type = ChangeInfoTypeUser,
            MaxHp = (uint)player.MaxHp,
            MaxMana = (uint)entry.MaxMana,
            Rage = (uint)Math.Max(0, entry.Rage),
        };

        await SendChangeInfoAsync(player, changeInfo);
    }

    private async Task SendChangeInfoAsync(PlayerEntity player, _packet_s_change_info changeInfo)
    {
        try
        {
            await player.Session.SendAsync((ushort)PacketType.GameClientChangeInfo, changeInfo.ToByteArray());
        }
        catch
        {
            // The session is gone; observers still get the broadcast.
        }

        await world.BroadcastAsync(player, PacketType.GameClientChangeInfo, changeInfo);
        await party.VitalsAsync(player, changeInfo);
    }
}
