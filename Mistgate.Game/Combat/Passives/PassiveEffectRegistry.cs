using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Totems;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// What fired triggered passives do to the fight: each BuffLink / BuffLink1 attaches at the passive's level, cast by the
/// owner, through the regular attach path (immunities, debuff roll, buff packets), to the side BuffTargetType names
/// (<see cref="PassiveProcs.BuffOnOwnerSide"/>; 3 = the owner's nearby party members except the owner, 4 = the owner and
/// them, the "on use" lowest-HP passive to the party member with the lowest HP); PartyBuffLink goes to the owner's nearby
/// party members and the owner ("nearby party members", "the party's Drop Chance"). A life-steal passive heals the owner by
/// its share of the damage dealt and the new HP is pushed to the client. A passive of SpecialAbilityType 4 raises its
/// totems and ground effects (<see cref="PassiveTotemRegistry"/>).
/// </summary>
public sealed class PassiveEffectRegistry(
    BuffAttachRegistry attach,
    BuffDataRegistry buffData,
    BuffStateRegistry buffState,
    VitalsRegenRegistry vitals,
    PassivePartyRegistry party,
    PassiveTotemRegistry totems)
{
    public Task ApplyAsync(
        PlayerEntity owner,
        MonsterEntity opponent,
        IReadOnlyList<ConditionalPassive> fired,
        long damageDealt = 0)
    {
        var side = new OpponentSide(BuffRegistry.Monster(opponent.Uid), opponent.ZoneUid, () => !opponent.Dead, opponent.Position);

        return ApplyAsync(owner, side, fired, damageDealt);
    }

    /// <summary>The same against a player on the other side of the fight.</summary>
    public Task ApplyAsync(
        PlayerEntity owner,
        PlayerEntity opponent,
        IReadOnlyList<ConditionalPassive> fired,
        long damageDealt = 0)
    {
        var key = BuffRegistry.Player(opponent.CharacterId);
        var side = new OpponentSide(key, opponent.ZoneUid, () => opponent.Hp > 0, opponent.Position);

        return ApplyAsync(owner, side, fired, damageDealt);
    }

    /// <summary>Passives fired with nobody on the other side (casting a skill): only the owner's side is reached.</summary>
    public Task ApplyAsync(PlayerEntity owner, IReadOnlyList<ConditionalPassive> fired) =>
        ApplyAsync(owner, (OpponentSide?)null, fired, 0);

    private async Task ApplyAsync(
        PlayerEntity owner,
        OpponentSide? opponent,
        IReadOnlyList<ConditionalPassive> fired,
        long damageDealt)
    {
        if (fired.Count == 0)
        {
            return;
        }

        var caster = CasterOf(owner);

        foreach (var passive in fired)
        {
            await AttachLinkedBuffsAsync(owner, opponent, passive, caster);
            await AttachPartyBuffAsync(owner, passive, caster);
            await totems.RaiseAsync(owner, passive, opponent?.Position);
        }

        var heal = (long)(damageDealt * PassiveProcs.LifeSteal(fired));
        if (heal > 0 && owner.Hp > 0)
        {
            owner.Heal(heal);
            await vitals.PushAsync(owner);
        }
    }

    private async Task AttachLinkedBuffsAsync(PlayerEntity owner, OpponentSide? opponent, ConditionalPassive passive, BuffCaster caster)
    {
        foreach (var buffId in passive.BuffLinks)
        {
            if (buffData.Def(buffId) is not { } buff)
            {
                continue;
            }

            if (!PassiveProcs.BuffOnOwnerSide(passive, buff))
            {
                if (opponent is not null && opponent.Alive())
                {
                    await attach.AttachAsync(opponent.Key, buffId, passive.Level, caster, opponent.ZoneUid);
                }

                continue;
            }

            foreach (var player in OwnerSide(owner, passive))
            {
                await attach.AttachAsync(BuffRegistry.Player(player.CharacterId), buffId, passive.Level, caster);
            }
        }
    }

    /// <summary>PartyBuffLink: the owner's nearby party members, and the owner unless a BuffLink already gave it the buff.</summary>
    private async Task AttachPartyBuffAsync(PlayerEntity owner, ConditionalPassive passive, BuffCaster caster)
    {
        var buffId = passive.PartyBuffLink;
        if (buffId <= 0 || buffData.Def(buffId) is null)
        {
            return;
        }

        var ownerHasIt = passive.BuffLinks.Contains(buffId) && OwnerSide(owner, passive).Contains(owner);
        var members = ownerHasIt ? party.Nearby(owner) : party.WithOwner(owner);

        foreach (var member in members)
        {
            await attach.AttachAsync(BuffRegistry.Player(member.CharacterId), buffId, passive.Level, caster);
        }
    }

    /// <summary>The players an owner-side buff of the passive goes to (BuffTargetType 3 / 4, the lowest-HP passive).</summary>
    private List<PlayerEntity> OwnerSide(PlayerEntity owner, ConditionalPassive passive)
    {
        if (passive.Condition == PassiveCondition.OnSkillUseLowestHpAlly)
        {
            return [party.LowestHp(owner)];
        }

        return passive.BuffTargetType switch
        {
            PassiveProcs.BuffOnPartyOthers => party.Nearby(owner),
            PassiveProcs.BuffOnParty => party.WithOwner(owner),
            _ => [owner],
        };
    }

    /// <summary>The owner as a buff caster, with its better attack (base of %ATK heals and damage over time).</summary>
    private BuffCaster CasterOf(PlayerEntity owner)
    {
        var stats = buffState.LastStats(owner.CharacterId);
        var attack = Math.Max(stats?.PhysicalAttack ?? 0, stats?.MagicAttack ?? 0);

        return new BuffCaster(EntityTypes.User, (ulong)owner.CharacterId, attack);
    }
}
