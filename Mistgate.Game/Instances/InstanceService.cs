using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Game.Runtime;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Entering private instance dungeons (INSTANCE_DUNGEON_INFO: solo 1xx, party 2xx, raids 3xx) on top of
/// <see cref="InstanceRegistry"/>: solo, or the whole online party into ONE instance. Requirements and the entry costs per
/// member: <see cref="InstanceAdmissionService"/>; each member then lands on its own entry spot with WARP_READY.zone_unique =
/// the instance uid (<see cref="InstancePlacementService"/>).
/// The rest of an instance's life: arrival timers and shared timed-dungeon stays (<see cref="InstanceTimerService"/>), the clear
/// and its rewards (<see cref="InstanceClearService"/>), time over / leaving / login inside a dead instance
/// (<see cref="InstanceExitService"/>).
/// </summary>
public sealed class InstanceService(
    InstanceRegistry instances,
    InstanceDefRegistry defs,
    WarpService warps,
    CharacterService characters,
    PartyRegistry parties,
    InstanceAdmissionService admission,
    InstancePlacementService placement,
    ServerDrainRegistry drain)
{
    /// <summary>
    /// Enter an INSTANCE_DUNGEON_INFO dungeon. <paramref name="withParty"/>: the caller's whole online party goes into the
    /// same instance (party/raid dungeons always take the party when there is one). Returns 0 or a PacketError.
    /// </summary>
    public async Task<int> EnterAsync(PacketContext ctx, int dungeonId, bool withParty)
    {
        if (ctx.Session.CharacterId is not { } characterId || await characters.FindAsync(characterId) is not { } character)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (drain.EntryRefusal is not 0 and var refusal)
        {
            return refusal;
        }

        if (defs.Find(dungeonId) is not { } dungeon)
        {
            return (int)PacketError.WarpWrongLocationId;
        }

        if (!warps.StageExists(dungeon.StageId))
        {
            return (int)PacketError.WarpArrivalStageEmpty;
        }

        var party = parties.Of(characterId);
        if (withParty && party is not null && party.LeaderId != characterId)
        {
            return (int)PacketError.PartyNotPartyLeader;
        }

        // The caller must meet the requirements; other members that do not are left behind.
        var partyToTake = withParty || dungeon.IsParty ? party : null;
        var (admitError, members) = await admission.AdmitAsync(character, dungeon, partyToTake);
        if (admitError != 0)
        {
            return admitError;
        }

        var (payError, paid) = await admission.PayAsync(characterId, dungeon, members);
        if (payError != 0)
        {
            return payError;
        }

        var partyUid = paid.Count > 1 ? party?.Uid ?? 0 : 0;
        var instance = instances.Create(dungeon, partyUid);

        return await placement.PlaceAsync(ctx, instance, paid, characterId);
    }
}
