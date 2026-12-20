using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Game.Rewards;
using Mistgate.Game.Runtime;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// Starting a Competitive Raid (leader of a Competitive Raid party, with the raid's DungeonId): the raid must be open
/// by its schedule ("The content has ended"), the party not already playing, at least MinPerson members online with
/// both teams represented ("Competitive Raid requires at least {1} players to start"), and every online member must meet
/// the raid's level, Power Score and entry requirements (<see cref="ContestAdmissionService"/>: "The target character
/// does not have enough Competitive Raid entries") or the raid does not start. Each member pays one entry, the raid opens
/// in its own instance and every member lands on its team's entry spot (Team A: PositionLocationA, Team B:
/// PositionLocationB, in slot order) for the wait.
/// </summary>
public sealed class CompeteRaidEntryService(
    CompeteRaidRulesRegistry rules,
    InstanceDefRegistry defs,
    InstanceRegistry instances,
    CompeteRaidRegistry raids,
    PartyRegistry parties,
    ContestAdmissionService admission,
    ServerDrainRegistry drain,
    ILogger<CompeteRaidEntryService> log)
{
    /// <summary>Returns 0 or the PacketError to show the leader.</summary>
    public async Task<int> StartAsync(PacketContext ctx, int dungeonId)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (drain.EntryRefusal is not 0 and var refusal)
        {
            return refusal;
        }

        if (rules.Find(dungeonId) is not { } def || defs.Find(dungeonId) is not { } contest)
        {
            return (int)PacketError.CompeteDungeonErrorNotCompeteDungeonMap;
        }

        if (!def.IsOpen(rules.ContentNow(DateTime.UtcNow)))
        {
            return (int)PacketError.PartyNotOpenDungeonTime;
        }

        var (partyError, party) = RaidParty(characterId);
        if (party is null)
        {
            return partyError;
        }

        var slots = party.Snapshot().ToDictionary(member => member.CharacterId);
        var (checkError, members) = await admission.CheckAsync(slots.Keys, contest, def.MinCombatPoint);
        if (checkError != 0)
        {
            return checkError;
        }

        var teams = members.Select(member => party.TeamOf(slots[member.Id])).Distinct().Count();
        if (members.Count < def.MinPersons || teams < 2)
        {
            return (int)PacketError.PartyEnterFailNotEnoughMemberCount;
        }

        var spent = new Dictionary<long, RewardBag>();
        var payError = await admission.PayAsync(members, contest, spent);
        if (payError != 0)
        {
            return payError;
        }

        var instance = instances.Create(contest, party.Uid);
        var raid = NewRaid(instance.Uid, def, party, members, slots);
        raids.Start(raid, instance);

        await admission.PlaceAsync(ctx, instance, Seats(raid, slots), spent);

        log.LogInformation("compete raid {Uid}: dungeon {Dungeon} started by party {Party} ({Count} raiders)",
            instance.Uid, dungeonId, party.Uid, members.Count);

        return 0;
    }

    /// <summary>The caller's Competitive Raid party when it leads one that is not playing yet.</summary>
    private (int Error, PartyGroup? Party) RaidParty(long characterId)
    {
        if (parties.Of(characterId) is not { } party)
        {
            return ((int)PacketError.PartyNotInParty, null);
        }

        if (party.LeaderId != characterId)
        {
            return ((int)PacketError.PartyNotPartyLeader, null);
        }

        if (party.Attribute.PartyStageType != PartyCapacity.CompeteDungeonStageType)
        {
            return ((int)PacketError.PartyWrongStageType, null);
        }

        return party.ContestUid != 0 ? ((int)PacketError.PartyEnterFailStartDungeon, null) : (0, party);
    }

    private static CompeteRaid NewRaid(
        long uid,
        CompeteRaidDef def,
        PartyGroup party,
        IEnumerable<Character> members,
        IReadOnlyDictionary<long, PartyMember> slots)
    {
        var raid = new CompeteRaid(uid, def, party.Uid)
        {
            Phase = CompeteRaidPhase.Waiting,
            PhaseEndsAt = UnixTime.Now + def.WaitSeconds,
        };

        foreach (var member in members)
        {
            raid.Add(new CompeteRaider
            {
                CharacterId = member.Id,
                Team = party.TeamOf(slots[member.Id]),
                Name = member.Name,
                ClassId = member.ClassId,
                Level = member.Level,
            });
        }

        return raid;
    }

    /// <summary>Each raider's entry spot: the n-th member of a team (in slot order) takes its team's n-th spot.</summary>
    private static IEnumerable<(long, int)> Seats(CompeteRaid raid, IReadOnlyDictionary<long, PartyMember> slots)
    {
        return raid.Raiders
            .GroupBy(raider => raider.Team)
            .SelectMany(team => team
                .OrderBy(raider => slots[raider.CharacterId].SlotIndex)
                .Select((raider, seat) => (raider.CharacterId, raid.Def.EntryWarp(team.Key, seat))))
            .ToList();
    }
}
