using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Runtime;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Dungeon tickets (DUNGEON_TICKET / DUNGEON_TICKET_CHARGE) and the timed ticket dungeons (secret peak, magic square,
/// black dragon lair, dead valley). Ticket counts, the current stay (dungeon + exit time) and clear counts persist
/// as ContentProgress rows; the actual stage change goes through <see cref="WarpService"/>.
/// </summary>
public sealed class DungeonService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    ServerDrainRegistry drain)
{
    /// <summary>DungeonStay keys.</summary>
    public const int Secret = 1, MagicSquare = 2, BlackDragon = 3, DeadValley = 4;

    /// <summary>Clear-count key of INSTANCE_DUNGEON_INFO dungeons (InstanceService).</summary>
    public const int Instance = 5;

    /// <summary>NeedEnterType value meaning "costs dungeon tickets of type NeedEnterTypeSub".</summary>
    public const int EnterByTicket = 3;

    private const int DailyResetType = 1;
    private const int MaxExtensions = 3;
    private const int MinExtensionSeconds = 60;

    /// <summary>Clear-count keys are content * this + dungeon id.</summary>
    private const long ClearKeyStride = 100000000L;

    public IReadOnlyList<CsvRow> TicketDefs => data.Table("DUNGEON_TICKET").Rows;

    public CsvRow? TicketDef(long type) => data.Table("DUNGEON_TICKET").Find("DungeonTicketId", type);

    /// <summary>Most recent daily reset moment (ResetTimeHour:ResetTimeMin UTC) at or before now.</summary>
    public static long LastReset(CsvRow definition)
    {
        var now = DateTimeOffset.UtcNow;
        var hour = Math.Clamp(definition.Int("ResetTimeHour"), 0, 23);
        var minute = Math.Clamp(definition.Int("ResetTimeMin"), 0, 59);

        var reset = new DateTimeOffset(now.Year, now.Month, now.Day, hour, minute, 0, TimeSpan.Zero);
        if (reset > now)
        {
            reset = reset.AddDays(-1);
        }

        return reset.ToUnixTimeSeconds();
    }

    /// <summary>Ticket row of a type, refilled to DefaultMax after the daily reset (ResetType 1).</summary>
    public async Task<ContentProgress?> TicketAsync(long characterId, long type)
    {
        var definition = TicketDef(type);
        if (definition is null)
        {
            return null;
        }

        var ticket = await progress.FindAsync(characterId, ContentKinds.DungeonTicket, type);
        if (ticket is null)
        {
            ticket = await progress.GetAsync(characterId, ContentKinds.DungeonTicket, type);
            ticket.Value = definition.Int("DefaultMax");
            ticket.Time = UnixTime.Now;
        }
        else if (definition.Int("ResetType") == DailyResetType && ticket.Time < LastReset(definition))
        {
            ticket.Value = Math.Max(ticket.Value, definition.Int("DefaultMax"));
            ticket.Value2 = 0;
            ticket.Time = UnixTime.Now;
        }

        ContentProgressService.Touch(ticket);

        return ticket;
    }

    public _dungeon_ticket_info View(CsvRow definition, ContentProgress ticket)
    {
        return new _dungeon_ticket_info
        {
            TicketType = definition.Int("DungeonTicketId"),
            TicketCount = (int)ticket.Value,
            TicketMax = definition.Int("DefaultMax"),
            TicketBuyCount = (int)ticket.Value2,
            LastUpdateTime = (ulong)ticket.Time,
        };
    }

    public async Task<_dungeon_ticket_info?> TicketViewAsync(long characterId, long type)
    {
        var definition = TicketDef(type);
        var ticket = await TicketAsync(characterId, type);

        return definition is null || ticket is null ? null : View(definition, ticket);
    }

    public async Task<List<_dungeon_ticket_info>> AllTicketsAsync(long characterId)
    {
        var views = new List<_dungeon_ticket_info>();
        foreach (var definition in TicketDefs)
        {
            var view = await TicketViewAsync(characterId, definition.Int("DungeonTicketId"));
            if (view is not null)
            {
                views.Add(view);
            }
        }

        await progress.SaveAsync();

        return views;
    }

