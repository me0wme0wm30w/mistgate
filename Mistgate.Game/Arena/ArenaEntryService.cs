using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Game.Rewards;
using Mistgate.Game.Runtime;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Arena;

/// <summary>
/// Starting an Arena match ("Start", leader of an Arena party, with the field's BattleFieldId): the party must be an
/// Arena party not already playing, both teams need a member online ("Cannot start the Arena match because there are no
/// members in the other team"), and every online member must meet the field's level, Power Score and entry
/// requirements (<see cref="ContestAdmissionService"/>) or the match does not start. Each member pays one Arena entry,
/// the match opens in its own instance and every member lands on its team's waiting spot for the first round's wait.
/// Offline members stay out of the match.
/// </summary>
public sealed class ArenaEntryService(
    ArenaRulesRegistry rules,
    InstanceDefRegistry defs,
    InstanceRegistry instances,
    ArenaMatchRegistry matches,
    PartyRegistry parties,
    ContestAdmissionService admission,
    ServerDrainRegistry drain,
    ILogger<ArenaEntryService> log)
{
    /// <summary>Returns 0 or the PacketError to show the leader.</summary>
    public async Task<int> StartAsync(PacketContext ctx, int fieldId)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (drain.EntryRefusal is not 0 and var refusal)
        {
            return refusal;
        }

        if (rules.Find(fieldId) is not { } field || defs.Find(fieldId) is not { } contest)
        {
            return (int)PacketError.PartyEnterFailNotBattleField;
        }

        var (partyError, party) = ArenaParty(characterId);
        if (party is null)
        {
            return partyError;
        }

        var teams = party.Snapshot().ToDictionary(member => member.CharacterId, party.TeamOf);
        var (checkError, members) = await admission.CheckAsync(teams.Keys, contest, field.MinCombatPoint);
        if (checkError != 0)
        {
            return checkError;
        }

        if (members.Select(member => teams[member.Id]).Distinct().Count() < 2)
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
        var match = NewMatch(instance.Uid, field, party.Uid, members, teams);
        matches.Start(match, instance);

        var seats = members.Select(member => (member.Id, field.WaitingWarp(teams[member.Id])));
        await admission.PlaceAsync(ctx, instance, seats, spent);

        log.LogInformation("arena {Uid}: field {Field} started by party {Party} ({Count} fighters)",
            instance.Uid, fieldId, party.Uid, members.Count);

        return 0;
    }

    /// <summary>The caller's Arena party when it leads one that is not playing yet.</summary>
    private (int Error, PartyGroup? Party) ArenaParty(long characterId)
    {
        if (parties.Of(characterId) is not { } party)
        {
            return ((int)PacketError.PartyNotInParty, null);
        }

        if (party.LeaderId != characterId)
        {
            return ((int)PacketError.PartyNotPartyLeader, null);
        }

        if (party.Attribute.PartyStageType != PartyCapacity.BattleFieldStageType)
        {
            return ((int)PacketError.PartyEnterFailNotBattleField, null);
        }

        return party.ContestUid != 0 ? ((int)PacketError.PartyEnterFailStartDungeon, null) : (0, party);
    }

    private static ArenaMatch NewMatch(
        long uid,
        ArenaField field,
        long partyUid,
        IEnumerable<Character> members,
        IReadOnlyDictionary<long, int> teams)
    {
        var match = new ArenaMatch(uid, field, partyUid)
        {
            Round = 1,
            Phase = ArenaPhase.Waiting,
            PhaseEndsAt = UnixTime.Now + field.WaitSeconds,
        };

        foreach (var member in members)
        {
            match.Add(new ArenaFighter
            {
                CharacterId = member.Id,
                Team = teams[member.Id],
                Name = member.Name,
                ClassId = member.ClassId,
                Level = member.Level,
            });
        }

        return match;
    }
}
