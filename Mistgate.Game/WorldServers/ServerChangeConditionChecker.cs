using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Content;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Mail;
using Mistgate.Domain.PlayerKill;
using Mistgate.Domain.Trade;
using Mistgate.Domain.Unsealing;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.Party;
using Mistgate.Persistence;
using Mistgate.Protocol;
using static Mistgate.Game.WorldServers.ServerChangeRulesService;
namespace Mistgate.Game.WorldServers;

/// <summary>
/// Evaluates single SERVER_CHANGE_CONDITION checks (codes on <see cref="ServerChangeRulesService"/>) against a character.
/// Nothing is changed; each check answers 0 or the PacketError the feature reports.
/// </summary>
internal sealed class ServerChangeConditionChecker(
    GameDbContext db,
    PartyRegistry parties,
    ProfileService profiles,
    ItemOpsService itemOps,
    GuildRankService guildRanks,
    ConquerRulesRegistry conquer)
{
    /// <summary>One condition check; 0 or the PacketError for the feature.</summary>
    public async Task<int> CheckAsync(
        Character character,
        ServerChangeFlow flow,
        int check,
        long value,
        long value2,
        TravelWindow? window,
        int roundUses,
        long now)
    {
        var pendingContentError = await CheckPendingContentAsync(character, check);
        if (pendingContentError is { } error)
        {
            return error;
        }

        switch (check)
        {
            case CheckLevel or CheckStage or CheckNoParty:
                return CheckCharacterState(character, flow, check, value);

            case CheckDelay:
                return await TransferDelayCheckAsync(character, value, now);

            case CheckAssassinItem when value > 0:
                return await AssassinItemCheckAsync(character, value, value2);

            case CheckExpeditionTimeLeft when window is { } travelWindow && travelWindow.Left(now) < value:
                return (int)PacketError.ServerExpeditionCannotUseTime;

            case CheckConquerTimeLeft when window is { } travelWindow && travelWindow.Left(now) < value:
                return (int)PacketError.ConquerServerShortageRemainingTime;

            case CheckConquerEntries when roundUses >= conquer.EnterCountPerRound:
                return (int)PacketError.ConquerServerShortageRoundUseCount;

            case CheckGuildRank:
                return await GuildRankCheckAsync(character, value);

            case CheckGuildJoinedBefore when window is { } joinWindow:
                return await GuildJoinedBeforeCheckAsync(character, joinWindow);

            default:
                return 0;
        }
    }

    /// <summary>Level, location and party checks; their errors depend on the travel feature.</summary>
    private int CheckCharacterState(Character character, ServerChangeFlow flow, int check, long value)
    {
        switch (check)
        {
            case CheckLevel when character.Level < value:
                return FlowError(
                    flow,
                    PacketError.ServerChangeShortageLevel,
                    PacketError.ServerExpeditionShortageLevel,
                    PacketError.ConquerServerShortageLevel);

            case CheckStage when value > 0 && character.Location.StageId != value:
                return FlowError(
                    flow,
                    PacketError.ServerChangeStageIsWrong,
                    PacketError.ServerExpeditionStageIsWrong,
                    PacketError.ConquerServerStageIsWrong);

            case CheckNoParty when parties.Of(character.Id) is not null:
                return FlowError(
                    flow,
                    PacketError.ServerChangeInParty,
                    PacketError.ServerExpeditionInParty,
                    PacketError.ConquerServerInParty);

            default:
                return 0;
        }
    }

    /// <summary>
    /// Checks for things that cannot travel with the character (penalties, clan, market, shop storage, unsealing, mail).
    /// Null when <paramref name="check"/> is not one of them.
    /// </summary>
    private async Task<int?> CheckPendingContentAsync(Character character, int check)
    {
        switch (check)
        {
            case CheckInjury or CheckLostItem or CheckLostExp:
                return await DeathPenaltyCheckAsync(character, check);

            case CheckNoGuild:
                return await IsGuildMemberAsync(character) ? (int)PacketError.ServerChangeGuildMaster : 0;

            case CheckTradeRegister:
                return await HasListingAsync(character, TradeListingState.OnSale)
                    ? (int)PacketError.ServerChangeTradeRegister
                    : 0;

            case CheckTradeClose:
                return await HasListingAsync(character, TradeListingState.Expired)
                    ? (int)PacketError.ServerChangeTradeClose
                    : 0;

            case CheckTradeCalculate:
                return await HasListingAsync(character, TradeListingState.Sold)
                    ? (int)PacketError.ServerChangeTradeCalculate
                    : 0;

            case CheckCashBag:
                return await HasCashBagAsync(character) ? (int)PacketError.ServerChangeExistCashBag : 0;

            case CheckUnsealingRegister:
                return await HasUnsealingAsync(character) ? (int)PacketError.ServerChangeExistUnsealingRegister : 0;

            case CheckUnsealingGet:
                return await HasUnsealingAsync(character) ? (int)PacketError.ServerChangeExistUnsealingGet : 0;

            default:
                return MailChecks.Contains(check) ? await UncheckedMailCheckAsync(character) : null;
        }
    }

    private static int FlowError(ServerChangeFlow flow, PacketError transfer, PacketError expedition, PacketError conquer)
    {
        var error = flow switch
        {
            ServerChangeFlow.Expedition => expedition,
            ServerChangeFlow.Conquer => conquer,
            _ => transfer,
        };

        return (int)error;
    }

    private async Task<int> TransferDelayCheckAsync(Character character, long delaySeconds, long now)
    {
        var profile = await profiles.GetAsync(character.Id);
        var lastChange = profile.LastServerChangeAt;

        return lastChange > 0 && now - lastChange < delaySeconds ? (int)PacketError.ServerChangeStillDelayTime : 0;
    }

    private Task<bool> IsGuildMemberAsync(Character character)
    {
        return db.Set<GuildMember>().AnyAsync(member => member.CharacterId == character.Id);
    }

    private Task<bool> HasListingAsync(Character character, TradeListingState state)
    {
        return db.Set<TradeListing>().AnyAsync(listing => listing.SellerId == character.Id && listing.State == state);
    }

    private Task<bool> HasCashBagAsync(Character character)
    {
        return db.Set<ContentProgress>()
            .AnyAsync(progress => progress.CharacterId == character.Id && progress.Kind == ContentKinds.Cashbag);
    }

    private Task<bool> HasUnsealingAsync(Character character)
    {
        return db.Set<UnsealingSlot>().AnyAsync(slot => slot.CharacterId == character.Id && slot.ItemIndex != 0);
    }

    /// <summary>Internal injury / lost item / lost exp checks: any unrecovered death penalty fails them.</summary>
    private async Task<int> DeathPenaltyCheckAsync(Character character, int check)
    {
        var hasOpenPenalty = await db.Set<DeathPenalty>()
            .AnyAsync(penalty => penalty.CharacterId == character.Id && !penalty.Recovered);

        if (!hasOpenPenalty)
        {
            return 0;
        }

        var error = check switch
        {
            CheckInjury => PacketError.ServerChangeExistDeathpenaltyInjury,
            CheckLostItem => PacketError.ServerChangeExistDeathpenaltyItem,
            _ => PacketError.ServerChangeExistDeathpenaltyExp,
        };

        return (int)error;
    }

    /// <summary>Assassin mode: at least value2 (min 1) of item <paramref name="item"/> in the bag.</summary>
    private async Task<int> AssassinItemCheckAsync(Character character, long item, long value2)
    {
        var needed = Math.Max(1, value2);
        var items = await db.Items.Where(owned => owned.CharacterId == character.Id).ToListAsync();

        var owned = items
            .Where(candidate => itemOps.Matches(candidate, (int)item))
            .Sum(candidate => (long)candidate.StackCount);

        return owned < needed ? (int)PacketError.AssassinModeNotEnoughItem : 0;
    }

    /// <summary>The character's clan must rank within <paramref name="maxRank"/> of its world.</summary>
    private async Task<int> GuildRankCheckAsync(Character character, long maxRank)
    {
        var member = await db.Set<GuildMember>().FirstOrDefaultAsync(entry => entry.CharacterId == character.Id);
        if (member is null)
        {
            return (int)PacketError.ServerExpeditionNotGuildMember;
        }

        var guild = await db.Set<Guild>().FirstOrDefaultAsync(entry => entry.Id == member.GuildId);
        if (guild is null)
        {
            return (int)PacketError.ServerExpeditionNotGuildMember;
        }

        var rank = await guildRanks.GuildRankAsync(guild);

        return rank > maxRank ? (int)PacketError.ServerExpeditionShortageGuildRank : 0;
    }

    /// <summary>The character must have joined its clan before the window opened.</summary>
    private async Task<int> GuildJoinedBeforeCheckAsync(Character character, TravelWindow window)
    {
        var member = await db.Set<GuildMember>().FirstOrDefaultAsync(entry => entry.CharacterId == character.Id);
        if (member is null)
        {
            return (int)PacketError.ServerExpeditionNotGuildMember;
        }

        var joinedAt = new DateTimeOffset(DateTime.SpecifyKind(member.JoinedAt, DateTimeKind.Utc)).ToUnixTimeSeconds();

        return joinedAt > window.Start ? (int)PacketError.ServerExpeditionMemberJoinTimeLate : 0;
    }

    /// <summary>Mail checks: no unread mail and no uncollected attachments.</summary>
    private async Task<int> UncheckedMailCheckAsync(Character character)
    {
        var hasPendingMail = await db.Set<MailMessage>().AnyAsync(mail =>
            mail.ReceiverId == character.Id
            && mail.ExpiresAt > DateTime.UtcNow
            && (!mail.IsRead || (!mail.GiftReceived && mail.Attachments.Any())));

        return hasPendingMail ? (int)PacketError.ServerChangeExistCharacterMail : 0;
    }
}