    /// <summary>Add one ticket: with the ticket item (<paramref name="useItem"/>) or by paying DUNGEON_TICKET_CHARGE for the n-th charge today.</summary>
    public async Task<(int Result, RewardBag Bag, _dungeon_ticket_info? Info)> ChargeAsync(long characterId, long type, bool useItem)
    {
        var bag = new RewardBag();

        var definition = TicketDef(type);
        var ticket = await TicketAsync(characterId, type);
        if (definition is null || ticket is null)
        {
            return ((int)PacketError.DungeonTicketCahrgeFailWrongType, bag, null);
        }

        var max = definition.Int("LimitUserMax");
        if (max > 0 && ticket.Value >= max)
        {
            return ((int)PacketError.DungeonTicketCahrgeFailOverCount, bag, View(definition, ticket));
        }

        var error = useItem
            ? await ChargeWithItemAsync(characterId, definition, bag)
            : await ChargeWithMoneyAsync(characterId, definition, ticket, bag);

        if (error != 0)
        {
            return (error, bag, View(definition, ticket));
        }

        ticket.Value++;
        ContentProgressService.Touch(ticket);
        await rewards.SaveAsync();

        return (0, bag, View(definition, ticket));
    }

    /// <summary>Spend <paramref name="count"/> tickets of a type (falls back to the ticket item). False when not enough.</summary>
    public async Task<bool> UseTicketAsync(long characterId, long type, int count, RewardBag bag)
    {
        var definition = TicketDef(type);
        var ticket = await TicketAsync(characterId, type);
        if (definition is null || ticket is null)
        {
            return count <= 0;
        }

        if (ticket.Value >= count)
        {
            ticket.Value -= count;
            ContentProgressService.Touch(ticket);
            return true;
        }

        return await rewards.SpendAsync(characterId, definition.Long("TicketItemId"), count, bag);
    }

    public Task<ContentProgress?> StayAsync(long characterId, int content)
    {
        return progress.FindAsync(characterId, ContentKinds.DungeonStay, content);
    }

    /// <summary>Enter a timed dungeon: level/item/ticket checks, then the stay row (Value = dungeon id, Value2 = stage, Time = exit time).</summary>
    public async Task<(int Result, RewardBag Bag, ContentProgress? Stay)> EnterAsync(
        long characterId,
        int content,
        long dungeonId,
        int stageId,
        int needType,
        long needSub,
        int needCount,
        long needItem,
        int needItemCount,
        int minLevel,
        int timerSeconds)
    {
        var bag = new RewardBag();

        if (drain.EntryRefusal is not 0 and var refusal)
        {
            return (refusal, bag, null);
        }

        if (minLevel > 0 && await rewards.LevelAsync(characterId) < minLevel)
        {
            return ((int)PacketError.CommonCanNotUseContents, bag, null);
        }

        if (needType == EnterByTicket && !await UseTicketAsync(characterId, needSub, Math.Max(1, needCount), bag))
        {
            return (NotEnoughTicketsError(content), bag, null);
        }

        if (needItem > 0 && !await rewards.SpendAsync(characterId, needItem, Math.Max(1, needItemCount), bag))
        {
            return ((int)PacketError.CommonCanNotUseContents, bag, null);
        }

        var stay = await progress.GetAsync(characterId, ContentKinds.DungeonStay, content);
        stay.Value = dungeonId;
        stay.Value2 = stageId;
        stay.Time = timerSeconds > 0 ? UnixTime.Now + timerSeconds : 0;
        stay.Data = "0";
        ContentProgressService.Touch(stay);

        await rewards.SaveAsync();

        return (0, bag, stay);
    }

