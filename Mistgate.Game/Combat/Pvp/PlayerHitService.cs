using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Pvp;

/// <summary>
/// Player -> player hit resolution for the player targets of an attack step (<see cref="CombatService"/> resolves the
/// step and its monster targets). Each target goes through <see cref="PvpRulesService"/>; an allowed hit rolls the PvP
/// damage (<see cref="PvpDamageRegistry"/>), passes the victim's states (shields, immortal, reflect), its fatal-damage
/// passive and its defensive passives (on hit, on a hit by a character...), is broadcast zone-wide as GAME_CLIENT_STRUCK
/// like a monster's hit on a player (a miss is a hit with damage 0), applies crowd control (through the PvP resistances,
/// <see cref="PvpResist"/>) and the step's debuffs (PvP debuff / curse chances in the attach roll), the
/// attacker's on-attack-character passives and any reflected damage. An aggression marks the attacker; a duel's last hit
/// leaves the loser at 1 HP and ends the duel; any other lethal hit is a death reported with its killer
/// (<see cref="PlayerDeathRegistry"/>, which hands it to <see cref="PvpKillService"/>).
/// </summary>
public sealed class PlayerHitService(
    PvpRulesService rules,
    PvpDamageRegistry damage,
    PlayerDamageRegistry playerDamage,
    BuffRegistry buffs,
    PlayerDefenseRegistry defense,
    PassiveEffectRegistry passiveEffects,
    PvpKillService kills,
    PlayerDeathRegistry deaths)
{
    /// <summary>The listed players within the step's reach, at most its target count, each through the PvP rules.</summary>
    public async Task HitTargetsAsync(Zone zone, PlayerStrike strike, IEnumerable<_attack_target_info> targets)
    {
        var list = targets.ToList();
        var order = TargetOrder.Of(list);
        var victims = list
            .Where(target => target.Targettype == EntityTypes.User)
            .Select(target => (long)target.Targetid)
            .Distinct()
            .Select(characterId => zone.Players.GetValueOrDefault(characterId))
            .OfType<PlayerEntity>()
            .Where(victim => strike.InReach(victim.Position, 0))
            .Take(strike.MaxTargets)
            .ToList();

        foreach (var victim in victims)
        {
            var index = order.GetValueOrDefault(TargetOrder.Key(EntityTypes.User, (ulong)victim.CharacterId));
            await TryHitAsync(zone, strike, victim, index);
        }
    }

    /// <summary>
    /// The players caught by an area strike (a totem or ground effect of the attacker): each one the PvP rules allow is hit.
    /// </summary>
    public async Task HitVictimsAsync(Zone zone, PlayerStrike strike, IEnumerable<PlayerEntity> victims)
    {
        foreach (var victim in victims)
        {
            await TryHitAsync(zone, strike, victim, 0);
        }
    }

    /// <summary>Whether the PvP rules let the attacker hit the player now (and how the hit counts).</summary>
    public Task<PvpHitKind> DecideAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim) =>
        rules.DecideAsync(zone, attacker, victim);

    /// <summary>An aggression (a hit or a debuff on a player the attacker may only attack as an aggressor) marks the attacker.</summary>
    public async Task MarkAggressionAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim, PvpHitKind kind)
    {
        if (kind == PvpHitKind.Aggression)
        {
            await kills.MarkAggressorAsync(zone, attacker, victim);
        }
    }

    private async Task TryHitAsync(Zone zone, PlayerStrike strike, PlayerEntity victim, int index)
    {
        var kind = await rules.DecideAsync(zone, strike.Attacker, victim);
        if (kind != PvpHitKind.Denied)
        {
            await HitAsync(zone, strike, victim, kind, index);
        }
    }

    private async Task HitAsync(Zone zone, PlayerStrike strike, PlayerEntity victim, PvpHitKind kind, int index)
    {
        var attacker = strike.Attacker;
        var now = DateTime.UtcNow;

        await MarkAggressionAsync(zone, attacker, victim, kind);

        if (attacker.Hp <= 0 || victim.Hp <= 0)
        {
            return;
        }

        var victimKey = BuffRegistry.Player(victim.CharacterId);
        var victimBuffs = BuffPicture.Of(buffs.List(victimKey));
        var victimStats = buffs.LastStats(victim.CharacterId);
        var traits = new PvpTargetTraits(kills.IsChaotic(victim.PkGrade), victim.WantedUntil > now);
        var facts = new TargetFacts(victimBuffs, index, buffs.ControlOf(victimKey));
        var resolved = damage.Resolve(strike, victim, victimStats, facts, traits, now, Random.Shared);

        var outcome = ApplyDamage(strike, victim, resolved, victimBuffs.Ids, now);
        var crowdControl = outcome.Dealt > 0 && victim.Hp > 0 ? ApplyCrowdControl(strike, victimKey, victimStats) : null;

        await SendStruckAsync(zone, strike, victim, outcome.Dealt, resolved, crowdControl);
        await defense.ApplyAsync(victim, attacker, outcome.VictimProcs);

        if (outcome.Dealt <= 0)
        {
            if (outcome.DuelDecided)
            {
                await kills.FinishDuelAsync(attacker, victim);
            }

            return;
        }

        await passiveEffects.ApplyAsync(attacker, victim, resolved.Procs, outcome.Dealt);

        if (crowdControl is not null)
        {
            var controlProcs = playerDamage.FireOnControl(strike, crowdControl.CrowdControlType, now, Random.Shared);
            await passiveEffects.ApplyAsync(attacker, victim, controlProcs);
        }

        foreach (var effect in strike.Effects)
        {
            defense.GainRage(victim, effect, outcome.Dealt);
        }

        // the blow that decides a duel ends it: nothing comes back to its winner
        if (outcome.Reflected > 0 && !outcome.DuelDecided)
        {
            await ReflectAsync(zone, victim, attacker, outcome.Reflected);
        }

        await AfterHitAsync(zone, strike, victim, outcome);
    }

    /// <summary>
    /// The rolled damage through the victim's states, its fatal-damage passive and the duel rule, taken from its HP; the
    /// victim's defensive passives that react to it; and what goes back to the attacker (ricochet state, reflect passives).
    /// </summary>
    private PvpHitOutcome ApplyDamage(
        PlayerStrike strike,
        PlayerEntity victim,
        PlayerHit resolved,
        IReadOnlyCollection<int> victimBuffIds,
        DateTime now)
    {
        var victimKey = BuffRegistry.Player(victim.CharacterId);
        var victimProcs = new List<ConditionalPassive>();
        long reflected = 0;
        long dealt = 0;
        var keepsOneHp = false;

        if (resolved.Roll.Hit)
        {
            dealt = buffs.AbsorbPlayerDamage(victimKey, resolved.Roll.Damage, victim.Hp, out reflected, out keepsOneHp);
        }

        keepsOneHp |= defense.SurviveFatal(victim, dealt, now, Random.Shared, victimProcs) < dealt;

        // a duel blow that would kill leaves the loser at 1 HP and decides the duel; a last-stand save does not decide it
        var inDuel = kills.InDuel(strike.Attacker, victim);
        var loss = victim.TakeDamage(dealt, inDuel || keepsOneHp ? 1 : 0);
        var duelDecided = loss.Spared && inDuel && !keepsOneHp;
        dealt = loss.Shown(dealt);

        var trigger = new DefenseTrigger(resolved.Roll.Hit, resolved.Roll.Critical, dealt, victim.Hp, victim.MaxHp)
        {
            ByCharacter = true,
            OwnBuffIds = victimBuffIds,
        };
        victimProcs.AddRange(defense.OnStruck(victim, trigger, now, Random.Shared));

        reflected += (long)(dealt * PassiveProcs.Reflect(victimProcs));

        return new PvpHitOutcome(dealt, reflected, duelDecided, loss.Killed, victimProcs);
    }

    /// <summary>The kill (death with its killer), the end of a decided duel, or the step's debuffs on the survivor.</summary>
    private async Task AfterHitAsync(Zone zone, PlayerStrike strike, PlayerEntity victim, PvpHitOutcome outcome)
    {
        var attacker = strike.Attacker;
        var victimKey = BuffRegistry.Player(victim.CharacterId);

        if (outcome.Killed)
        {
            await buffs.OnDiedAsync(victimKey);
            var killProcs = playerDamage.FireOnKill(strike, DateTime.UtcNow, Random.Shared, character: true);
            await passiveEffects.ApplyAsync(attacker, victim, killProcs);
            await deaths.PlayerDiedAsync(zone, victim, EntityTypes.User, (ulong)attacker.CharacterId);
            return;
        }

        if (outcome.DuelDecided)
        {
            await kills.FinishDuelAsync(attacker, victim);
            return;
        }

        var debuffs = strike.Effects
            .SelectMany(effect => effect.Buffs)
            .Distinct()
            .Where(buffId => buffs.Data.Def(buffId) is { OnSelf: false });

        foreach (var buffId in debuffs)
        {
            await buffs.AttachAsync(victimKey, buffId, strike.SkillLevel, strike.Caster);
        }
    }

    /// <summary>
    /// Disables the surviving victim unless a state or its PvP resistance (<see cref="PvpResist"/>) stops it; returns the
    /// crowd control applied, if any.
    /// </summary>
    private SkillAttackEffect? ApplyCrowdControl(PlayerStrike strike, AoiKey victimKey, CharacterStats? victimStats)
    {
        var crowdControl = strike.Effects.FirstOrDefault(effect => effect.Disables);
        if (crowdControl is null || buffs.HasState(victimKey, BuffEffectId.SuperArmor, BuffEffectId.ImmuneDebuff))
        {
            return null;
        }

        if (!PvpResist.CrowdControlLands(crowdControl, strike.Stats, victimStats, Random.Shared))
        {
            return null;
        }

        buffs.Disable(victimKey, TimeSpan.FromSeconds(crowdControl.CrowdControlTime), crowdControl.CrowdControlType);

        return crowdControl;
    }

    private static Task SendStruckAsync(
        Zone zone,
        PlayerStrike strike,
        PlayerEntity victim,
        long dealt,
        PlayerHit resolved,
        SkillAttackEffect? crowdControl)
    {
        var struck = new _packet_s_struck
        {
            Type = EntityTypes.User,
            Uid = (ulong)victim.CharacterId,
            Skillid = strike.SkillId,
            AttackerType = EntityTypes.User,
            Attacker = (ulong)strike.Attacker.CharacterId,
            Loc = victim.Position,
            Damage = dealt,
            Hp = victim.Hp,
            Critical = resolved.Roll.Hit && resolved.Roll.Critical,
            Smite = resolved.Bash,
            AttackerCurSkillStep = strike.SkillStep,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Crowd = crowdControl?.CrowdControlType ?? 0,
            CctimeMs = crowdControl is null ? 0 : (int)(crowdControl.CrowdControlTime * 1000),
        };

        return zone.SendAllAsync(PacketType.GameClientStruck, struck);
    }

    /// <summary>
    /// Damage sent back from the victim to the attacker; a death from it is a kill by the victim, and between duel
    /// opponents it leaves the attacker at 1 HP and loses it the duel.
    /// </summary>
    private async Task ReflectAsync(Zone zone, PlayerEntity victim, PlayerEntity attacker, long reflected)
    {
        var attackerKey = BuffRegistry.Player(attacker.CharacterId);
        var reflector = (ulong)victim.CharacterId;

        var absorbed = buffs.AbsorbPlayerDamage(attackerKey, reflected, attacker.Hp, out _, out var keepsOneHp);
        var loss = deaths.TakeDamage(attacker, absorbed, EntityTypes.User, reflector, keepsOneHp);

        var shown = loss.Shown(absorbed);
        if (shown > 0)
        {
            var struck = new _packet_s_struck
            {
                Type = EntityTypes.User,
                Uid = (ulong)attacker.CharacterId,
                AttackerType = EntityTypes.User,
                Attacker = reflector,
                Loc = attacker.Position,
                Damage = shown,
                Hp = attacker.Hp,
                ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };
            await zone.SendAllAsync(PacketType.GameClientStruck, struck);
            await defense.StruckAsync(attacker);
        }

        await deaths.AfterDamageAsync(zone, attacker, loss, EntityTypes.User, reflector);
    }
}
