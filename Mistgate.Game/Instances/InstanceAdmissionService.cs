using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Who may go into an instance dungeon and what it costs: EnterLevel, not already inside one; NeedEnterType 3 =
/// DUNGEON_TICKET NeedEnterTypeSub x NeedEnterCount / 2 = item, plus NeedCost01. Each member pays for itself; members that
/// fail stay out, the caller failing stops the entry; no more members go in than the dungeon takes
/// (<see cref="CapacityOf"/>). Logs under the InstanceService category.
/// </summary>
public sealed class InstanceAdmissionService(
    InstanceRegistry instances,
    WorldService world,
    CharacterService characters,
    RewardService rewards,
    DungeonService dungeons,
    ILogger<InstanceAdmissionService> log)
{
    /// <summary>
    /// The caller plus the online members of <paramref name="party"/> (null = solo) that meet the requirements.
    /// Returns a PacketError when the caller itself does not.
    /// </summary>
    public async Task<(int Error, List<Character> Members)> AdmitAsync(
        Character me,
        InstanceDef instanceDef,
        PartyGroup? party)
    {
        // never more than the dungeon takes, the caller first, then the members in slot order
        var onlinePartyMembers = party is null
            ? []
            : party.Snapshot()
                .OrderBy(member => member.SlotIndex)
                .Select(member => member.CharacterId)
                .Where(id => id != me.Id && world.Find(id) is not null)
                .Take(CapacityOf(instanceDef) - 1)
                .ToList();

        var callerError = CanEnter(me, instanceDef);
        if (callerError != 0)
        {
            return (callerError, []);
        }

        var admitted = new List<Character> { me };

        foreach (var memberId in onlinePartyMembers)
        {
            var member = await characters.FindAsync(memberId);

            if (member is not null && CanEnter(member, instanceDef) == 0)
            {
                admitted.Add(member);
            }
            else
            {
                log.LogInformation(
                    "instance: {Id} stays out of dungeon {Dungeon} (requirements)",
                    memberId,
                    instanceDef.DungeonId);
            }
        }

        return (0, admitted);
    }

    /// <summary>
    /// How many players the dungeon takes: INSTANCE_DUNGEON_INFO.RecommendedPerson (5 for the solo dungeons, 15 for the
    /// party dungeons and raids), else one per entry spot, else a regular party.
    /// </summary>
    public static int CapacityOf(InstanceDef instanceDef)
    {
        var recommended = instanceDef.Row.Int("RecommendedPerson");
        if (recommended > 0)
        {
            return recommended;
        }

        return instanceDef.EntryWarpIds.Count > 0 ? instanceDef.EntryWarpIds.Count : PartyGroup.DefaultMaxMembers;
    }

    /// <summary>
    /// Every member pays its entry; returns a PacketError when the caller (<paramref name="callerId"/>) cannot.
    /// </summary>
    public async Task<(int Error, List<InstanceEntrant> Paid)> PayAsync(
        long callerId,
        InstanceDef instanceDef,
        IReadOnlyList<Character> members)
    {
        var paid = new List<InstanceEntrant>();

        foreach (var member in members)
        {
            var bag = new RewardBag();

            if (await PayEntryAsync(member.Id, instanceDef, bag))
            {
                paid.Add(new InstanceEntrant(member, bag));
            }
            else if (member.Id == callerId)
            {
                var error = instanceDef.IsParty ? PacketError.PartyFailDungeonEnterNotEnoughCost : PacketError.WarpNotEnoughCost;
                return ((int)error, paid);
            }
        }

        await rewards.SaveAsync();
        await dungeons.SaveAsync();

        return (0, paid);
    }

    private int CanEnter(Character character, InstanceDef instanceDef)
    {
        if (character.Level < instanceDef.EnterLevel)
        {
            return instanceDef.IsParty ? (int)PacketError.PartyNotEnoughLevel : (int)PacketError.WarpNotEnoughLevel;
        }

        var current = instances.Of(character.Id);
        var alreadyInside = current is not null && current.Zone.Players.ContainsKey(character.Id);

        return alreadyInside ? (int)PacketError.PartyFailDungeonEnter : 0;
    }

    /// <summary>
    /// Entry costs: tickets (NeedEnterType 3) or item (2), plus NeedCost01. Nothing is spent when one is missing.
    /// </summary>
    private async Task<bool> PayEntryAsync(long characterId, InstanceDef instanceDef, RewardBag bag)
    {
        var needsItem = instanceDef.NeedEnterType == InstanceDef.EnterByItem && instanceDef.NeedEnterTypeSub > 0;
        var needsCost = instanceDef.NeedCostId > 0 && instanceDef.NeedCostCount > 0;

        if (needsItem
            && await rewards.ItemCountAsync(characterId, (int)instanceDef.NeedEnterTypeSub) < instanceDef.NeedEnterCount)
        {
            return false;
        }

        if (needsCost && await rewards.BalanceAsync(characterId, instanceDef.NeedCostId) < instanceDef.NeedCostCount)
        {
            return false;
        }

        if (instanceDef.NeedEnterType == InstanceDef.EnterByTicket
            && !await dungeons.UseTicketAsync(
                characterId,
                instanceDef.NeedEnterTypeSub,
                instanceDef.NeedEnterCount,
                bag))
        {
            return false;
        }

        if (needsItem
            && !await rewards.SpendAsync(characterId, instanceDef.NeedEnterTypeSub, instanceDef.NeedEnterCount, bag))
        {
            return false;
        }

        if (needsCost && !await rewards.SpendAsync(characterId, instanceDef.NeedCostId, instanceDef.NeedCostCount, bag))
        {
            return false;
        }

        return true;
    }
}
