namespace Mistgate.Domain.Content;

/// <summary>Values of <see cref="ContentProgress.Kind"/> and the meaning of the row's columns for each.</summary>
public static class ContentKinds
{
    /// <summary>Key=GoodsId Value=bought Time=last buy.</summary>
    public const string NpcShopLimit = "npcshop";

    /// <summary>Key=ShopId Value=refresh count Time=last.</summary>
    public const string NpcShopRefresh = "npcshop.refresh";

    /// <summary>Key=ShopItemId Value=bought.</summary>
    public const string ShopItemLimit = "shopitem";

    /// <summary>Key=GoodsId Value=bought Time=last buy.</summary>
    public const string UiShopLimit = "uishop";

    /// <summary>Key=DGShopId Value=bought.</summary>
    public const string DungeonShopLimit = "dgshop";

    /// <summary>Key=GuildShopId Value=bought Time=last.</summary>
    public const string GuildShopLimit = "guildshop";

    /// <summary>Key=sequence Value=goods index Value2=count Time=created.</summary>
    public const string GuildShopLog = "guildshop.log";

    /// <summary>Key=PeriodId Value=daily received Value2=goods id Time=buy time Data=last daily time.</summary>
    public const string PeriodGoods = "period";

    /// <summary>Key=RoundId Value=current step Value2=available step Time=last counted day.</summary>
    public const string DailyRound = "dailyround";

    /// <summary>Key=pay id Value=goods id Value2=count (pending cash purchase).</summary>
    public const string Cashbag = "cashbag";

    /// <summary>Key=pay id Value=goods id Value2=receiver Time=sent.</summary>
    public const string GiftSent = "gift.sent";

    /// <summary>Key=pay id Value=goods id Value2=sender Time=sent.</summary>
    public const string GiftReceived = "gift.recv";

    /// <summary>Key=GachaType Value=free pulls used today Value2=day pull count Time=day.</summary>
    public const string Gacha = "gacha";

    /// <summary>Key=BattlePassInfoUid Value=pass flags (bit0 normal, bit1 premium) Value2=order.</summary>
    public const string BattlePass = "bp";

    /// <summary>Key=MissionId Value=1 cleared.</summary>
    public const string BattlePassMission = "bp.mission";

    /// <summary>Key=RewardId Value=reward-type bitmask claimed.</summary>
    public const string BattlePassReward = "bp.reward";

    /// <summary>Key=UserEventId Value=pass flags.</summary>
    public const string EventPass = "ep";

    /// <summary>Key=MissionId Value=1 cleared.</summary>
    public const string EventPassMission = "ep.mission";

    /// <summary>Key=RewardId Value=reward-type bitmask claimed.</summary>
    public const string EventPassReward = "ep.reward";

    /// <summary>Key=PremiumPassId Value=reward step Value2=buff id Time=next daily reward.</summary>
    public const string PremiumPass = "pbp";

    /// <summary>Key=EventId Value=step Time=last progress Data=rewarded steps.</summary>
    public const string UserEvent = "uevent";

    /// <summary>Key=EventId*1000+GroupId Value=step.</summary>
    public const string MissionPass = "mpass";

    /// <summary>Key=EventId Data=card Value=line rewards taken.</summary>
    public const string Bingo = "bingo";

    /// <summary>Key=EventId Data=called numbers.</summary>
    public const string BingoCalls = "bingo.calls";

    /// <summary>Key=EventId Value=board index Value2=purchased turns Time=day.</summary>
    public const string Roulette = "roulette";

    /// <summary>Key=EventId Value=step Time=updated.</summary>
    public const string Survey = "survey";

    /// <summary>Key=UserEventTid Data=used benediction tids.</summary>
    public const string Benediction = "benediction";

    /// <summary>Key=UserEventId Value=cheering count Value2=team.</summary>
    public const string SiegeEve = "siegeeve";

    /// <summary>Key=UserEventId Value=step.</summary>
    public const string Painting = "painting";

    /// <summary>Key=TicketType Value=count Value2=buy count Time=last recharge.</summary>
    public const string DungeonTicket = "ticket";

    /// <summary>Key=DungeonId Value=clears Time=last.</summary>
    public const string DungeonClear = "dclear";

    /// <summary>Key=content (DungeonContent) Value=dungeon id Time=exit time.</summary>
    public const string DungeonStay = "dstay";

    /// <summary>Key=season Value=score Value2=battles Data=log.</summary>
    public const string DeadValley = "deadvalley";

    /// <summary>
    /// Arena record. Key=0: Data=latest matches "time:fieldId:result:defeats;..." Time=last match. Key=ArenaResult
    /// (1 win, 2 loss, 3 draw): Value=matches that ended so Time=last.
    /// </summary>
    public const string Arena = "arena";

    /// <summary>
    /// Competitive Raid record. Key=COMPETE_DUNGEON_INFO.DungeonId Value=wins Value2=raids played Time=last
    /// Data=latest raids "time:won:pvpDefeats:mvp;...".
    /// </summary>
    public const string CompeteRaid = "competeraid";

    /// <summary>Key=season Value=season rank Value2=season score Time=paid: the season ranking reward was mailed.</summary>
    public const string DeadValleySeasonReward = "deadvalley.season";

    /// <summary>Key=GroupId Value=node Value2=level.</summary>
    public const string HeavenNode = "heaven.node";

    /// <summary>Key=GroupId Value=grade Time=upgrade expiry Value2=slump expiry Data=options.</summary>
    public const string HeavenGrade = "heaven.grade";

    /// <summary>Key=GroupId Data=options.</summary>
    public const string HeavenUndecided = "heaven.undecided";

    /// <summary>Key=StatusId Value=level.</summary>
    public const string ClosedTraining = "closed";

    /// <summary>Key=PhaseGroupId Value=complete(1) Value2=rewarded(1) Data=slot counts.</summary>
    public const string Scripturehall = "scripture";

    /// <summary>Key=PieceId Value=1 restored.</summary>
    public const string HolyPuzzle = "holypuzzle";

    /// <summary>Key=HoleId Value=grade Value2=count Data=options.</summary>
    public const string DivineDragon = "divine";

    /// <summary>Key=HoleId Data=options.</summary>
    public const string DivineUndecided = "divine.undecided";

    /// <summary>Key=0 Data=user address.</summary>
    public const string Wallet = "wallet";

    /// <summary>Key=round start (unix) Value=Domination server entries used in that round Time=last entry.</summary>
    public const string ConquerRound = "conquer.round";

    /// <summary>Key=QUEST_RELATION_REWARD.RelationRewardId Value=1 once claimed Time=claim time.</summary>
    public const string RelationReward = "relation.reward";

    /// <summary>Key=RequestId Time=when the request became known (its open condition held).</summary>
    public const string RequestFound = "request.found";

    /// <summary>Key=quest type Value=instant completions used Time=last use (counts since the last daily reset).</summary>
    public const string QuestImmediate = "quest.immediate";
}
