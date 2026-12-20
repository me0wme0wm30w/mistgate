using Microsoft.Extensions.Logging;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Puts the members that paid into their new instance: each is assigned to it, gets its spent costs pushed and is warped to
/// its own entry position with the instance uid as the warp zone. Logs under the InstanceService category.
/// </summary>
public sealed class InstancePlacementService(
    InstanceRegistry instances,
    WarpService warps,
    CharacterContextService contexts,
    ILogger<InstancePlacementService> log)
{
    /// <summary>Returns 0, or the warp error of the caller (<paramref name="callerId"/>); other members that fail are released.</summary>
    public async Task<int> PlaceAsync(
        PacketContext ctx,
        InstanceZone instance,
        IReadOnlyList<InstanceEntrant> entrants,
        long callerId)
    {
        var instanceDef = instance.Def;
        var entrySlot = 0;

        foreach (var (character, spent) in entrants)
        {
            instances.Assign(character.Id, instance);

            var memberContext = contexts.For(ctx, character.Id, log);
            if (memberContext is null)
            {
                continue;
            }

            await RewardPush.SendAsync(memberContext, spent);

            var entry = EntryFor(instanceDef, entrySlot++);
            var result = entry is null
                ? (int)PacketError.WarpWrongLocationId
                : await warps.WarpAsync(memberContext, entry with { ZoneUid = instance.Uid });

            if (result == 0)
            {
                continue;
            }

            instances.Release(character.Id);
            log.LogWarning("instance {Uid}: warp of {Name} failed {Result}", instance.Uid, character.Name, result);

            if (character.Id == callerId)
            {
                return result;
            }
        }

        log.LogInformation("instance {Uid}: {Count} entered dungeon {Dungeon}", instance.Uid, entrants.Count, instanceDef.DungeonId);

        return 0;
    }

    /// <summary>Entry spot of the n-th member: its own entry location, else the first one, else any arrival point.</summary>
    private WarpTarget? EntryFor(InstanceDef instanceDef, int slot)
    {
        var entryIds = instanceDef.EntryWarpIds;
        if (entryIds.Count == 0)
        {
            return warps.StartOf(instanceDef.StageId);
        }

        var ownEntryId = entryIds[Math.Min(slot, entryIds.Count - 1)];
        var entry = warps.Location(ownEntryId) ?? warps.Location(entryIds[0]);

        return entry ?? warps.StartOf(instanceDef.StageId);
    }
}
