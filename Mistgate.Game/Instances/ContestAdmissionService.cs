using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Entry into a contest (Arena match, Competitive Raid) for a whole party at once: every online member must meet the
/// requirements (EnterLevel, the Power Score, not inside another instance, the entries: NeedEnterCount tickets of
/// DUNGEON_TICKET NeedEnterTypeSub, or the ticket item) or nobody goes; then every member pays its entry, is assigned to
/// the contest's instance and warped to its own spot in it (WARP_READY.zone_unique = the instance uid).
/// </summary>
public sealed class ContestAdmissionService(
    InstanceRegistry instances,
    WorldService world,
    CharacterService characters,
    DungeonService dungeons,
    RewardService rewards,
    WarpService warps,
    CharacterContextService contexts,
    ILogger<ContestAdmissionService> log)
{
    /// <summary>The online members of <paramref name="memberIds"/>; an error when any of them may not enter.</summary>
    public async Task<(int Error, List<Character> Members)> CheckAsync(
        IEnumerable<long> memberIds,
        InstanceDef contest,
        long minCombatPoint)
    {
        var members = new List<Character>();

        foreach (var memberId in memberIds.Where(id => world.Find(id) is not null))
        {
            if (await characters.FindAsync(memberId) is not { } member)
            {
                continue;
            }

            var error = await RequirementErrorAsync(member, contest, minCombatPoint);
            if (error != 0)
            {
                log.LogInformation("contest {Id}: {Name} may not enter ({Error})", contest.DungeonId, member.Name, error);
                return (error, []);
            }

            members.Add(member);
        }

        return (0, members);
    }

    /// <summary>Every member pays its entry (what each spent goes into <paramref name="spent"/>); an error when one cannot.</summary>
    public async Task<int> PayAsync(IReadOnlyList<Character> members, InstanceDef contest, Dictionary<long, RewardBag> spent)
    {
        foreach (var member in members)
        {
            var bag = new RewardBag();
            spent[member.Id] = bag;

            var paid = contest.NeedEnterType != InstanceDef.EnterByTicket
                || await dungeons.UseTicketAsync(member.Id, contest.NeedEnterTypeSub, contest.NeedEnterCount, bag);
            if (!paid)
            {
                return (int)PacketError.PartyFailDungeonEnterNotEnoughCost;
            }
        }

        await rewards.SaveAsync();
        await dungeons.SaveAsync();

        return 0;
    }

    /// <summary>Each member into the instance on its own spot (WARP_LOCATION), told what its entry cost.</summary>
    public async Task PlaceAsync(
        PacketContext ctx,
        InstanceZone instance,
        IEnumerable<(long CharacterId, int WarpId)> seats,
        IReadOnlyDictionary<long, RewardBag> spent)
    {
        foreach (var (characterId, warpId) in seats)
        {
            instances.Assign(characterId, instance);

            if (contexts.For(ctx, characterId, log) is not { } memberContext)
            {
                continue;
            }

            if (spent.TryGetValue(characterId, out var bag))
            {
                await RewardPush.SendAsync(memberContext, bag);
            }

            var start = new WORLD_CLIENT_NOTIFY_PARTY_DUNGEON_START { DungeonStartTime = (uint)instance.StartedAt };
            await memberContext.SendAsync(PacketType.WorldClientNotifyPartyDungeonStart, start);

            var spot = warps.Location(warpId) ?? warps.StartOf(instance.StageId);
            var result = spot is null
                ? (int)PacketError.WarpWrongLocationId
                : await warps.WarpAsync(memberContext, spot with { ZoneUid = instance.Uid });

            if (result != 0)
            {
                log.LogWarning("contest {Uid}: warp of {Character} failed {Result}", instance.Uid, characterId, result);
            }
        }
    }

    private async Task<int> RequirementErrorAsync(Character member, InstanceDef contest, long minCombatPoint)
    {
        if (member.Level < contest.EnterLevel)
        {
            return (int)PacketError.PartyNotEnoughLevel;
        }

        if (member.CombatPoint < minCombatPoint)
        {
            return (int)PacketError.PartyNotEnoughCombatPoint;
        }

        if (instances.Of(member.Id) is { } current && current.Zone.Players.ContainsKey(member.Id))
        {
            return (int)PacketError.PartyFailDungeonEnter;
        }

        var hasEntries = contest.NeedEnterType != InstanceDef.EnterByTicket
            || await EntriesAsync(member.Id, contest.NeedEnterTypeSub) >= contest.NeedEnterCount;

        return hasEntries ? 0 : (int)PacketError.PartyFailDungeonEnterNotEnoughCost;
    }

    /// <summary>Entries a character can spend: its tickets of the type, else its ticket items.</summary>
    private async Task<long> EntriesAsync(long characterId, long ticketType)
    {
        var tickets = (await dungeons.TicketAsync(characterId, ticketType))?.Value ?? 0;
        var itemId = dungeons.TicketDef(ticketType)?.Int("TicketItemId") ?? 0;
        var items = itemId > 0 ? await rewards.ItemCountAsync(characterId, itemId) : 0;

        return Math.Max(tickets, items);
    }
}
