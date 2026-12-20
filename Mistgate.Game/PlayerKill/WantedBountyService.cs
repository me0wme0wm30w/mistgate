using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Combat;
using Mistgate.Game.Costs;
using Mistgate.Game.Fame;
using Mistgate.Game.Mail;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Bounties on the wanted list (<see cref="WantedRulesRegistry"/>), from registration to their end:
/// <list type="bullet">
/// <item>a character carries one bounty at a time (PK_ALREADY_BOUNTY_CHARACTER while one is live); registering checks the
/// prize currency and range, takes the registration cost with the prize, keeps the bounty for the table's time and mails
/// the target that it is wanted;</item>
/// <item>the player who kills a wanted target (outside a duel) receives its bounty, less the commission, by mail, and the
/// reputation points of the target's PK grade (<see cref="WantedRulesRegistry.FamePoints"/>) with the reputation-earned
/// message; the target leaves the wanted list. A wanted player who dies by its own hand (its own damage over time) collects
/// nothing and stays wanted;</item>
/// <item>a bounty nobody collected expires: its prize goes back to its registrant by mail.</item>
/// </list>
/// Each end tells the target and the players around it its new wanted state.
/// </summary>
public sealed class WantedBountyService(
    GameDbContext db,
    WantedRulesRegistry rules,
    CharacterCostService costs,
    MailService mail,
    PkStateService pkStates,
    FameService fame)
{
    private DbSet<PlayerKillWanted> Wanted => db.Set<PlayerKillWanted>();

    public async Task<PlayerKillWantedResult> RegisterAsync(long characterId, long targetId, int prizeType, long prize)
    {
        var target = await db.Characters
            .AsNoTracking()
            .FirstOrDefaultAsync(character => character.Id == targetId && character.DeletedAt == null);

        if (target is null || targetId == characterId)
        {
            return new((int)PacketError.PkInvalidTargetCharacter, "", false, []);
        }

        if (PrizeError(prizeType, prize) is { } error)
        {
            return new((int)error, target.Name, false, []);
        }

        var now = DateTime.UtcNow;
        if (await Wanted.AnyAsync(wanted => wanted.TargetId == targetId && wanted.EndsAt > now))
        {
            return new((int)PacketError.PkAlreadyBountyCharacter, target.Name, false, []);
        }

        var paid = new List<_cost_info>();
        if (!await costs.TryPayAsync(characterId, [], Price(prize), null, paid))
        {
            return new((int)PacketError.CommonSmallCostValue, target.Name, false, paid);
        }

        Wanted.Add(new PlayerKillWanted
        {
            RegistrantId = characterId,
            TargetId = targetId,
            PrizeType = prizeType,
            Prize = prize,
            CreatedAt = now,
            EndsAt = now + rules.Duration,
        });
        await db.SaveChangesAsync();

        await mail.SendPresetAsync(targetId, WantedRulesRegistry.TargetMailId, wantedName: target.Name);
        await pkStates.RefreshWantedAsync(targetId);

        return new(0, target.Name, true, paid);
    }

    /// <summary>
    /// <paramref name="killer"/> killed <paramref name="victim"/>: the live bounties on the victim are paid to the killer
    /// (less the commission), the killer earns the reputation of the victim's grade and the victim leaves the wanted list.
    /// </summary>
    public async Task OnKilledAsync(PlayerEntity victim, PlayerEntity killer)
    {
        if (killer.CharacterId == victim.CharacterId)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var bounties = await Wanted
            .Where(wanted => wanted.TargetId == victim.CharacterId && wanted.EndsAt > now)
            .ToListAsync();

        if (bounties.Count == 0)
        {
            return;
        }

        Wanted.RemoveRange(bounties);
        await db.SaveChangesAsync();

        var prizes = bounties
            .GroupBy(wanted => wanted.PrizeType)
            .Select(prize => (prize.Key, rules.AfterCommission(prize.Sum(wanted => wanted.Prize))))
            .ToList();

        await mail.SendPresetAsync(killer.CharacterId, rules.RewardMailId, costs: prizes, wantedName: victim.Name);
        await pkStates.RefreshWantedAsync(victim.CharacterId);
        await AwardFameAsync(killer, victim.PkGrade);
    }

    /// <summary>End the bounties whose time is over at <paramref name="now"/>, refunding their prizes; returns how many.</summary>
    public async Task<int> ExpireAsync(DateTime now)
    {
        var expired = await Wanted.Where(wanted => wanted.EndsAt <= now).ToListAsync();
        if (expired.Count == 0)
        {
            return 0;
        }

        Wanted.RemoveRange(expired);
        await db.SaveChangesAsync();

        var targetIds = expired.Select(wanted => wanted.TargetId).Distinct().ToList();
        var names = await db.Characters
            .AsNoTracking()
            .Where(character => targetIds.Contains(character.Id))
            .ToDictionaryAsync(character => character.Id, character => character.Name);

        foreach (var bounty in expired)
        {
            var refund = new[] { (bounty.PrizeType, bounty.Prize) };
            var targetName = names.GetValueOrDefault(bounty.TargetId, "");

            await mail.SendPresetAsync(bounty.RegistrantId, WantedRulesRegistry.ExpiredMailId, costs: refund, wantedName: targetName);
        }

        foreach (var targetId in targetIds)
        {
            await pkStates.RefreshWantedAsync(targetId);
        }

        return expired.Count;
    }

    /// <summary>The reputation of a defeated bounty target of <paramref name="grade"/>, with the reputation-earned message.</summary>
    private async Task AwardFameAsync(PlayerEntity hunter, int grade)
    {
        var awarded = await fame.AwardAsync(hunter, rules.FameQuestId, rules.FamePoints(grade));
        if (awarded <= 0)
        {
            return;
        }

        var message = new GAME_CLIENT_SYSTEM_MESSAGE { MessageStringId = WantedRulesRegistry.FameEarnedMessage };
        await hunter.SendToAsync(PacketType.GameClientSystemMessage, message);
    }

    private PacketError? PrizeError(int prizeType, long prize)
    {
        if (prizeType != rules.PrizeType)
        {
            return PacketError.PkWantedNotMatchedBountyCostType;
        }

        if (prize < rules.MinPrize)
        {
            return PacketError.PkWantedLessThanMinimumBountyCost;
        }

        return prize > rules.MaxPrize ? PacketError.PkWantedGreaterThanMaximumBountyCost : null;
    }

    /// <summary>The prize and the registration cost, one amount per currency.</summary>
    private List<(int CostType, long Amount)> Price(long prize)
    {
        return new[] { (rules.PrizeType, prize), (rules.RegistrationCostType, rules.RegistrationCost) }
            .Where(cost => cost.Item2 > 0)
            .GroupBy(cost => cost.Item1)
            .Select(cost => (cost.Key, cost.Sum(part => part.Item2)))
            .ToList();
    }
}