    /// <summary>Extend the stay by one more timer period, paying one ticket. At most 3 extensions.</summary>
    public async Task<(int Result, RewardBag Bag, ContentProgress? Stay)> ExtendAsync(
        long characterId,
        int content,
        long ticketType,
        int timerSeconds)
    {
        var bag = new RewardBag();
        var isMagicSquare = content == MagicSquare;

        var stay = await StayAsync(characterId, content);
        if (stay is null || stay.Value == 0)
        {
            var notInside = isMagicSquare
                ? PacketError.MagicSquareNotInMagicSquare
                : PacketError.SecretDungeonNotInSecretDungeon;
            return ((int)notInside, bag, null);
        }

        var extensions = int.TryParse(stay.Data, out var parsed) ? parsed : 0;
        if (extensions >= MaxExtensions)
        {
            var noMoreTime = isMagicSquare
                ? PacketError.MagicSquareCannotMoreAddTime
                : PacketError.SecretDungeonCannotMoreAddTime;
            return ((int)noMoreTime, bag, stay);
        }

        if (!await UseTicketAsync(characterId, ticketType, 1, bag))
        {
            return (NotEnoughTicketsError(content), bag, stay);
        }

        stay.Time = Math.Max(stay.Time, UnixTime.Now) + Math.Max(MinExtensionSeconds, timerSeconds);
        stay.Data = (extensions + 1).ToString();
        ContentProgressService.Touch(stay);

        await rewards.SaveAsync();

        return (0, bag, stay);
    }

    /// <summary>End a stay: counts a clear for the dungeon and returns the stay's (dungeon id, stage id).</summary>
    public async Task<(long DungeonId, int StageId)> LeaveAsync(long characterId, int content)
    {
        var stay = await StayAsync(characterId, content);
        if (stay is null || stay.Value == 0)
        {
            return (0, 0);
        }

        var left = (stay.Value, (int)stay.Value2);

        await RecordClearAsync(characterId, content, stay.Value);

        stay.Value = 0;
        stay.Value2 = 0;
        stay.Time = 0;
        ContentProgressService.Touch(stay);

        await progress.SaveAsync();

        return left;
    }

    /// <summary>Count one clear of a dungeon (instances: at the clear itself, not at leave). Returns the new count.</summary>
    public async Task<long> RecordClearAsync(long characterId, int content, long dungeonId)
    {
        var clear = await progress.GetAsync(characterId, ContentKinds.DungeonClear, ClearKey(content, dungeonId));
        clear.Value++;
        clear.Time = UnixTime.Now;
        ContentProgressService.Touch(clear);

        return clear.Value;
    }

    public async Task<long> ClearsAsync(long characterId, int content, long dungeonId)
    {
        var clear = await progress.FindAsync(characterId, ContentKinds.DungeonClear, ClearKey(content, dungeonId));

        return clear?.Value ?? 0;
    }

    public Task SaveAsync() => progress.SaveAsync();

    private static long ClearKey(int content, long dungeonId) => content * ClearKeyStride + dungeonId;

    private static int NotEnoughTicketsError(int content)
    {
        return content == MagicSquare
            ? (int)PacketError.MagicSquareSmallDungeonTicket
            : (int)PacketError.SecretDungeonSmallDungeonTicket;
    }

    private async Task<int> ChargeWithItemAsync(long characterId, CsvRow definition, RewardBag bag)
    {
        var spent = await rewards.SpendAsync(characterId, definition.Long("TicketItemId"), 1, bag);

        return spent ? 0 : (int)PacketError.DungeonTicketCahrgeFailNotEnoughItem;
    }

    /// <summary>Pays the DUNGEON_TICKET_CHARGE price of today's next charge and counts it.</summary>
    private async Task<int> ChargeWithMoneyAsync(
        long characterId,
        CsvRow definition,
        ContentProgress ticket,
        RewardBag bag)
    {
        var limit = definition.Int("TicketRechargeMax");
        if (limit > 0 && ticket.Value2 >= limit)
        {
            return (int)PacketError.DungeonTicketCahrgeFailOverRechargeCount;
        }

        var chargeNumber = ticket.Value2 + 1;
        var charge = data.Table("DUNGEON_TICKET_CHARGE")
            .Where("ChargeGroup", definition.Long("ChargeGroup"))
            .Where(row => row.Int("ChargeCountMin") <= chargeNumber)
            .OrderByDescending(row => row.Int("ChargeCountMin"))
            .FirstOrDefault();

        if (charge is null || charge.Long("CostType") == 0)
        {
            return (int)PacketError.DungeonTicketCahrgeFail;
        }

        if (!await rewards.SpendAsync(characterId, charge.Long("CostType"), charge.Long("CostValue"), bag))
        {
            return (int)PacketError.DungeonTicketCahrgeFailNotEnoughMoney;
        }

        ticket.Value2++;

        return 0;
    }
}
